using Godot;
using MyProject;
using System;

public partial class DetailsWeapon : EquipmentDetails
{
    [Export] public Label damageLable;
    [Export] public Label baseDamageLable;
    [Export] public Label strongAddLabel;
    [Export] public Label speedAddLabel;
    [Export] public Label brainAddLabel;
    [Export] public Label effectLabel;
    [Export] public Label noEffectLabel;
    [Export] public Label armorDes;
    [Export] public Label weaponDes;

    protected override void PopulateDetails(MyProject.Item item, Equip equipment)
    {
        var player = PlayerManager.Instance;
        bool isWeapon = equipment.Type == (int)EquipmentSlot.Weapon;
        nameLable.Text = equipment.Name;
        weaponDes.Visible = isWeapon;
        armorDes.Visible = !isWeapon;
        baseDamageLable.Text = (isWeapon ? equipment.Damage : equipment.Defence).ToString();
        double total = isWeapon ? player.GetWeaponDamage(equipment) : equipment.Defence
            + player.Strength * equipment.StrongAdd
            + player.Agility * equipment.SpeedAdd
            + player.Intelligence * equipment.BrainAdd;
        damageLable.Text = Math.Round(total, 1).ToString();

        strongAddLabel.Text = $"x{equipment.StrongAdd}";
        speedAddLabel.Text = $"x{equipment.SpeedAdd}";
        brainAddLabel.Text = $"x{equipment.BrainAdd}";

        effectLabel.Text = equipment.EffectDes ?? "";
        effectLabel.Visible = !string.IsNullOrWhiteSpace(effectLabel.Text);
        noEffectLabel.Visible = !effectLabel.Visible;
        ShowEquipmentState(equipment.HasState == 1 ? equipment.StateID : 0);
    }
}
