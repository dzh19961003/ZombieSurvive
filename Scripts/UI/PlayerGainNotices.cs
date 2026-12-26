using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using Attribute = PlayerManager.TrainStatType;

public partial class PlayerGainNotices : Node
{
    // 已开始的提示播完后，按类型优先级和入队顺序取下一条：
    // 饱食度恢复 -> 属性经验提升 -> 属性等级提升 -> 获得状态（先展示经验涨满，再展示由此触发的属性升级）。
    private enum Kind { Hunger, Experience, Attribute, Status }

    private readonly record struct Change(int Before, int After);
    private readonly record struct ExpChange(int Before, int After, int Gained, int LevelUps);

    private readonly List<(Attribute Type, ExpChange Values)> _expChanges = new(3);
    private readonly List<(Attribute Type, Change Values)> _attributeChanges = new(3);
    private readonly PriorityQueue<Func<Tween>, (Kind Kind, long Sequence)> _waiting = new();
    private readonly HashSet<int> _queuedStates = new();
    private Change? _hungerChange;
    private bool _flushScheduled;
    private long _sequence;
    private Tween _playing;
    private PlayerManager _player;
    private HungerGainNotice _hungerNotice;
    private AttributeExpNotice _expNotice;
    private AttributeUpgradeNotice _attributeNotice;
    private StatusGainNotice _statusNotice;

    internal bool HasPendingNotices => _flushScheduled || _waiting.Count > 0 || _playing != null;

    public override void _Ready() => CallDeferred(nameof(ConnectPlayer));

    private void ConnectPlayer()
    {
        _player = PlayerManager.Instance;
        if (!IsInstanceValid(_player)) return;
        _player.HungerChanged += RecordHunger;
        _player.ExperienceGained += RecordExperience;
        _player.BaseAttributeChanged += RecordAttribute;
        _player.StateAcquired += RecordState;
    }

    public override void _ExitTree()
    {
        if (!IsInstanceValid(_player)) return;
        _player.HungerChanged -= RecordHunger;
        _player.ExperienceGained -= RecordExperience;
        _player.BaseAttributeChanged -= RecordAttribute;
        _player.StateAcquired -= RecordState;
    }

    private void RecordHunger(int before, int after)
    {
        _hungerChange = new Change(_hungerChange?.Before ?? before, after);
        ScheduleFlush();
    }

    private void RecordExperience(Attribute type, int before, int after, int gained, int levelUps)
    {
        if (gained <= 0) return;
        int index = _expChanges.FindIndex(change => change.Type == type);
        if (index >= 0)
        {
            var prev = _expChanges[index].Values;
            _expChanges[index] = (type, new ExpChange(prev.Before, after, prev.Gained + gained, prev.LevelUps + levelUps));
        }
        else
        {
            _expChanges.Add((type, new ExpChange(before, after, gained, levelUps)));
        }
        ScheduleFlush();
    }

    private void RecordAttribute(Attribute type, int before, int after)
    {
        int index = _attributeChanges.FindIndex(change => change.Type == type);
        if (index >= 0)
            _attributeChanges[index] = (type, new Change(_attributeChanges[index].Values.Before, after));
        else
            _attributeChanges.Add((type, new Change(before, after)));
        ScheduleFlush();
    }

    private void RecordState(int stateId)
    {
        if (_queuedStates.Add(stateId))
            Enqueue(Kind.Status, () => PlayStatus(stateId));
    }

    private void Enqueue(Kind kind, Func<Tween> play)
    {
        _waiting.Enqueue(play, (kind, _sequence++));
        ScheduleFlush();
    }

    private void ScheduleFlush()
    {
        if (_flushScheduled) return;
        _flushScheduled = true;
        CallDeferred(nameof(FlushSettlement));
    }

    private void FlushSettlement()
    {
        // 一次结算可能多次写入同一属性，只显示这轮实际净增量。
        if (_hungerChange is { } hunger && hunger.After > hunger.Before)
            Enqueue(Kind.Hunger, () => PlayHunger(hunger));
        _hungerChange = null;

        foreach (var (type, values) in _expChanges)
        {
            if (values.Gained > 0)
                Enqueue(Kind.Experience, () => PlayExperience(type, values));
        }
        _expChanges.Clear();

        foreach (var (type, values) in _attributeChanges)
        {
            if (values.After > values.Before)
                Enqueue(Kind.Attribute, () => PlayAttribute(type, values));
        }
        _attributeChanges.Clear();
        _flushScheduled = false;

        if (_playing == null) PlayNext();
    }

    private void PlayNext()
    {
        while (_waiting.TryDequeue(out var play, out _))
        {
            var animation = play();
            if (animation == null) continue;
            _playing = animation;
            _playing.Finished += OnNoticeFinished;
            return;
        }
    }

    private void OnNoticeFinished()
    {
        _playing = null;
        if (!_flushScheduled) PlayNext();
    }

    private Tween PlayHunger(Change change)
    {
        if (_hungerNotice == null)
        {
            _hungerNotice = GD.Load<PackedScene>(Paths.HungerGainNotice).Instantiate<HungerGainNotice>();
            AddChild(_hungerNotice);
        }
        return _hungerNotice.Play(change.Before, change.After);
    }

    private Tween PlayExperience(Attribute type, ExpChange change)
    {
        if (_expNotice == null)
        {
            _expNotice = GD.Load<PackedScene>(Paths.AttributeExpNotice).Instantiate<AttributeExpNotice>();
            AddChild(_expNotice);
        }
        return _expNotice.Play(type, change.Before, change.After, change.Gained, change.LevelUps);
    }

    private Tween PlayAttribute(Attribute type, Change change)
    {
        if (_attributeNotice == null)
        {
            _attributeNotice = GD.Load<PackedScene>(Paths.AttributeUpgradeNotice).Instantiate<AttributeUpgradeNotice>();
            AddChild(_attributeNotice);
        }
        return _attributeNotice.Play(type, change.Before, change.After);
    }

    private Tween PlayStatus(int stateId)
    {
        _queuedStates.Remove(stateId);
        if (!IsInstanceValid(_player)) return null;
        // 等待期间可能跨天、过期或被另一状态抵消。
        int days = _player.GetStateRemainingDays(stateId);
        if (days <= 0 || !ConfigManager.Instance.stateDic.TryGetValue(stateId, out var state))
            return null;

        if (_statusNotice == null)
        {
            _statusNotice = GD.Load<PackedScene>(Paths.StatusGainNotice).Instantiate<StatusGainNotice>();
            AddChild(_statusNotice);
        }
        return _statusNotice.Play(state.Name, state.Positive == 1, days);
    }
}

internal static class GainNoticeBadge
{
    internal static void Prepare(Control badge)
    {
        badge.Modulate = new Color(1f, 1f, 1f, 0f);
        badge.PivotOffset = badge.Size * 0.5f;
        badge.Scale = Vector2.One * 1.2f;
    }

    internal static void AppendLanding(Tween animation, Control badge)
    {
        animation.TweenProperty(badge, "scale", Vector2.One, 0.18)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.Parallel().TweenProperty(badge, "modulate:a", 1.0f, 0.09);
    }
}
