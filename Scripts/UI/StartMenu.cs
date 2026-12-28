using Godot;
using MyProject;
using System.Threading.Tasks;

/// <summary>
/// 开始菜单：新游戏、继续游戏、游戏设置。
/// 由 UIManager 在启动时显示（ShowUI 缓存，关闭后可直接 HideUI）。
/// </summary>
public partial class StartMenu : Control
{
    private const double PullbackSeconds = 2.0;
    private const float TitleAspect = 3f;

    private StartMenuSunset _sunset;
    private TextureRect _title;
    private float _titleHalfHeight = 150f;
    private float _titleAlpha;
    private Control _buttons;
    private Button continueBtn;
    private StartMenuSettings _settings;
    private StartMenuTalents _talents;
    private StartMenuNewGame _newGameSetup;
    private AudioStreamPlayer _theme;
    private Tween _themeFade;
    private Tween _intro;

    public override void _Ready()
    {
        _theme = new AudioStreamPlayer
        {
            Name = "MenuTheme",
            Bus = "Music",
            Stream = GD.Load<AudioStream>("res://Assets/sound/daybreak.mp3"),
            VolumeDb = -5f
        };
        AddChild(_theme);
        _sunset = GetNode<StartMenuSunset>("Sunset");
        _title = GetNode<TextureRect>("Title");
        _buttons = GetNode<Control>("BtnBox");
        _settings = GetNode<StartMenuSettings>("Settings");
        _talents = GetNode<StartMenuTalents>("SurvivalTalents");
        _newGameSetup = GetNode<StartMenuNewGame>("NewGameSetup");
        continueBtn = GetNode<Button>("BtnBox/ContinueBtn");
        var newGameBtn = GetNode<Button>("BtnBox/NewGameBtn");
        var talentsBtn = GetNode<Button>("BtnBox/TalentsBtn");
        var settingsBtn = GetNode<Button>("BtnBox/SettingsBtn");
        ButtonPressScale.AttachButtonsWithClick(newGameBtn, continueBtn, talentsBtn, settingsBtn);

        newGameBtn.Pressed += OnNewGamePressed;
        continueBtn.Pressed += OnContinuePressed;
        talentsBtn.Pressed += _talents.Show;
        settingsBtn.Pressed += _settings.Show;
        _settings.VisibilityChanged += SyncButtonsVisibility;
        _talents.VisibilityChanged += SyncButtonsVisibility;
        _newGameSetup.VisibilityChanged += SyncButtonsVisibility;
        _newGameSetup.StartConfirmed += StartNewGame;

        Resized += PositionMenu;
        VisibilityChanged += OnMenuVisibilityChanged;
        PositionMenu();
        OnMenuVisibilityChanged();
    }

    private void PositionMenu()
    {
        if (Size.Y <= 0f) return;

        // 在平板比例下人物的腿已经靠近底边，先把按钮移到人物右侧。
        float aspect = Size.X / Size.Y;
        float buttonX = Mathf.Lerp(0.5f, 0.75f, Mathf.SmoothStep(0.58f, 0.69f, aspect));
        float bottom = Mathf.Lerp(0.842f, 0.865f, Mathf.SmoothStep(0.56f, 0.65f, aspect));
        CenterAt(_buttons, buttonX, Mathf.Lerp(bottom, 0.68f, Mathf.SmoothStep(0.68f, 1.55f, aspect)));

        // 横屏时天空变窄，标题收至右侧并让出太阳所在的中线。
        float landscape = Mathf.SmoothStep(1f, 1.3f, aspect);
        float titleY = Mathf.Lerp(0.218f, 0.29f, Mathf.SmoothStep(1.25f, 1.65f, aspect));
        CenterAt(_title, Mathf.Lerp(0.5f, 0.75f, landscape), titleY);
        float halfWidth = Mathf.Min(Size.X * Mathf.Lerp(0.417f, 0.19f, landscape), 620f);
        _titleHalfHeight = halfWidth / TitleAspect;
        _title.OffsetLeft = -halfWidth;
        _title.OffsetRight = halfWidth;
        ApplyTitleVerticalOffsets();
    }

    private static void CenterAt(Control control, float x, float y)
    {
        control.SetAnchor(Side.Left, x, keepOffset: true);
        control.SetAnchor(Side.Right, x, keepOffset: true);
        control.SetAnchor(Side.Top, y, keepOffset: true);
        control.SetAnchor(Side.Bottom, y, keepOffset: true);
    }

    private void OnMenuVisibilityChanged()
    {
        UpdateTheme();
        _intro?.Kill();
        if (!IsVisibleInTree())
        {
            _settings.Hide();
            _talents.Hide();
            _newGameSetup.Hide();
            return;
        }

        // 只锁定交互，避免淡入完成时三个按钮突然从灰色变亮。
        _buttons.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Disabled;
        _buttons.FocusBehaviorRecursive = FocusBehaviorRecursiveEnum.Disabled;
        CallDeferred(nameof(SyncContinueBtn));
        UpdateIntro(0f);
        _intro = CreateTween();
        _intro.TweenMethod(Callable.From<float>(UpdateIntro), 0f, 1f, PullbackSeconds);
        _intro.TweenCallback(Callable.From(() =>
        {
            _buttons.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Inherited;
            _buttons.FocusBehaviorRecursive = FocusBehaviorRecursiveEnum.Inherited;
        }));
    }

    private void SyncButtonsVisibility()
    {
        _buttons.Visible = !_settings.Visible && !_talents.Visible && !_newGameSetup.Visible;
    }

    private void UpdateIntro(float progress)
    {
        _sunset.SetPullbackProgress(progress);
        _titleAlpha = Mathf.SmoothStep(0.53f, 0.92f, progress);
        _title.Modulate = new Color(1f, 1f, 1f, _titleAlpha);
        ApplyTitleVerticalOffsets();
        _buttons.Modulate = new Color(1f, 1f, 1f, Mathf.SmoothStep(0.72f, 1f, progress));
    }

    private void ApplyTitleVerticalOffsets()
    {
        float slide = 22f * (1f - _titleAlpha);
        _title.OffsetTop = -_titleHalfHeight + slide;
        _title.OffsetBottom = _titleHalfHeight + slide;
    }

    public void SyncContinueBtn()
    {
        continueBtn.Disabled = SaveManager.Instance?.HasSaveFile() != true;
    }

    private void UpdateTheme()
    {
        _themeFade?.Kill();
        if (IsVisibleInTree())
        {
            _theme.VolumeDb = -5f;
            _theme.Play();
        }
        else if (_theme.Playing)
        {
            _themeFade = CreateTween();
            _themeFade.TweenProperty(_theme, "volume_linear", 0f, 0.85);
            _themeFade.TweenCallback(Callable.From(_theme.Stop));
        }
    }

    private void OnNewGamePressed()
    {
        // 有存档 → 弹确认删档后再进入初始天赋选择弹窗；没存档 → 直接进弹窗
        if (SaveManager.Instance != null && SaveManager.Instance.HasSaveFile())
        {
            var tips = UIManager.Instance.ShowCommonTips("新游戏", "是否放弃当前游戏并开启新的游戏？");
            tips.OnConfirm = OpenNewGameSetupAfterDeleteSave;
            // 取消：留在开始菜单（弹窗自己收起）
        }
        else
        {
            _newGameSetup.Show();
        }
    }

    private void OpenNewGameSetupAfterDeleteSave()
    {
        // 先删本地存档文件，避免下次"继续游戏"读到旧档
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.DeleteSaveFile();
            SyncContinueBtn();
        }
        _newGameSetup.Show();
    }

    private void StartNewGame(int[] selectedTalents, int difficulty)
    {
        if (SaveManager.Instance != null && SaveManager.Instance.HasSaveFile())
        {
            SaveManager.Instance.DeleteSaveFile();
        }

        // 随机一个剧本，并把天数/进度重置，同时装配玩家选定的初始天赋
        GameManager.Instance.NewGameStart(selectedTalents);

        // 关掉开始菜单，进入游戏主界面
        UIManager.Instance.HideUI(Paths.StartMenu);
        UIManager.Instance.ShowUI(Paths.MainUI);

        // 第一天早上也要弹日记
        OpenDiary();
    }

    private void OnContinuePressed()
    {
        // 点击时再次确认存档仍然存在。
        if (SaveManager.Instance == null || !SaveManager.Instance.HasSaveFile())
        {
            return;
        }
        ContinueGame();
    }

    private void ContinueGame()
    {
        // 1. 读档：SaveManager 自动分发给 GameManager（天数/剧本）、
        //    PlayerManager、PlantManager 等所有 "Save" 组节点
        SaveManager.Instance.Load();

        // 2. 把 GameManager 重置为"当前天的早晨"（探索流程清空重来）
        GameManager.Instance.RestoreToMorning();

        // 3. 关掉开始菜单，进入主界面
        UIManager.Instance.HideUI(Paths.StartMenu);
        UIManager.Instance.ShowUI(Paths.MainUI);

        // 4. 弹当天日记（逐字打印）
        OpenDiary();
    }

    /// <summary>
    /// 打开日记面板，打印当前天数 + 当前剧本对应的内容。
    /// 转场淡出后保留透明黑幕，直到日记第一行开始书写。
    /// 没有对应日记时仍会弹出（只是正文为空），避免"漏天"。
    /// </summary>
    public static async void OpenDiary(double tentHealing = 0)
    {
        var game = GameManager.Instance;
        int day = game.DayCount;
        var ui = UIManager.Instance;
        BaseZombiePreview breach = null;
        Enemy enemy = null;
        if (game.MorningBreachEnemy is > 0 and var id)
        {
            if (ConfigManager.Instance.enemyDic.TryGetValue(id, out enemy))
                breach = ui.GetTree().GetFirstNodeInGroup(BaseZombiePreview.Group) as BaseZombiePreview;
            if (breach == null) GD.PushWarning($"第{day}天无法播放破门，请检查基地节点和敌人 #{id}。");
        }
        var layer = await ShowDayTransition(day, breach);
        if (breach != null)
        {
            try
            {
                await breach.PlayBreach();
                // 预警接管输入，透明幕布不能盖住战斗按钮。
                layer.Hide();
                var finished = new TaskCompletionSource();
                if (ui.OpenBaseBattle(enemy, () => finished.TrySetResult()))
                    await finished.Task;
                else
                    GD.PushWarning("基地遭遇战启动失败。");
            }
            finally
            {
                layer.Show();
                breach.EndBreach();
            }
        }

        // 主界面已可见，停顿和翻页期间仍由黑幕拦截点击。
        await Task.Delay(500);
        UIManager.Instance.ShowStatusChange(ExplorationNoticeKind.Health, tentHealing);
        if (UIManager.Instance.ShowUI(Paths.DiaryUI) is not DiaryUI diary)
        {
            layer.QueueFree();
            return;
        }

        string text = GameManager.Instance.GetDiaryTextForCurrentDay();
        if (OS.IsDebugBuild())
        {
            // 日记接管输入后，GM 按钮可以在翻页期间直接关闭。
            layer.QueueFree();
        }
        else
        {
            void ReleaseCurtain()
            {
                if (IsInstanceValid(layer)) layer.QueueFree();
            }
            diary.WritingStarted += ReleaseCurtain;
            diary.Hidden += ReleaseCurtain;
        }
        diary.Show(day, text);
    }

    /// <summary>
    /// 黑屏和“第X天”同步淡入，停留 1 秒后淡出。返回的全屏遮挡层由 OpenDiary 释放。
    /// 16ms一帧的 Task.Delay 控制节奏（项目里 TextTyper 已验证此写法可用）。
    /// </summary>
    private static async Task<CanvasLayer> ShowDayTransition(int day, BaseZombiePreview breach)
    {
        var layer = new CanvasLayer { Layer = 100 };
        UIManager.Instance.AddChild(layer);

        // 全屏黑幕
        var black = new ColorRect
        {
            Color = new Color(0, 0, 0, 1),
            AnchorRight = 1,
            AnchorBottom = 1,
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both,
            MouseFilter = Control.MouseFilterEnum.Stop, // 转场期间挡住下层点击
        };
        black.SetAnchorsPreset(Control.LayoutPreset.FullRect, false);
        black.Modulate = new Color(1, 1, 1, 0); // 先全透明
        layer.AddChild(black);

        // 中央"第X天"
        var label = new Label
        {
            Text = "第" + day + "天",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AnchorRight = 1,
            AnchorBottom = 1,
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect, false);
        label.AddThemeFontSizeOverride("font_size", 96);
        label.AddThemeColorOverride("font_color", new Color(0.95f, 0.9f, 0.75f, 1));
        label.Modulate = new Color(1, 1, 1, 0); // 先全透明
        layer.AddChild(label);

        // ===== 淡入 0.25s（黑幕和文字同步）=====
        for (int f = 0; f < 15; f++)
        {
            float a = (f + 1) / 15f; // 0→1
            black.Modulate = new Color(1, 1, 1, a);
            label.Modulate = new Color(1, 1, 1, a);
            await Task.Delay(16);
        }
        black.Modulate = new Color(1, 1, 1, 1);
        label.Modulate = new Color(1, 1, 1, 1);

        // ===== 黑幕停留 1s（黑底上"第X天"画面保持 1 秒，再开始淡出）=====
        await Task.Delay(1000);
        // 黑幕下切到楼下，避免先闪现楼顶和设施按钮。
        breach?.PrepareBreach();

        // ===== 淡出 0.25s =====
        for (int f = 15; f >= 0; f--)
        {
            float a = f / 15f; // 1→0
            black.Modulate = new Color(1, 1, 1, a);
            label.Modulate = new Color(1, 1, 1, a);
            await Task.Delay(16);
        }

        return layer;
    }
}
