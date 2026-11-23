using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class BattleBuffV2Verification : Node
{
    public override void _Ready() => CallDeferred(nameof(Verify));

    private async void Verify()
    {
        try
        {
            var config = new ConfigManager();
            AddChild(config);
            var player = new PlayerManager();
            AddChild(player);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var kit = new Dictionary<EquipmentSlot, Equip>
            {
                [EquipmentSlot.Weapon] = config.equipDic[536],
                [EquipmentSlot.Armor] = config.equipDic[525],
                [EquipmentSlot.Helmet] = config.equipDic[505],
                [EquipmentSlot.Accessory] = config.equipDic[4],
            };
            var talents = new[] { config.talentDic[15], config.talentDic[16], config.talentDic[17], config.talentDic[18] };
            var screen = Open(config.enemyDic[3], player, new BattleDebugLoadout(kit, talents));
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var stage = screen.GetNode<Control>("Stage");
            var row = stage.GetNode<HBoxContainer>("StatusDisplay/PlayerStatuses");
            string[] expected = { "knife", "shirt", "helmet", "ring", "talent" };
            var buttons = row.GetChildren().OfType<TextureButton>().ToArray();
            Check(buttons.Length == expected.Length, "Five player buffs");
            for (int index = 0; index < expected.Length; index++)
            {
                var button = buttons[index];
                var glyph = button.GetChild<TextureRect>(0);
                Check(button.Visible && glyph.Texture.ResourcePath.EndsWith($"battle_buff_{expected[index]}.png"), $"New icon {expected[index]}");
                Check(glyph.Texture.GetWidth() == 32 && glyph.Texture.GetHeight() == 32 && glyph.Size == new Vector2(32, 32),
                    "Glyph uses 32×32 native pixels");
            }
            await Capture("battle-player-buff-v2-icons");

            Click(Center(buttons[0]));
            var details = stage.GetNode<Control>("BuffDetails");
            var title = details.GetNode<Label>("Title");
            var scroll = details.GetNode<ScrollContainer>("Scroll");
            var labels = scroll.GetNode<VBoxContainer>("Paragraphs");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var description = labels.GetChild<Label>(0);
            Check(details.Visible && title.Text == kit[EquipmentSlot.Weapon].Name && labels.GetChildCount() == 1 &&
                description.Text == kit[EquipmentSlot.Weapon].EffectDes, "Weapon details retain title and effect");
            float minThreeLines = 113 + 3 * description.GetLineHeight() + 2 * description.GetThemeConstant("line_spacing");
            Check(Math.Abs(details.Size.Y - minThreeLines) < 0.5, "Three-line minimum");
            float shortHeight = details.Size.Y;

            Click(Center(buttons[4]));
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(title.Text == "战斗天赋" && labels.GetChildCount() == talents.Length && labels.GetThemeConstant("separation") == 16, "Named talent paragraphs with separate spacing");
            for (int index = 0; index < talents.Length; index++)
                Check(labels.GetChild<Label>(index).Text == $"{talents[index].Name}：{talents[index].Effect}", "Talent name precedes its effect");
            Check(details.Size.Y > shortHeight, "Details adapt to talent list");
            var first = labels.GetChild<Label>(0);
            var second = labels.GetChild<Label>(1);
            Check(second.Position.Y - first.Position.Y - first.Size.Y >= 15.9, "Rendered spacing between paragraphs");
            await Capture("battle-player-buff-v2-talents");
            Click(Center(buttons[4]));
            Check(!details.Visible, "Same icon closes the tooltip");
            row.Position += new Vector2(330, 0);
            Click(Center(buttons[4]));
            Check(Math.Abs(details.Position.X + details.Size.X - stage.Size.X + 16) < 0.1, "Right clamp remains");
            screen.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var longTalents = Enumerable.Range(1, 22).Select(index => new Talent
            {
                ID = index + 700,
                Name = $"测试天赋 {index}",
                Effect = "长文本应正常换行，并在超过屏幕可用高度时通过滚动继续显示。",
                BattleEffect = 104,
                BattleEffectNum = 1,
            }).ToArray();
            var longBattle = Open(config.enemyDic[3], player, new BattleDebugLoadout(kit, longTalents));
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var longStage = longBattle.GetNode<Control>("Stage");
            Click(Center(longStage.GetNode<TextureButton>("StatusDisplay/PlayerStatuses/Talent")));
            var longDetails = longStage.GetNode<Control>("BuffDetails");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var longScroll = longDetails.GetNode<ScrollContainer>("Scroll");
            Check(longScroll.GetVScrollBar().Visible && longDetails.Position.Y + longDetails.Size.Y <= longStage.Size.Y - 15,
                "Long list stays within the screen and scrolls");
            var center = Center(longScroll);
            GetViewport().PushInput(new InputEventMouseButton { Position = center, GlobalPosition = center, ButtonIndex = MouseButton.WheelDown, Pressed = true, Factor = 1 }, true);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(longScroll.ScrollVertical > 0, "Scrolling reaches further talent effects");
            GD.Print("BATTLE BUFF V2 VERIFICATION PASSED");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private BattleScreen Open(Enemy enemy, PlayerManager player, BattleDebugLoadout loadout)
    {
        var battle = GD.Load<PackedScene>(BattleScreen.ScenePath).Instantiate<BattleScreen>();
        battle.Initialize(enemy, new BattleSession(player), null, loadout);
        AddChild(battle);
        battle.SetProcess(false);
        return battle;
    }

    private static Vector2 Center(Control control) => control.GetGlobalTransformWithCanvas() * (control.Size / 2);

    private void Click(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = true }, true);
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false }, true);
    }

    private async Task Capture(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var path = ProjectSettings.GlobalizePath($"res://.godot/{name}.png");
        Check(GetViewport().GetTexture().GetImage().SavePng(path) == Error.Ok, $"Capture {name}");
    }

    private static void Check(bool passed, string expectation)
    {
        if (!passed) throw new InvalidOperationException(expectation);
    }
}
