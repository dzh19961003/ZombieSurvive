using Godot;
using Godot.Collections;
using System;
using System.Collections.Generic;

/// <summary>
/// 基地任务管理器（硬编码驱动，后续新任务直接在本脚本中追加定义与触发条件）。
/// 接入 SaveManager 的 "Save" 分组，随局内存档保存/读取，并在新游戏开局时自动重置。
/// </summary>
public partial class TaskManager : Node, ISaveable
{
    public const string TaskDay1EatAtWarehouse = "day1_eat_at_warehouse";
    public const string TaskDay1CheckRadio = "day1_check_radio";
    public const string TaskFindResources = "find_resources";

    private const string HungryFacilityTip = "饿的没力气了，先去仓库找点吃的吧。";
    private const string RadioDialogue = "收音机居然有动静？去看看什么情况";

    public sealed record TaskDefinition(string Id, string Title);

    // 后续所有任务统一在此硬编码登记
    private static readonly System.Collections.Generic.Dictionary<string, TaskDefinition> Definitions = new(StringComparer.Ordinal)
    {
        [TaskDay1EatAtWarehouse] = new TaskDefinition(TaskDay1EatAtWarehouse, "去仓库吃点东西"),
        [TaskDay1CheckRadio] = new TaskDefinition(TaskDay1CheckRadio, "去看看收音机"),
        [TaskFindResources] = new TaskDefinition(TaskFindResources, "外出寻找资源"),
    };

    public static TaskManager Instance { get; private set; }

    public event Action<TaskDefinition> TaskAdded;
    public event Action<string> TaskCompleted;
    public event Action TasksReset;
    internal event Action RadioTutorialChanged;

    private readonly List<string> _activeIds = new();
    private readonly HashSet<string> _completedIds = new(StringComparer.Ordinal);
    private bool _openingTutorial;

    private GameManager _boundGame;
    private PlayerManager _boundPlayer;

    public string SaveKey => GetPath();

    public override void _Ready()
    {
        if (Instance != null && Instance != this)
        {
            QueueFree();
            return;
        }
        Instance = this;
        AddToGroup("Save");
        CallDeferred(nameof(BindEvents));
    }

    public override void _ExitTree()
    {
        UnbindEvents();
        if (Instance == this)
            Instance = null;
    }

    private void BindEvents()
    {
        var game = GameManager.Instance;
        if (game != null && game != _boundGame)
        {
            if (IsInstanceValid(_boundGame))
                _boundGame.DiaryClosed -= OnDiaryClosed;
            _boundGame = game;
            _boundGame.DiaryClosed += OnDiaryClosed;
        }

        var player = PlayerManager.Instance;
        if (player != null && player != _boundPlayer)
        {
            if (IsInstanceValid(_boundPlayer))
                _boundPlayer.HungerChanged -= OnHungerChanged;
            _boundPlayer = player;
            _boundPlayer.HungerChanged += OnHungerChanged;
        }
    }

    private void UnbindEvents()
    {
        if (IsInstanceValid(_boundGame))
            _boundGame.DiaryClosed -= OnDiaryClosed;
        _boundGame = null;

        if (IsInstanceValid(_boundPlayer))
            _boundPlayer.HungerChanged -= OnHungerChanged;
        _boundPlayer = null;
    }

    public IReadOnlyList<TaskDefinition> GetActiveTasks()
    {
        var result = new List<TaskDefinition>(_activeIds.Count);
        foreach (string id in _activeIds)
        {
            if (Definitions.TryGetValue(id, out var def))
                result.Add(def);
        }
        return result;
    }

    public bool IsTaskActive(string taskId) => _activeIds.Contains(taskId);
    public bool IsTaskCompleted(string taskId) => _completedIds.Contains(taskId);

    private bool NeedsFirstMeal => _openingTutorial && !IsTaskCompleted(TaskDay1EatAtWarehouse);
    internal string ActiveRadioDialogue => IsTaskActive(TaskDay1CheckRadio) ? RadioDialogue : null;
    internal bool AllowsRadioReminder => !_openingTutorial
        || IsTaskActive(TaskDay1CheckRadio) || IsTaskCompleted(TaskDay1CheckRadio);

    public void ResetForNewGame()
    {
        _openingTutorial = true;
        _activeIds.Clear();
        _completedIds.Clear();
        TasksReset?.Invoke();
        RadioTutorialChanged?.Invoke();
    }

    public bool TryActivateTask(string taskId)
    {
        if (string.IsNullOrWhiteSpace(taskId) || !Definitions.TryGetValue(taskId, out var def))
            return false;
        if (_activeIds.Contains(taskId) || _completedIds.Contains(taskId))
            return false;

        _activeIds.Add(taskId);
        TaskAdded?.Invoke(def);
        if (taskId == TaskDay1CheckRadio) RadioTutorialChanged?.Invoke();
        return true;
    }

    public bool TryCompleteTask(string taskId)
    {
        if (string.IsNullOrWhiteSpace(taskId) || !_activeIds.Remove(taskId))
            return false;

        _completedIds.Add(taskId);
        TaskCompleted?.Invoke(taskId);
        if (taskId == TaskDay1CheckRadio) RadioTutorialChanged?.Invoke();
        return true;
    }

    // ─────────────────────────────────────────────────────────
    //  硬编码任务触发与完成条件
    // ─────────────────────────────────────────────────────────

    private void OnDiaryClosed(int day)
    {
        // 任务 1：新游戏第一天关闭日记后出现「去仓库吃点东西」
        if (day == 1 || NeedsFirstMeal)
            TryActivateTask(TaskDay1EatAtWarehouse);
        if (UIManager.Instance?.IsWarehouseOpen != true)
            OnWarehouseClosed();
    }

    private void OnHungerChanged(int before, int after)
    {
        // 任务 1 完成条件：饱食度增长任意正值（0 不算）
        if (after > before && TryCompleteTask(TaskDay1EatAtWarehouse) && UIManager.Instance?.IsWarehouseOpen != true)
            OnWarehouseClosed();
    }

    internal bool BlockFacilityUntilFirstMeal()
    {
        if (!NeedsFirstMeal) return false;
        UIManager.Instance?.ShowCommonTips2(HungryFacilityTip, allowClickThrough: true);
        return true;
    }

    internal void OnWarehouseClosed()
    {
        if (_openingTutorial && IsTaskCompleted(TaskDay1EatAtWarehouse))
            TryActivateTask(TaskDay1CheckRadio);
    }

    internal void OnRadioOpened() => TryCompleteTask(TaskDay1CheckRadio);

    internal void OnRadioClosed()
    {
        if (_openingTutorial && IsTaskCompleted(TaskDay1CheckRadio))
            TryActivateTask(TaskFindResources);
    }

    internal void OnBuildingExited() => TryCompleteTask(TaskFindResources);

    // ─────────────────────────────────────────────────────────
    //  ISaveable 存档读写
    // ─────────────────────────────────────────────────────────

    public Dictionary GetSaveData()
    {
        var active = new Array<string>();
        foreach (string id in _activeIds) active.Add(id);

        var completed = new Array<string>();
        foreach (string id in _completedIds) completed.Add(id);

        return new Dictionary
        {
            { "active", active },
            { "completed", completed },
            { "openingTutorial", _openingTutorial },
        };
    }

    public void LoadSaveData(Dictionary data)
    {
        _openingTutorial = data.TryGetValue("openingTutorial", out var tutorial) && tutorial.AsBool();
        _activeIds.Clear();
        _completedIds.Clear();

        if (data.TryGetValue("completed", out var savedCompleted))
        {
            foreach (var v in savedCompleted.AsGodotArray())
            {
                string id = v.AsString();
                if (!string.IsNullOrWhiteSpace(id))
                    _completedIds.Add(id);
            }
        }

        if (data.TryGetValue("active", out var savedActive))
        {
            foreach (var v in savedActive.AsGodotArray())
            {
                string id = v.AsString();
                if (!string.IsNullOrWhiteSpace(id) && Definitions.ContainsKey(id) && !_completedIds.Contains(id) && !_activeIds.Contains(id))
                    _activeIds.Add(id);
            }
        }

        // 继续游戏直接回到基地，兼容已完成收音机任务的存档。
        if (_openingTutorial && IsTaskCompleted(TaskDay1CheckRadio)
            && !IsTaskCompleted(TaskFindResources) && !IsTaskActive(TaskFindResources))
            _activeIds.Add(TaskFindResources);

        TasksReset?.Invoke();
        RadioTutorialChanged?.Invoke();
    }
}
