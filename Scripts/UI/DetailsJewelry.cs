using Godot;
using MyProject;

public partial class DetailsJewelry : EquipmentDetails
{
    [Export] public Label effectLable;

    protected override void PopulateDetails(MyProject.Item item, Equip equipment)
    {
        nameLable.Text = item.Name;
        effectLable.Text = string.IsNullOrWhiteSpace(equipment.EffectDes) ? "无特殊效果" : equipment.EffectDes;
        ShowEquipmentState(equipment.HasState == 1 ? equipment.StateID : item.BuffID);
    }
}
