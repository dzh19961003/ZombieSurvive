using Godot;
using MyProject;

public partial class BuildingTips : Control
{
    private const string ScenePath = "res://UI/Explore/BuildingTips.tscn";
    private static readonly Color DifficultyFull = new("#FF9B38");
    private static readonly Color DifficultyEmpty = new("#4C6678");
    private static readonly Color SupplyFull = new("#4FC4F5");
    private static readonly Color SupplyEmpty = new("#133347");
    private static readonly StyleBoxFlat SupplyPipFull = CreateSupplyPipStyle(
        new Color(0.309804f, 0.768627f, 0.960784f, 1f),
        new Color(0.619608f, 0.909804f, 1f, 0.9f));
    private static readonly StyleBoxFlat SupplyPipEmpty = CreateSupplyPipStyle(
        new Color(0.0745098f, 0.2f, 0.278431f, 0.9f),
        new Color(0.141176f, 0.301961f, 0.4f, 0.85f));

    [Export] private Label nameLabel;
    [Export] private TextureRect buildingPortrait;
    [Export] private HBoxContainer star;
    [Export] private Label desLabel;
    [Export] private BaseButton confirmBtn;
    [Export] private Button cancelBtn;
    [Export] private HBoxContainer foodStars;
    [Export] private HBoxContainer medicStars;
    [Export] private HBoxContainer equipStars;
    [Export] private HBoxContainer materialStars;
    [Export] private ProgressBar progressBar;
    [Export] private Label progressLabel;
    [Export] private ScrollContainer descriptionScroll;
    [Export(PropertyHint.Range, "0,100,1")] public int previewProgress = 10;

    private readonly PopupEffect popupEffect = new();
    private Control popupFrame;
    private int buildingID;
    private bool enteringBuilding;

    public override void _Ready()
    {
        popupFrame = GetNode<Control>("Frame");
        ButtonPressScale.AttachButtonsWithClick(cancelBtn, confirmBtn);
        cancelBtn.Pressed += Close;
        confirmBtn.Pressed += Confirm;
        VisibilityChanged += () =>
        {
            if (IsVisibleInTree() && buildingID > 0) RefreshProgress();
        };

        // 单独运行场景时保留可检查的示例；游戏内由 InitialTips 绑定真实建筑。
        if (ConfigManager.Instance == null || GameManager.Instance == null)
        {
            SetDifficulty(2);
            SetSupply(foodStars, 2);
            SetSupply(medicStars, 1);
            SetSupply(equipStars, 1);
            SetSupply(materialStars, 3);
            SetProgress(previewProgress);
        }
    }

    public void InitialTips(int ID)
    {
        var config = ConfigManager.Instance;
        if (config == null || !config.buildingDic.TryGetValue(ID, out Building building)) return;

        buildingID = ID;
        nameLabel.Text = building.Name;
        buildingPortrait.Texture = Buildings.LoadPortrait(building.Image);
        desLabel.Text = building.Des;
        descriptionScroll.ScrollVertical = 0;
        SetDifficulty(building.Stars);
        SetSupply(foodStars, building.Food);
        SetSupply(medicStars, building.Medic);
        SetSupply(equipStars, building.Equip);
        SetSupply(materialStars, building.Material);
        RefreshProgress();
        popupEffect.Play(popupFrame);
    }

    public void RefreshProgress()
    {
        SetProgress(GameManager.Instance?.GetBuildingExploreProgress(buildingID) ?? 0);
    }

    private void SetProgress(int progress)
    {
        int value = Mathf.Clamp(progress, 0, 100);
        progressBar.Value = value;
        progressLabel.Text = $"{value}%";
    }

    private void SetDifficulty(int rating)
    {
        int value = Mathf.Clamp(rating, 0, 5);
        for (int i = 0; i < star.GetChildCount(); i++)
            star.GetChild<Control>(i).Modulate = i < value ? DifficultyFull : DifficultyEmpty;
    }

    private static StyleBoxFlat CreateSupplyPipStyle(Color bg, Color border)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusBottomLeft = 6,
        };
    }

    private static void SetSupply(HBoxContainer row, int rating)
    {
        int value = Mathf.Clamp(rating, 0, 5);
        for (int i = 0; i < row.GetChildCount(); i++)
        {
            var child = row.GetChild(i);
            if (child is Panel pip)
                pip.AddThemeStyleboxOverride("panel", i < value ? SupplyPipFull : SupplyPipEmpty);
            else if (child is ColorRect rect)
                rect.Color = i < value ? SupplyFull : SupplyEmpty;
        }
    }

    private void Close()
    {
        if (UIManager.Instance != null) UIManager.Instance.HideUI(ScenePath);
        else Hide();
    }

    private void Confirm()
    {
        var game = GameManager.Instance;
        var ui = UIManager.Instance;
        if (enteringBuilding || game == null || ui == null || buildingID <= 0) return;

        if (game.CurrentTimePeriod == 1)
        {
            EnterExplore();
        }
        else if (game.CurrentTimePeriod == 2)
        {
            var tips = (CommonTips)ui.ShowUI(Paths.ExploreAgain);
            tips.SpawnTips("第二次探索", "临近黄昏，丧尸的能力会显著提升。");
            tips.OnConfirm = EnterExplore;
        }
        else
        {
            ui.ShowCommonTips2("今天已经太晚了，明天再来继续探索吧");
        }
    }

    public void EnterExplore()
    {
        var game = GameManager.Instance;
        var ui = UIManager.Instance;
        int destination = buildingID;
        if (enteringBuilding || game == null || ui == null ||
            ConfigManager.Instance?.buildingDic.TryGetValue(destination, out var building) != true)
            return;

        enteringBuilding = true;
        ui.HideUI(ScenePath);
        ExploreTransition.PlayEntry(ui, "BuildingEntryTransition", $"正在进入{building.Name}",
            onCovered: () =>
            {
                var previous = (game.currentBuildingID, game.roomID, game.exploreState, game.exploreLayer);
                game.currentBuildingID = destination;
                game.roomID = 0; // 新一轮探索从建筑入口开始，选房后再记录实际房间。
                game.exploreState = 1;
                game.exploreLayer = 1;
                if (ui.CreateUI("res://UI/Explore/RoomChooseUI.tscn") == null)
                {
                    (game.currentBuildingID, game.roomID, game.exploreState, game.exploreLayer) = previous;
                    return;
                }

                game.BeginBuildingExploration();
                ui.SetInsideExplorationBuilding(true);
                game.AdvanceTime();
            },
            onRevealed: () => enteringBuilding = false);
    }

    public override void _Input(InputEvent input)
    {
        if (enteringBuilding) GetViewport().SetInputAsHandled();
    }
}
