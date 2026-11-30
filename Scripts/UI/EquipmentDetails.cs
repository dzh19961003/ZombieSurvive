using Godot;
using MyProject;

public abstract partial class EquipmentDetails : Control
{
    [Export] public TextureRect[] Rarity;
    [Export] public Label nameLable;
    [Export] public Button BG;
    [Export] public TextureRect typeIcon;
    [Export] public TextureRect itemIcon;
    [Export] public Control stateTips;

    private TextureButton _actionButton;
    private Label _actionLabel;
    private Tween _actionTween;
    private Item _inventoryCell;
    private int _itemId;
    private EquipmentSlot _slot;
    private bool _unequip;

    public override void _Ready()
    {
        _actionButton = GetNode<TextureButton>("EquipButton");
        _actionLabel = _actionButton.GetNode<Label>("EatLabel");
        _actionButton.Pressed += AnimateAction;
        BG.Pressed += CloseDetails;
        VisibilityChanged += OnDetailVisibilityChanged;
    }

    public void InitialTips(int itemId) => InitializeEquipment(itemId, false, null);

    public void InitializeEquipment(int itemId, bool unequip, Item inventoryCell)
    {
        ResetAction();
        ClearSelection();
        if (!PlayerManager.TryGetEquipment(itemId, out var equipment))
        {
            Hide();
            return;
        }

        _itemId = itemId;
        _slot = (EquipmentSlot)equipment.Type;
        _unequip = unequip;
        _inventoryCell = inventoryCell;
        if (_inventoryCell != null) _inventoryCell.edge.Show();

        var item = ConfigManager.Instance.itemDic[itemId];
        itemIcon.Texture = UIManager.Instance.GetItemIcon(itemId);
        typeIcon.Texture = UIManager.Instance.SetItemRarityType(itemId);
        for (int i = 0; i < Rarity.Length; i++)
            Rarity[i].Visible = i == item.Rarity - 1;
        UIManager.Instance.SetLabelRarityColor(nameLable, item.Rarity);

        PopulateDetails(item, equipment);
        ShowEquipmentState(equipment);
        _actionButton.Show();
        _actionLabel.Text = unequip ? "卸下" : "装备";
        _actionButton.SelfModulate = unequip ? new Color(1f, 0.29f, 0.6f) : Colors.White;
        UpdateAction();
    }

    protected abstract void PopulateDetails(MyProject.Item item, Equip equipment);

    internal static BattleStatus FindBattleStatus(Equip equipment)
    {
        return equipment != null && equipment.StateID > 0 &&
            ConfigManager.Instance.battleStatusDic.TryGetValue(equipment.StateID, out var status) ? status : null;
    }

    private void ShowEquipmentState(Equip equipment)
    {
        var status = FindBattleStatus(equipment);
        var tips = (StateTips)stateTips;
        tips.Visible = status != null;
        if (status == null) return;

        tips.nameLabel.Text = BattleDescription.StatusName(status);
        tips.desLabel.Text = status.Des;
    }

    private void UpdateAction()
    {
        var player = PlayerManager.Instance;
        bool canChange = player != null && (_unequip
            ? player.GetEquippedItem(_slot) == _itemId
            : player.CanEquipItem(_itemId, _slot));
        _actionButton.Disabled = !canChange;
        if (!_unequip && player?.GetEquippedItem(_slot) == _itemId)
            _actionLabel.Text = "已装备";
    }

    private void AnimateAction()
    {
        if (_actionTween != null || !_actionButton.IsVisibleInTree()) return;

        _actionButton.PivotOffset = _actionButton.Size * 0.5f;
        _actionTween = CreateTween().SetTrans(Tween.TransitionType.Quad);
        _actionTween.TweenProperty(_actionButton, "scale", Vector2.One * 0.90f, 0.075);
        _actionTween.TweenProperty(_actionButton, "scale", Vector2.One, 0.105);
        _actionTween.TweenCallback(Callable.From(ApplyAction));
    }

    private void ApplyAction()
    {
        _actionTween = null;
        var player = PlayerManager.Instance;
        bool changed = _unequip
            ? player.TryUnequipItem(_slot, _itemId)
            : player.TryEquipItem(_itemId, _slot);
        if (changed) Hide();
        else UpdateAction();
    }

    private void CloseDetails()
    {
        if (_actionTween == null) Hide();
    }

    private void OnDetailVisibilityChanged()
    {
        if (IsVisibleInTree()) return;
        ResetAction();
        ClearSelection();
    }

    private void ResetAction()
    {
        _actionTween?.Kill();
        _actionTween = null;
        _actionButton.Scale = Vector2.One;
    }

    private void ClearSelection()
    {
        if (IsInstanceValid(_inventoryCell)) _inventoryCell.edge.Hide();
        _inventoryCell = null;
    }
}
