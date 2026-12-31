using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;


public partial class UIManager : Node
{
    // 全局单例
    public static UIManager Instance { get; private set; }
    internal Control StartMenuPanel { get; private set; }

    // 记录已经加载过的面板，避免重复创建
    // key = 面板场景的路径，value = 面板节点本身
    private Dictionary<string, Control> _panels = new();
    internal MainUI MainHud => _panels.GetValueOrDefault(Paths.MainUI) as MainUI;
    internal bool IsWarehouseOpen => _panels.GetValueOrDefault(Paths.WarehouseUI)?.IsVisibleInTree() == true;
    private readonly Dictionary<string, AudioStreamPlayer> _facilitySounds = new();

    private BattleScreen activeBattle;
    private OverflowSuppliesUI overflowSupplies;
    internal OverflowSuppliesUI ActiveOverflowSupplies =>
        IsInstanceValid(overflowSupplies) && !overflowSupplies.IsQueuedForDeletion() ? overflowSupplies : null;
    private const string DayMusicPath = "res://Assets/sound/daylight_after_rain.mp3";
    private AudioStreamPlayer backgroundMusic;
    private AudioStreamPlayer backpackOpenSound;
    private AudioStreamPlayer foodChewSound;
    private AudioStreamPlayer buttonClickSound;
    private Tween musicFade;
    private bool dayMusicAllowed;
    private bool dayMusicPaused;
    private bool insideExplorationBuilding;
    private ExploreEncounterWarning encounterWarning;
    private FurnitureActivityPopup _furnitureActivityPopup;
    private ItemPickupFeed _itemPickupFeed;
    private FirstItemPopup _firstItemPopup;
    private readonly Queue<(int Id, int Count, bool First, bool LuckyBag)> _pickups = new();
    internal bool IsFirstItemVisible => IsInstanceValid(_firstItemPopup) && _firstItemPopup.Visible;
    private ItemPickupFeed _statusFeed;
    private PlayerGainNotices _gainNotices;
    private PlayerManager statusPlayer;
    private double shownHealth;
    private double shownArmor;
    private int shownExploreStamina;
    private bool suppressSleepStatusNotices;
    private const int DebugTalentCount = 2;

    public override void _Ready()
    {
        Instance = this;
        backgroundMusic = new AudioStreamPlayer { Name = "BackgroundMusic", Bus = "Music" };
        AddChild(backgroundMusic);
        backpackOpenSound = new AudioStreamPlayer
        {
            Name = "BackpackOpenSound",
            Bus = "Effects",
            Stream = GD.Load<AudioStream>("res://Assets/sound/backpack_unzip.wav")
        };
        AddChild(backpackOpenSound);
        foodChewSound = new AudioStreamPlayer
        {
            Name = "FoodChewSound",
            Bus = "Effects",
            Stream = GD.Load<AudioStream>("res://Assets/sound/food_chew.mp3")
        };
        AddChild(foodChewSound);
        buttonClickSound = new AudioStreamPlayer
        {
            Name = "ButtonClickSound",
            Bus = "Effects",
            VolumeDb = -7f,
            MaxPolyphony = 3,
            Stream = GD.Load<AudioStream>("res://Assets/sound/ui_button_click.wav")
        };
        AddChild(buttonClickSound);
        PrepareFacilitySounds();
        // 启动先显示开始菜单，点"新游戏"后再进主界面
        StartMenuPanel = ShowUI(Paths.StartMenu);
        _gainNotices = new PlayerGainNotices { Name = "PlayerGainNotices" };
        AddChild(_gainNotices);
        CallDeferred(nameof(ConnectVitalNotices));
    }

    internal void PlayBackpackOpenSound() => backpackOpenSound.Play();
    internal void PlayFoodChewSound() => foodChewSound.Play();
    internal void PlayButtonClickSound() => buttonClickSound.Play();

    private void ConnectVitalNotices()
    {
        statusPlayer = PlayerManager.Instance;
        if (!IsInstanceValid(statusPlayer)) return;
        shownHealth = statusPlayer.Hp;
        shownArmor = statusPlayer.Armor;
        shownExploreStamina = statusPlayer.ExploreStamina;
        statusPlayer.GetItem += RefreshVitalNotices;
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(statusPlayer))
            statusPlayer.GetItem -= RefreshVitalNotices;
        if (Instance == this) Instance = null;
    }

    internal void ShowRunFailure()
    {
        var tree = GetTree();
        tree.Paused = true;
        var layer = new CanvasLayer
        {
            Name = "RunFailure",
            Layer = 1024,
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(layer);
        var black = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Stop };
        layer.AddChild(black);
        black.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var caption = new Label
        {
            Text = "你永远留在了这座城市里",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        caption.AddThemeFontSizeOverride("font_size", 54);
        caption.AddThemeColorOverride("font_color", Colors.White);
        black.AddChild(caption);
        caption.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // 主场景包含所有局内管理器和缓存的界面，重新加载后按正常启动流程进入菜单。
        tree.CreateTimer(3.0, processAlways: true, ignoreTimeScale: true).Timeout += () =>
        {
            tree.Paused = false;
            var result = tree.ReloadCurrentScene();
            if (result != Error.Ok) GD.PushError($"失败后返回开始菜单出错，{result}");
        };
    }

    private void RefreshVitalNotices()
    {
        double health = statusPlayer.Hp;
        double armor = statusPlayer.Armor;
        int stamina = statusPlayer.ExploreStamina;
        double healthDelta = health - shownHealth;
        double armorDelta = armor - shownArmor;
        int staminaDelta = stamina - shownExploreStamina;
        shownHealth = health;
        shownArmor = armor;
        shownExploreStamina = stamina;
        ShowStatusChange(ExplorationNoticeKind.Health, healthDelta);
        ShowStatusChange(ExplorationNoticeKind.Armor, armorDelta);
        ShowStatusChange(ExplorationNoticeKind.ExploreStamina, staminaDelta);
    }

    // 只在同步结算期间接管提示，不拦截背包操作、战斗或其他界面的通知。
    private EventRewards eventRewards;
    internal void WithEventRewards(EventRewards rewards, Action settle)
    {
        var previous = eventRewards;
        eventRewards = rewards;
        try { settle(); }
        finally { eventRewards = previous; }
    }

    internal void ShowStatusChange(ExplorationNoticeKind kind, double delta)
    {
        delta = Math.Round(delta, 1);
        if (suppressSleepStatusNotices || delta == 0 || !IsInsideTree()) return;
        if (eventRewards != null)
        {
            eventRewards.AddStatus(kind, delta);
            return;
        }
        if (StartMenuPanel?.Visible == true) return;
        if (_statusFeed == null)
        {
            _statusFeed = GD.Load<PackedScene>(Paths.ItemPickupFeed).Instantiate<ItemPickupFeed>();
            _statusFeed.Name = "StatusChangeFeed";
            _statusFeed.IsStatusFeed = true;
            AddChild(_statusFeed);
        }
        _statusFeed.Enqueue(kind, delta);
    }

    internal double CompleteSleep()
    {
        var game = GameManager.Instance;
        if (!game.TryBeginSleep()) return 0;

        // 跨天时结束上一时段仍在播放或排队的右侧提示。
        if (IsInstanceValid(_statusFeed))
        {
            _statusFeed.QueueFree();
            _statusFeed = null;
        }
        suppressSleepStatusNotices = true;
        try
        {
            do
            {
                game.AdvanceTime();
                if (game.RunFailed) return 0;
            }
            while (game.CurrentTimePeriod != 0);

            return PlayerManager.Instance.SleepRefillAll();
        }
        finally
        {
            suppressSleepStatusNotices = false;
        }
    }

    internal void SetInsideExplorationBuilding(bool inside)
    {
        insideExplorationBuilding = inside;
        if (_panels.TryGetValue(Paths.ExploreMap, out var panel) && panel is ExploreMap map)
            map.SetInsideBuilding(inside);
        RefreshBackgroundMusic();
    }

    internal void ReplayExploreMapEntrance()
    {
        if (_panels.TryGetValue(Paths.ExploreMap, out var panel) &&
            panel is ExploreMap map && map.IsVisibleInTree())
        {
            map.PrepareEntrance();
            map.PlayEntrance();
        }
    }

    internal void SetDayMusicAllowed(bool allowed, bool pauseForGuitar)
    {
        dayMusicAllowed = allowed;
        dayMusicPaused = pauseForGuitar;
        RefreshBackgroundMusic();
    }

    private void RefreshBackgroundMusic()
    {
        if (!IsInsideTree() || backgroundMusic?.IsInsideTree() != true)
            return;

        // 基地和地图共用同一首曲子，出门、天气和白天时段变化都不重播。
        bool inBattle = activeBattle != null;
        string path = inBattle ? "res://Assets/sound/battle_bgm.ogg"
            : insideExplorationBuilding ? "res://Assets/sound/explore_bgm.ogg"
            : dayMusicAllowed ? DayMusicPath
            : null;

        // 弹琴时保留当前进度。若一早就在弹琴，等收琴后才开始播放。
        if (path == DayMusicPath && dayMusicPaused && backgroundMusic.Stream?.ResourcePath != DayMusicPath)
            path = null;
        if (backgroundMusic.Stream?.ResourcePath == path)
        {
            if (path == DayMusicPath && backgroundMusic.StreamPaused != dayMusicPaused)
                backgroundMusic.StreamPaused = dayMusicPaused;
            return;
        }

        musicFade?.Kill();
        musicFade = null;
        backgroundMusic.Stop();
        backgroundMusic.Stream = path == null ? null : GD.Load<AudioStream>(path);
        if (backgroundMusic.Stream == null)
            return;

        float targetVolume = inBattle ? 0.6f : insideExplorationBuilding ? 1f : 0.5f;
        double fadeSeconds = inBattle ? 10.0 : insideExplorationBuilding ? 5.0 : 1.5;
        backgroundMusic.VolumeLinear = 0.0001f;
        backgroundMusic.Play(0f);
        musicFade = CreateTween().SetIgnoreTimeScale(true);
        musicFade.TweenProperty(backgroundMusic, "volume_linear", targetVolume, fadeSeconds);
    }

    internal void ShowItemPickup(int itemId, int count)
    {
        if (count <= 0 || itemId <= 0 || itemId >= 10000 ||
            ConfigManager.Instance?.itemDic.ContainsKey(itemId) != true) return;
        bool first = GameManager.Instance?.RecordPickup(itemId) == true;
        if (eventRewards != null)
        {
            eventRewards.AddItem(itemId, count);
            if (!first) return;
        }
        _pickups.Enqueue((itemId, count, first, false));
        // 等本次奖励全部发完、家具动画建立后再决定显示顺序。
        if (_pickups.Count == 1) Callable.From(ShowPendingPickups).CallDeferred();
    }

    internal void ShowLuckyBag(int itemId, int count)
    {
        _pickups.Enqueue((itemId, count, false, true));
        ShowPendingPickups();
    }

    internal void ResetPickupNotices()
    {
        _pickups.Clear();
        _firstItemPopup?.QueueFree();
        _firstItemPopup = null;
        _itemPickupFeed?.QueueFree();
        _itemPickupFeed = null;
    }

    internal OverflowSuppliesUI OpenOverflowSupplies() =>
        ActiveOverflowSupplies ?? (overflowSupplies = CreateUI(OverflowSuppliesUI.ScenePath) as OverflowSuppliesUI);

    private void ShowPendingPickups()
    {
        if (IsFirstItemVisible) return;
        while (_pickups.TryPeek(out var next))
        {
            if (next.First || next.LuckyBag)
            {
                // 家具动画会拦截所有输入，结束后才能确认新物品。
                if (IsInstanceValid(_furnitureActivityPopup) && !_furnitureActivityPopup.IsQueuedForDeletion())
                    return;
                if (_firstItemPopup == null)
                {
                    _firstItemPopup = GD.Load<PackedScene>("res://UI/FirstItemPopup.tscn").Instantiate<FirstItemPopup>();
                    AddChild(_firstItemPopup);
                    _firstItemPopup.Confirmed += ShowPendingPickups;
                }
                _pickups.Dequeue();
                _firstItemPopup.Present(next.Id, next.Count, next.LuckyBag);
                return;
            }
            _pickups.Dequeue();
            if (_itemPickupFeed == null)
            {
                _itemPickupFeed = GD.Load<PackedScene>(Paths.ItemPickupFeed).Instantiate<ItemPickupFeed>();
                _itemPickupFeed.PlaybackSpeed = 2f;
                AddChild(_itemPickupFeed);
            }
            _itemPickupFeed.Enqueue(ConfigManager.Instance.itemDic[next.Id], next.Count);
        }
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (!OS.IsDebugBuild() || input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F8 } key)
            return;

        bool opened = key.ShiftPressed
            ? OpenRandomDebugBattle()
            : ConfigManager.Instance?.enemyDic?.TryGetValue(1, out var enemy) == true &&
                OpenDebugBattle(enemy);
        if (opened)
            GetViewport().SetInputAsHandled();
    }

    internal bool OpenDebugBattle(Enemy enemy)
    {
        var player = PlayerManager.Instance;
        return OS.IsDebugBuild() && player != null && OpenBattle(enemy, new BattleSession(player), null);
    }

    private bool OpenRandomDebugBattle()
    {
        var player = PlayerManager.Instance;
        var config = ConfigManager.Instance;
        if (player == null || config?.enemyDic == null || config.enemyDic.Count == 0 || config.itemDic == null)
            return false;

        var enemies = config.enemyDic.Values.ToArray();
        var enemy = enemies[System.Random.Shared.Next(enemies.Length)];
        var equipment = config.itemDic.Keys
            .Select(id => PlayerManager.TryGetEquipment(id, out var equip) ? equip : null)
            .Where(equip => equip != null)
            .DistinctBy(equip => equip.ID)
            .GroupBy(equip => (EquipmentSlot)equip.Type)
            .ToDictionary(slot => slot.Key, slot => slot.ElementAt(System.Random.Shared.Next(slot.Count())));
        var talents = config.talentDic?.Values.Where(talent => talent.BattleEffect > 0).ToArray() ?? [];
        System.Random.Shared.Shuffle(talents);
        var loadout = new BattleDebugLoadout(equipment, talents.Take(DebugTalentCount).ToArray());

        if (!OpenBattle(enemy, new BattleSession(player), null, loadout))
            return false;

        string equipmentNames = string.Join("、", equipment.OrderBy(pair => pair.Key).Select(pair => pair.Value.Name));
        string talentNames = string.Join("、", loadout.Talents.Select(talent => talent.Name));
        GD.Print($"[随机演练] 敌人 #{enemy.ID}，天赋 {talentNames}，装备 {equipmentNames}");
        return true;
    }

    public bool OpenBattleFromPool(int poolId, Control source, Texture2D backdrop,
        Action resume, Action onDefeat = null, double warningDelay = 0, bool elite = false)
    {
        var candidates = GetBattleCandidates(poolId).ToArray();
        long total = candidates.Sum(candidate => (long)candidate.Weight);
        if (total > 0)
        {
            long ticket = System.Random.Shared.NextInt64(total);
            foreach (var candidate in candidates)
            {
                ticket -= candidate.Weight;
                if (ticket < 0)
                {
                    var game = GameManager.Instance;
                    return OpenBattle(candidate.Enemy, game.ExplorationBattle ?? new BattleSession(PlayerManager.Instance),
                        resume, onDefeat: onDefeat, source: source, backdrop: backdrop, warningDelay: warningDelay,
                        elite: elite, weather: game.CurrentWeather);
                }
            }
        }

        GD.PushWarning($"[Battle] 怪物池 {poolId} 没有可用敌人，跳过演示战斗。");
        return false;
    }

    internal static bool HasBattleEnemies(int poolId) => GetBattleCandidates(poolId).Any();

    private static IEnumerable<(Enemy Enemy, int Weight)> GetBattleCandidates(int poolId)
    {
        var configs = ConfigManager.Instance;
        if (configs == null || !configs.enemyPoolDic.TryGetValue(poolId, out var pool)
            || pool.Enemy == null || pool.Weight == null)
            yield break;

        int count = System.Math.Min(pool.Enemy.Count, pool.Weight.Count);
        for (int index = 0; index < count; index++)
        {
            int weight = pool.Weight[index];
            if (weight > 0 && configs.enemyDic.TryGetValue(pool.Enemy[index], out var enemy))
                yield return (enemy, weight);
        }
    }

    internal bool OpenBaseBattle(Enemy enemy, Action resume) =>
        OpenBattle(enemy, new BattleSession(PlayerManager.Instance), resume, onDefeat: resume,
            weather: GameManager.Instance.CurrentWeather, baseBreach: true);

    private bool OpenBattle(Enemy enemy, BattleSession session, System.Action resume, BattleDebugLoadout debugLoadout = null,
        System.Action onDefeat = null, Control source = null, Texture2D backdrop = null, double warningDelay = 0,
        bool elite = false, GameManager.Weather weather = GameManager.Weather.Sunny, bool baseBreach = false)
    {
        if (GodotObject.IsInstanceValid(activeBattle) && !activeBattle.IsQueuedForDeletion())
            return false;
        if (GodotObject.IsInstanceValid(encounterWarning) && !encounterWarning.IsQueuedForDeletion())
            return false;
        var scene = GD.Load<PackedScene>(BattleScreen.ScenePath);
        if (scene == null)
            return false;

        void StartBattle()
        {
            var screen = scene.Instantiate<BattleScreen>();
            screen.Initialize(enemy, session, resume, debugLoadout, onDefeat, weather);
            if (baseBreach)
            {
                var game = GameManager.Instance;
                if (game.CurrentTimePeriod < GameManager.MaxTimePeriod)
                    screen.UseBaseStairwellBackground();
                screen.OnVictory = game.MarkBaseDefended;
            }
            else if (source != null)
                screen.OnVictory = () => GameManager.Instance.RecordExplorationVictory(elite);
            activeBattle = screen;
            screen.TreeExited += () =>
            {
                if (activeBattle == screen)
                {
                    activeBattle = null;
                    RefreshBackgroundMusic();
                }
            };
            source?.Hide();
            AddChild(screen);
            RefreshBackgroundMusic();
        }

        if (source == null && !baseBreach)
        {
            StartBattle();
            return true;
        }

        var warningScene = GD.Load<PackedScene>(ExploreEncounterWarning.ScenePath);
        if (warningScene == null)
            return false;
        var warning = warningScene.Instantiate<ExploreEncounterWarning>();
        encounterWarning = warning;
        Node parent = baseBreach ? this : source;
        parent.AddChild(warning);
        if (baseBreach)
        {
            // 透出实际楼顶，避免预警背景跳到探索房间。
            warning.GetNode<TextureRect>("Backdrop").Hide();
            var roar = new AudioStreamPlayer
            {
                Bus = "Effects", Stream = GD.Load<AudioStream>("res://Assets/sound/explore_zombie_appear.mp3")
            };
            AddChild(roar);
            roar.Finished += roar.QueueFree;
            roar.Play();
        }
        void ShowWarning()
        {
            warning.Show();
            warning.Play(enemy, backdrop, StartBattle);
            // 精英吼声比预警动画长，复用探索页的播放器，让切入战斗时尾音继续播放。
            var strategy = source as ExploreStrategyUI ?? (source as ExploreChooseUI)?.strategy;
            if (IsInstanceValid(strategy)) strategy.PlayEncounterSound(elite);
        }

        if (warningDelay > 0)
        {
            warning.Hide();
            var transition = warning.CreateTween();
            transition.TweenInterval(warningDelay);
            transition.TweenCallback(Callable.From(ShowWarning));
        }
        else ShowWarning();
        return true;
    }

    // ─────────────────────────────────────────────────────────
    //  ShowPanel：打开一个面板
    //  第一次调用时会加载场景并创建节点；
    //  之后再调用同一路径，直接显示已有节点（不重复创建）。
    // ─────────────────────────────────────────────────────────
    public Control ShowUI(string scenePath)
    {
        bool cached = _panels.TryGetValue(scenePath, out var panel);
        _facilitySounds.TryGetValue(scenePath, out var openingSound);

        // 先播放点击反馈，再加载场景或由 VisibilityChanged 刷新面板内容。
        if (!cached || !panel.Visible)
            openingSound?.Play();

        if (!cached)
        {
            var scene = GD.Load<PackedScene>(scenePath);
            if (scene == null)
            {
                openingSound?.Stop();
                GD.PrintErr("找不到这个面板场景：" + scenePath);
                return null;
            }
            panel = scene.Instantiate<Control>();
            AddChild(panel);
            _panels[scenePath] = panel;
        }

        panel.Visible = true;
        MoveChild(panel, GetChildCount() - 1);
        return panel;
    }

    private void PrepareFacilitySounds()
    {
        var audio = new Node { Name = "FacilityAudio" };
        AddChild(audio);
        CacheSound(Paths.WarehouseUI, "warehouse_door", Paths.ExploreDeparture);
        CacheSound(Paths.TentUI, "tent_canvas");
        CacheSound(Paths.WorkstationUI, "workbench_hammer");
        CacheSound(Paths.PlantUI, "plant_shovel");
        CacheSound(Paths.TrainUI, "train_dumbbell");

        void CacheSound(string scenePath, string file, string sharedScenePath = null)
        {
            var stream = GD.Load<AudioStream>($"res://Assets/sound/{file}.wav");
            if (stream == null) return;
            var player = new AudioStreamPlayer
            {
                Name = file,
                Bus = "Effects",
                Stream = stream,
                VolumeDb = -5f
            };
            audio.AddChild(player);
            _facilitySounds.Add(scenePath, player);
            if (sharedScenePath != null)
                _facilitySounds.Add(sharedScenePath, player);
        }
    }

    // ─────────────────────────────────────────────────────────
    //  HidePanel：隐藏一个面板（节点还在，只是看不见）
    //
    //  用法示例：
    //    UIManager.Instance.HidePanel(UIPaths.Shop);
    // ─────────────────────────────────────────────────────────
    public void HideUI(string scenePath)
    {
        if (_panels.ContainsKey(scenePath))
        {
            _panels[scenePath].Visible = false;
        }
    }

    // ─────────────────────────────────────────────────────────
    //  CreateUI：每次创建全新实例（不走缓存），
    //  适用于需要每次打开都是全新状态的界面（如 ExploreUI）。
    //  关闭时用 DeleteUI 销毁。
    // ─────────────────────────────────────────────────────────
    public Control CreateUI(string scenePath)
    {
        var scene = GD.Load<PackedScene>(scenePath);
        if (scene == null)
        {
            GD.PrintErr("[UIManager] 找不到场景：" + scenePath);
            return null;
        }
        var panel = scene.Instantiate<Control>();
        AddChild(panel);
        return panel;
    }

    // ─────────────────────────────────────────────────────────
    //  DeleteUI：销毁一个 UI 面板节点，同时清理 ShowUI 缓存
    //  （防止缓存里留下已释放节点的悬空引用）。
    //
    //  重载 1：传节点引用
    //    UIManager.Instance.DeleteUI(somePanel);
    //  重载 2：传场景路径
    //    UIManager.Instance.DeleteUI("res://UI/xxx/yyy.tscn");
    // ─────────────────────────────────────────────────────────
    public void DeleteUI(Control panel)
    {
        if (panel == null) return;

        // 从 ShowUI 缓存中移除（如果有）
        string keyToRemove = null;
        foreach (var kv in _panels)
        {
            if (kv.Value == panel)
            {
                keyToRemove = kv.Key;
                break;
            }
        }
        if (keyToRemove != null)
        {
            _panels.Remove(keyToRemove);
        }

        panel.QueueFree();
    }

    public void DeleteUI(string scenePath)
    {
        if (_panels.TryGetValue(scenePath, out var panel))
        {
            _panels.Remove(scenePath);
            panel.QueueFree();
        }
    }

    // ─────────────────────────────────────────────────────────
    //  场景点击锁（全自动，新增面板不用写任何代码）
    //  背景：Main 场景常驻，基地里的建筑（Train/Workstation/Warehouse/Door）
    //  一直挂在场景里。全屏面板（探索地图、探索界面等）盖上去之后，
    //  点空白处时 Area2D 的 input_event 照样会被触发，于是误开了功能 UI。
    //
    //  判断规则（满足全部三条才算"挡住场景"）：
    //    1. 是 UIManager 的直接子节点（ShowUI / CreateUI 都会挂到这里）
    //    2. Visible = true（被 HideUI 隐藏的缓存面板不算）
    //    3. mouse_filter 不是 Ignore（MainUI 这种 HUD 设了 Ignore，故意让点击穿过去）
    //    4. 宽高都盖住屏幕的 FullScreenRatio 以上
    // ─────────────────────────────────────────────────────────

    // 面板盖住屏幕多大比例算"全屏面板"，0.8 = 宽高各占 80% 以上
    private const float FullScreenRatio = 0.8f;

    // 场景里的建筑点击前调用：true = 现在有全屏面板挡着，这次点击要忽略
    public bool IsSceneClickBlocked()
    {
        if (IsFirstItemVisible) return true;
        if (IsInstanceValid(_furnitureActivityPopup) && !_furnitureActivityPopup.IsQueuedForDeletion())
            return true;

        Vector2 screenSize = GetViewport().GetVisibleRect().Size;

        foreach (Node child in GetChildren())
        {
            Control panel = child as Control;
            if (panel == null) continue;
            if (!panel.Visible) continue;
            if (panel.MouseFilter == Control.MouseFilterEnum.Ignore) continue;

            if (panel.Size.X >= screenSize.X * FullScreenRatio &&
                panel.Size.Y >= screenSize.Y * FullScreenRatio)
            {
                return true;
            }
        }
        return false;
    }

    internal bool HasExplorationPresentation(ExploreStrategyUI strategy)
    {
        if (IsFirstItemVisible || _pickups.Count > 0 ||
            IsInstanceValid(activeBattle) || IsInstanceValid(encounterWarning) ||
            IsInstanceValid(_furnitureActivityPopup) || _gainNotices?.HasPendingNotices == true ||
            HasPickupNotices(_itemPickupFeed) || HasPickupNotices(_statusFeed))
            return true;

        // Ordinary panels are drawn in sibling order. Cached dialogs move to the top when shown.
        for (int index = strategy.GetIndex() + 1; index < GetChildCount(); index++)
        {
            if (GetChild(index) is Control panel && panel.IsVisibleInTree())
                return true;
        }
        return false;

        static bool HasPickupNotices(ItemPickupFeed feed) =>
            IsInstanceValid(feed) && feed.HasPendingNotices;
    }

    // ─────────────────────────────────────────────────────────
    //  HideAll：关闭所有面板（切换场景前可以调用）
    // ─────────────────────────────────────────────────────────
    public void HideAll()
    {
        if (IsInstanceValid(_furnitureActivityPopup))
            _furnitureActivityPopup.Cancel();

        foreach (var panel in _panels.Values)
        {
            panel.Visible = false;
        }
    }

    internal void ShowFurnitureActivity(GameManager.HeroActivity activity, string title, Action completed = null)
        => CreateFurnitureActivityPopup()?.Play(activity, title, completed);

    internal void ShowHarvestActivity(Texture2D plant, int itemId, int count)
    {
        var popup = CreateFurnitureActivityPopup();
        popup?.PlayHarvest(plant, PlantCropPicker.GetCropIcon(itemId), count);
    }

    internal void ShowWorkbenchActivity(FurnitureActivityPopup.WorkbenchAction action,
        IReadOnlyList<(int ItemId, int Count)> pickups)
    {
        var popup = CreateFurnitureActivityPopup();
        void RevealPickups()
        {
            foreach (var (itemId, count) in pickups)
                ShowItemPickup(itemId, count);
        }

        bool revealHalfway = action == FurnitureActivityPopup.WorkbenchAction.Make && pickups.Count > 0;
        popup?.PlayWorkbench(action, revealHalfway ? RevealPickups : null);
        if (popup == null || !revealHalfway)
            RevealPickups();
    }

    internal void ShowFurnitureUpgrade(FurnitureActivityPopup.UpgradeTarget target, Action completed, bool isRepair = false)
        => CreateFurnitureActivityPopup()?.PlayUpgrade(target, completed, isRepair);

    private FurnitureActivityPopup CreateFurnitureActivityPopup()
    {
        if (IsInstanceValid(_furnitureActivityPopup) && !_furnitureActivityPopup.IsQueuedForDeletion())
            return null;

        _furnitureActivityPopup = GD.Load<PackedScene>(Paths.FurnitureActivityPopup).Instantiate<FurnitureActivityPopup>();
        _furnitureActivityPopup.TreeExited += ShowPendingPickups;
        AddChild(_furnitureActivityPopup);
        return _furnitureActivityPopup;
    }

    //输入物品ID，返回对应稀有度的物品类型图标
    public Texture2D SetItemRarityType(int ID)
    {
        Texture2D texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/material_1.png");

        switch (ConfigManager.Instance.itemDic[ID].Type)
        {
            case 1:
                switch (ConfigManager.Instance.itemDic[ID].Rarity)
                {
                    case 1:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/food_1.png");
                        break;
                    case 2:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/food_2.png");
                        break;
                    case 3:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/food_3.png");
                        break;
                    case 4:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/food_4.png");
                        break;
                    default:
                        break;
                }
                break;
            case 2:
                switch (ConfigManager.Instance.itemDic[ID].Rarity)
                {
                    case 1:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/medic_1.png");
                        break;
                    case 2:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/medic_2.png");
                        break;
                    case 3:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/medic_3.png");
                        break;
                    case 4:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/medic_4.png");
                        break;
                    default:
                        break;
                }
                break;
            case 3:
                int type = ConfigManager.Instance.equipDic[ConfigManager.Instance.itemDic[ID].EquipID].Type;

                if (type == 1)
                {
                    switch (ConfigManager.Instance.itemDic[ID].Rarity)
                    {
                        case 1:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/weapon_1.png");
                            break;
                        case 2:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/weapon_2.png");
                            break;
                        case 3:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/weapon_3.png");
                            break;
                        case 4:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/weapon_4.png");
                            break;
                        default:
                            break;
                    }
                }
                else if (type == 2 || type == 3)
                {
                    switch (ConfigManager.Instance.itemDic[ID].Rarity)
                    {
                        case 1:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/armer_1.png");
                            break;
                        case 2:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/armer_2.png");
                            break;
                        case 3:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/armer_3.png");
                            break;
                        case 4:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/armer_4.png");
                            break;
                        default:
                            break;
                    }
                }
                else
                {
                    switch (ConfigManager.Instance.itemDic[ID].Rarity)
                    {
                        case 1:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/treasure_1.png");
                            break;
                        case 2:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/treasure_2.png");
                            break;
                        case 3:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/treasure_3.png");
                            break;
                        case 4:
                            texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/treasure_4.png");
                            break;
                        default:
                            break;
                    }
                }
                break;
            case 4:
                switch (ConfigManager.Instance.itemDic[ID].Rarity)
                {
                    case 1:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/material_1.png");
                        break;
                    case 2:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/material_2.png");
                        break;
                    case 3:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/material_3.png");
                        break;
                    case 4:
                        texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/ItemType/material_4.png");
                        break;
                    default:
                        break;
                }
                break;
            default:
                break;
        }
        return texture;

    }

    //创建一个通用提示弹窗
    public CommonTips ShowCommonTips(string title, string tips)
    {
        CommonTips commonTips = (CommonTips)ShowUI("res://UI/CommonTips.tscn");
        commonTips.SpawnTips(title, tips);
        return commonTips;
    }

    //创建一个顶部横幅提示，自动淡入淡出
    internal bool BlockNightUpgrade()
    {
        if (GameManager.Instance?.CurrentTimePeriod != GameManager.MaxTimePeriod) return false;
        ShowCommonTips2("今天太晚了，明早再干活吧。");
        return true;
    }

    private const string NightSummaryPath = "res://UI/DailySummary.tscn";

    internal bool IsNightSummaryVisible =>
        _panels.TryGetValue(NightSummaryPath, out var panel) && panel.IsVisibleInTree();

    internal void ShowNightSummary()
    {
        if (ShowUI(NightSummaryPath) is DailySummary summary)
        {
            HideUI(Paths.MainUI);
            summary.ScrollToTop();
        }
    }

    public CommonTips2 ShowCommonTips2(string tips) => ShowCommonTips2(tips, false);

    internal CommonTips2 ShowCommonTips2(string tips, bool allowClickThrough)
    {
        CommonTips2 commonTips2 = (CommonTips2)ShowUI("res://UI/CommonTips2.tscn");
        commonTips2.MouseFilter = allowClickThrough ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        commonTips2.MouseBehaviorRecursive = allowClickThrough
            ? Control.MouseBehaviorRecursiveEnum.Disabled
            : Control.MouseBehaviorRecursiveEnum.Inherited;
        commonTips2.ShowTips(tips);
        return commonTips2;
    }



    //连续调用浮动提示时，后一条比前一条晚这么久出现（秒）
    private const float FloatTipsStagger = 0.3f;

    //下一条浮动提示最早可出现的时间（引擎秒）
    //计算方式：每次取 max(当前时间, 该时间) 作为本条的出现时间，
    //然后该时间 += 0.3。连续调用就一条比一条晚 0.3 秒；
    //两次调用间隔超过 0.3 秒则自动恢复"立即出现"，不会白白等。
    private float _nextFloatTipsTime = 0f;

    //浮动提示条，用法示例：
    //UIManager.Instance.ShowFloatTips(10001, "+10"); => 显示 "生命值+10"
    //UIManager.Instance.ShowFloatTips(1, "米饭 x1"); => 左图(米饭图标) + x1
    //循环里连续调用时会自动错开：第一条立即出现，之后每条比上一条晚 0.3 秒
    public void ShowFloatTips(int id, string text)
    {
        FloatTips floatTips = (FloatTips)CreateUI("res://UI/FloatTips.tscn");
        if (floatTips == null) return;

        // ── 计算这一条需要延迟多久出现 ──
        //注意：项目里 Scripts/UI/Time.cs 有个同名 Time 类（无命名空间），
        //会把 Godot 的 Time 单例遮住，所以这里必须写全限定名 Godot.Time
        float now = (float)Godot.Time.GetTicksMsec() / 1000f;   // 当前引擎时间（秒）
        // 本条最早可出现的时间 = 当前时间 与 排队时间 的较大者
        float spawnTime = Mathf.Max(now, _nextFloatTipsTime);
        float delay = spawnTime - now;
        // 下一条要比本条再晚 0.3 秒
        _nextFloatTipsTime = spawnTime + FloatTipsStagger;

        floatTips.ShowTips(id, text, delay);
    }




    //自动设置标签位置
    //前面的Control参数一般就是脚本挂在的地方的Control，一般在调用时直接写"this"即可
    //后面的Control参数是标签，需要生成后在脚本里获取到标签并传入

    public void SetSpwanPosition(Control item, Control tag)
    {

        Vector2 itemGlobalPos = item.GlobalPosition;

        float itemRight = itemGlobalPos.X + item.Size.X;
        float itemTop = itemGlobalPos.Y;


        Vector2 controlSize = tag.Size * tag.Scale;
        if (controlSize == Vector2.Zero)
        {
            controlSize = new Vector2(400, 500);
        }


        float controlX, controlY;

        // 屏幕宽度
        float screenWidth = GetViewport().GetVisibleRect().Size.X;

        // 右侧放得下
        if (itemRight + controlSize.X <= screenWidth)
        {
            controlX = itemRight;
        }
        //放不下
        else
        {
            controlX = itemGlobalPos.X - controlSize.X;
        }

        // 竖直方向：
        controlY = itemTop;
        if (controlY < 0)
        {
            controlY = 0;
        }
        if (controlY + controlSize.Y > GetViewport().GetVisibleRect().Size.Y)
        {
            controlY = GetViewport().GetVisibleRect().Size.Y - controlSize.Y;
        }

        // 4) 赋值
        tag.Position = new Vector2(
            ClampDetailX(controlX, controlSize.X, screenWidth),
            Mathf.Max(0, controlY));
    }

    internal static float ClampDetailX(float desiredX, float width, float screenWidth, float margin = 0) =>
        Mathf.Clamp(desiredX, margin, Mathf.Max(margin, screenWidth - width - margin));

    //通过id找到对应图标，大于10000的是属性，小于10000的是物品
    public Texture2D GetItemIcon(int ID)
    {
        var config = ConfigManager.Instance;
        if (ID < 10000)
            return config?.itemDic?.TryGetValue(ID, out var item) == true ? Item.GetIcon(item) : null;
        return GetEffectIcon(ID, config?.effectTypeDic);
    }

    private static readonly string[] EffectIconRoots =
    {
        "res://Assets/Images/UI/",
        "res://Assets/Images/UI/Battle/",
        "res://Assets/Images/UI/Explore/Strategy/",
    };

    internal static Texture2D GetEffectIcon(int id, IReadOnlyDictionary<int, EffectType> effects)
    {
        if (effects?.TryGetValue(id, out var effect) != true || string.IsNullOrEmpty(effect.ImageIcon))
            return null;

        foreach (string root in EffectIconRoots)
        {
            string path = root + effect.ImageIcon;
            if (ResourceLoader.Exists(path))
                return ResourceLoader.Load<Texture2D>(path);
        }
        return null;
    }

    internal static Texture2D GetMaterialIcon(int itemId) =>
        WarehouseItem.GetFittedIcon(Instance?.GetItemIcon(itemId));

    // 根据稀有度改变某个 Label 的文字颜色
    // rarity 对应：1=绿, 2=蓝, 3=紫, 4=橙
    // 用法示例：
    //   UIManager.Instance.SetLabelRarityColor(myLabel, itemRarity);
    public void SetLabelRarityColor(Label label, int rarity)
    {
        if (label == null) return;

        Color color;
        switch (rarity)
        {
            case 1:
                color = Color.FromHtml("#9fce94"); // 绿色
                break;
            case 2:
                color = Color.FromHtml("#5B83A5"); // 蓝色
                break;
            case 3:
                color = Color.FromHtml("#89699E"); // 紫色
                break;
            case 4:
                color = Color.FromHtml("#C28A4D"); // 橙色
                break;
            default:
                color = Colors.White;              // 未知稀有度用白色兜底
                break;
        }

        label.AddThemeColorOverride("font_color", color);
    }
}
