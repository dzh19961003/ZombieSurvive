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

    public sealed record TaskDefinition(string Id, string Title);

    // 后续所有任务统一在此硬编码登记
    private static readonly System.Collections.Generic.Dictionary<string, TaskDefinition> Definitions = new(StringComparer.Ordinal)
    {
        [TaskDay1EatAtWarehouse] = new TaskDefinition(TaskDay1EatAtWarehouse, "去仓库吃点东西"),
    };

    public static TaskManager Instance { get; private set; }

    public event Action<TaskDefinition> TaskAdded;
    public event Action<string> TaskCompleted;
    public event Action TasksReset;

    private readonly List<string> _activeIds = new();
    private readonly HashSet<string> _completedIds = new(StringComparer.Ordinal);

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

    public void ResetForNewGame()
    {
        _activeIds.Clear();
        _completedIds.Clear();
        TasksReset?.Invoke();
    }

    public bool TryActivateTask(string taskId)
    {
        if (string.IsNullOrWhiteSpace(taskId) || !Definitions.TryGetValue(taskId, out var def))
            return false;
        if (_activeIds.Contains(taskId) || _completedIds.Contains(taskId))
            return false;

        _activeIds.Add(taskId);
        TaskAdded?.Invoke(def);
        return true;
    }

    public bool TryCompleteTask(string taskId)
    {
        if (string.IsNullOrWhiteSpace(taskId) || !_activeIds.Remove(taskId))
            return false;

        _completedIds.Add(taskId);
        TaskCompleted?.Invoke(taskId);
        return true;
    }

    // ─────────────────────────────────────────────────────────
    //  硬编码任务触发与完成条件
    // ─────────────────────────────────────────────────────────

    private void OnDiaryClosed(int day)
    {
        // 任务 1：新游戏第一天关闭日记后出现「去仓库吃点东西」
        if (day == 1)
            TryActivateTask(TaskDay1EatAtWarehouse);
    }

    private void OnHungerChanged(int before, int after)
    {
        // 任务 1 完成条件：饱食度增长任意正值（0 不算）
        if (after > before && IsTaskActive(TaskDay1EatAtWarehouse))
            TryCompleteTask(TaskDay1EatAtWarehouse);
    }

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
        };
    }

    public void LoadSaveData(Dictionary data)
    {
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

        TasksReset?.Invoke();
    }
}
