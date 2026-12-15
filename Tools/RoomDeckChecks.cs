using Godot;
using MyProject;
using System;
using System.Linq;

// Headless integration checks. Only the in-memory configuration and save dictionary are used.
public partial class RoomDeckChecks : Node
{
    private static void Check(bool result, string name)
    {
        if (!result) throw new InvalidOperationException(name);
        GD.Print("PASS ", name);
    }

    public override async void _Ready()
    {
        try
        {
            var config = new ConfigManager();
            AddChild(config);
            AddChild(new PlayerManager());
            var gm = new GameManager();
            AddChild(gm);
            var ui = new UIManager();
            AddChild(ui);
            var room = config.roomDic[1];
            Check(room.BagChance is >= 0 and <= 100, "room config");
            room.BossPool = room.EnemyPool = 1001;
            room.SubTask = new();
            room.TriggerProgress = new();
            var deck = gm.EnterDeck(room);
            Check(deck.Slots[0].Kind == CardKind.Quick && deck.Empty, "initial hand");
            Check(deck.Miss(29) && deck.Miss(0) && !deck.Miss(0) && !deck.Miss(30), "miss protection");
            gm.RefreshDeck(room, 0, true, true);
            Check(deck.Blocked && deck.Noise(new(CardKind.Quick)) == 15, "noise penalty");
            gm.RefreshDeck(room, 1, true, true);
            Check(deck.Slots.All(c => c.Kind == CardKind.Zombie), "two zombies");
            var saved = gm.GetSaveData();
            gm.LoadSaveData(saved);
            deck = gm.EnterDeck(room);
            Check(deck.Slots.All(c => c.Kind == CardKind.Zombie), "persistent hand");
            gm.RefreshDeck(room, 0);
            gm.RefreshDeck(room, 1);
            room.BagChance = 100;
            for (int i = 0; i < 2; i++)
            {
                gm.RefreshDeck(room, 0, false, true);
                Check(deck.Slots[0].Kind == CardKind.Bag, "repeat reward");
                gm.RefreshDeck(room, 0);
                Check(deck.Empty, "free actions cannot farm");
            }
            config.exploreEventDic[5] = new ExploreEvent { ID = 5, EventType = 103 };
            room.SubTask.Add(5);
            room.TriggerProgress.Add(70);
            gm.SetRoomExploreNum(1, 2);
            gm.RefreshDeck(room, 0, true, true);
            Check(deck.Blocked && deck.HasQuest, "simultaneous quest and zombie");
            gm.RefreshDeck(room, 0);
            gm.SetRoomExploreNum(1, 1);
            Check(!deck.CanSearch(1), "reserve quest attempt");
            gm.MarkRoomSubTaskDone(1,5);
            gm.CostRoomExploreNum(1);
            gm.RefreshDeck(room, 1, true, true);
            Check(deck.Slots[1].Kind == CardKind.Elite && deck.All.Count(c => c.Enemy) == 1 &&
                  !gm.IsRoomExplored(room), "elite overrides noise and blocks completion");
            var scene = GD.Load<PackedScene>("res://UI/Explore/ExploreStrategyUI.tscn").Instantiate<ExploreStrategyUI>();
            AddChild(scene);
            Check(scene.quickBtn.action.Disabled && !scene.carefulBtn.action.Disabled, "last battle playable");
            scene.leaveBtn.EmitSignal(Button.SignalName.Pressed);
            Check(!ui.GetChildren().OfType<RoomChooseUI>().Any(), "blocked retreat");
            deck.EliteDefeated = true;
            gm.RefreshDeck(room, 1);
            scene.RefreshAll();
            Check(scene.quickBtn.action.Disabled && scene.carefulBtn.action.Disabled &&
                scene.desLabel.Text == "这里已经没有什么可探索的了。" && scene.IsInsideTree() &&
                gm.IsRoomExplored(room), "manual exit");
            foreach (CardKind k in Enum.GetValues<CardKind>()) scene.quickBtn.Display(new(k),10,false,false);
            var queue = new RoomDeck();
            queue.Slots[0] = new(CardKind.Bag);
            queue.Deal(1, 3, new(){5}, false, true, false, 80);
            Check(queue.Waiting.Count == 1 && queue.Slots[0].Kind == CardKind.Bag, "preserve held reward");
            queue.Deal(1, 3, new(){5}, false, false, false, 80);
            Check(queue.Waiting.Count == 0 && queue.Slots[1].Kind == CardKind.Quest, "drain queue");
            deck.Slots[1] = new(CardKind.Bag);
            scene.RefreshAll();
            int before = gm.GetBagItemCount(8);
            scene.carefulBtn.action.EmitSignal(Button.SignalName.Pressed);
            Check(gm.GetBagItemCount(8) == before + 1 && deck.Empty, "bag pickup after last attempt");
            gm.SetRoomExploreNum(1, 3);
            gm.exploreNoise = 99;
            deck.Misses = 2;
            Engine.TimeScale = 5;
            deck.Slots[1] = new(CardKind.Quick);
            scene.RefreshAll();
            int stamina = PlayerManager.Instance.ExploreStamina;
            scene.carefulBtn.action.EmitSignal(Button.SignalName.Pressed);
            Check(gm.exploreNoise == 9 && gm.GetRoomExploreNum(1,8) == 2 &&
                PlayerManager.Instance.ExploreStamina == stamina-1 &&
                deck.Slots[1].Kind == CardKind.Zombie, "second slot quick search and overflow");
            await ToSignal(GetTree().CreateTimer(4), SceneTreeTimer.SignalName.Timeout);
            var choices = ui.GetChildren().OfType<ExploreChooseUI>().Single();
            Check(choices.strategy == scene, "quick event pool opened");
            ui.DeleteUI(choices);
            scene.ReturnFromSearch();
            deck.Slots[0] = new(CardKind.Careful);
            scene.RefreshAll();
            scene.quickBtn.action.EmitSignal(Button.SignalName.Pressed);
            Check(gm.exploreNoise == 34 && PlayerManager.Instance.ExploreStamina == stamina-3,
                "careful search with zombie");
            await ToSignal(GetTree().CreateTimer(4), SceneTreeTimer.SignalName.Timeout);
            choices = ui.GetChildren().OfType<ExploreChooseUI>().Single();
            Check(choices.strategy == scene, "careful event pool opened");
            ui.DeleteUI(choices);
            scene.ReturnFromSearch();
            scene.Defeat();
            await ToSignal(GetTree().CreateTimer(5), SceneTreeTimer.SignalName.Timeout);
            Check(ui.GetChildren().OfType<RoomChooseUI>().Any() && deck.Blocked, "test defeat returns to room selection");
            foreach (var audio in ui.FindChildren("*", "AudioStreamPlayer", true, false).OfType<AudioStreamPlayer>())
                audio.Stop();
            Engine.TimeScale = 1;
            ui.QueueFree();
            await ToSignal(GetTree().CreateTimer(0.75), SceneTreeTimer.SignalName.Timeout);
            GD.Print("ROOM TESTS PASSED");
            GetTree().Quit();
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }
}
