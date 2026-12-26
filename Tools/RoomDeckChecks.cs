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
            gm.RecordExplorationCardFlip();
            gm.RecordExplorationCardFlip();
            Check(gm.SafeHouseChance == 4 && Consts.SafeHouseExploreStaminaRecovery == 5 &&
                Consts.SafeHouseHealthRecovery == 0.20, "safe house progression and recovery");
            gm.BeginBuildingExploration();
            Check(gm.SafeHouseChance == 0, "safe house resets on building entry");
            room.BossPool = room.EnemyPool = 1001;
            room.SubTask = new();
            room.TriggerProgress = new();
            var deck = gm.EnterDeck(room);
            Check(deck.Slots[0].Kind == CardKind.Quick && deck.Empty, "initial hand");
            int missChance = Consts.QuickExploreMissChance;
            Check(!deck.Miss(missChance), "miss threshold");
            if (missChance > 0)
                Check(deck.Miss(missChance - 1) && deck.Miss(0) && !deck.Miss(0), "miss protection");
            gm.RefreshDeck(room, 0, true, true);
            Check(deck.Blocked && deck.Noise(new(CardKind.Quick)) == 2f &&
                deck.Noise(new(CardKind.Careful)) == 3f, "noise penalty");
            gm.RefreshDeck(room, 1, true, true);
            Check(deck.Slots.All(c => c.Kind == CardKind.Zombie), "two zombies");
            var saved = gm.GetSaveData();
            gm.LoadSaveData(saved);
            deck = gm.EnterDeck(room);
            Check(deck.Slots.All(c => c.Kind == CardKind.Zombie), "persistent hand");
            gm.RefreshDeck(room, 0);
            gm.RefreshDeck(room, 1);
            for (int i = 0; i < 2; i++)
            {
                deck.Deal(0, room.ExploreNum, new(), false, false, true, 0);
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
            var bossAppear = scene.GetNode<AudioStreamPlayer>("BossAppearSound");
            var zombieAppear = scene.GetNode<AudioStreamPlayer>("ZombieAppearSound");
            Check(bossAppear.Playing && !zombieAppear.Playing, "boss has a separate roar");
            bossAppear.Stop();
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
            var wandering = new RoomDeck();
            wandering.Deal(0, 3, new(), false, false, false, 80, wandering: true);
            Check(wandering.Slots[0] == new RoomAction(CardKind.WanderingZombie, 2) &&
                !wandering.Blocked && wandering.Noise(new(CardKind.Quick)) == 1, "neutral wandering card");
            Check(!wandering.AdvanceWandering() && wandering.Slots[0].Id == 1, "first wandering turn");
            var savedCountdown = System.Text.Json.JsonSerializer.Serialize(wandering);
            wandering = System.Text.Json.JsonSerializer.Deserialize<RoomDeck>(savedCountdown);
            Check(wandering.Slots[0].Id == 1 && wandering.AdvanceWandering(), "wandering countdown persists and expires");
            wandering.Deal(1, 2, new(), false, false, false, 80, wandering: true, expirationRoll: 0);
            Check(wandering.Slots.All(card => card.Search), "expired wanderer becomes an ordinary draw");
            wandering.Deal(0, 3, new(), false, false, false, 80, wandering: true);
            wandering.Deal(-1, 3, new(){5}, false, false, false, 80);
            Check(wandering.Slots[0].Wandering && wandering.Slots[1].Kind == CardKind.Quest,
                "mandatory card replaces search before wanderer");
            wandering.Deal(-1, 3, new(){5}, false, true, false, 80);
            Check(wandering.Slots[0].Kind == CardKind.Zombie && wandering.Slots[1].Kind == CardKind.Quest,
                "mandatory card replaces wanderer before queueing");
            void CheckAppearance(string node)
            {
                scene.RefreshAll();
                var sound = scene.GetNode<AudioStreamPlayer>(node);
                Check(sound.Playing && sound.Bus == "Effects", node + " plays on reveal");
                sound.Stop();
                scene.RefreshAll();
                Check(!sound.Playing, node + " does not replay on refresh");
            }
            deck.Deal(1, 3, new(), false, false, false, 80, safeHouse: true);
            CheckAppearance("SafeHouseAppearSound");
            deck.Deal(1, 3, new(){5001}, false, false, false, 80);
            CheckAppearance("QuestAppearSound");
            deck.Deal(1, 3, new(), false, false, false, 80, wandering: true);
            CheckAppearance("ZombieAppearSound");
            deck.Deal(1, 0, new(), false, false, true, 80);
            scene.RefreshAll();
            var bagAppear = scene.GetNode<AudioStreamPlayer>("BagAppearSound");
            Check(bagAppear.Playing && bagAppear.Stream.ResourcePath.EndsWith("/bag_appear.mp3"),
                "new bag plays appearance audio");
            bagAppear.Stop();
            scene.RefreshAll();
            Check(!bagAppear.Playing, "refresh does not replay held bag");
            int before = gm.GetBagItemCount(8);
            scene.carefulBtn.action.EmitSignal(Button.SignalName.Pressed);
            Check(gm.GetBagItemCount(8) == before + 1 && deck.Empty, "bag pickup after last attempt");
            gm.SetRoomExploreNum(1, 3);
            gm.exploreNoise = 9.5f;
            deck.Misses = 2;
            Engine.TimeScale = 5;
            var stage = scene.GetNode<Control>("Stage");
            async System.Threading.Tasks.Task WaitForCardInput()
            {
                for (int i = 0; i < 150 && stage.MouseBehaviorRecursive == Control.MouseBehaviorRecursiveEnum.Disabled; i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            await WaitForCardInput();
            deck.Slots[0] = new(CardKind.WanderingZombie, 2);
            deck.Slots[1] = new(CardKind.Quick);
            scene.RefreshAll();
            int stamina = PlayerManager.Instance.ExploreStamina;
            scene.carefulBtn.action.EmitSignal(Button.SignalName.Pressed);
            var quickSound = scene.GetNode<AudioStreamPlayer>("SearchPlayback/QuickSound");
            var carefulSound = scene.GetNode<AudioStreamPlayer>("SearchPlayback/CarefulSound");
            for (int i = 0; i < 150 && !quickSound.Playing; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(quickSound.Playing && !carefulSound.Playing, "quick search sound follows card kind");
            Check(!zombieAppear.Playing, "zombie sound waits for card reveal");
            Check(gm.exploreNoise == 0.5f && gm.GetRoomExploreNum(1,8) == 2 &&
                PlayerManager.Instance.ExploreStamina == stamina-1 &&
                deck.Slots[1].Kind == CardKind.Zombie && deck.Slots[0].Id == 1,
                "quick search advances wandering countdown without adding noise");
            await ToSignal(GetTree().CreateTimer(4), SceneTreeTimer.SignalName.Timeout);
            Check(!ui.GetChildren().OfType<ExploreChooseUI>().Any(), "quick search skips event window");
            var warning = scene.GetNode<NoiseSpawnWarning>("NoiseSpawnWarning");
            Check(!zombieAppear.Playing, "no roar before noise warning is dismissed");
            warning._Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
            await ToSignal(GetTree().CreateTimer(0.25, ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);
            Check(zombieAppear.Playing && zombieAppear.Stream.ResourcePath.EndsWith("/explore_zombie_appear.mp3"),
                "new zombie plays appearance audio after search");
            zombieAppear.Stop();
            await WaitForCardInput();
            scene.RefreshAll();
            Check(!zombieAppear.Playing, "refresh does not replay held zombie");
            deck.Slots[0] = new(CardKind.Careful);
            scene.RefreshAll();
            scene.quickBtn.action.EmitSignal(Button.SignalName.Pressed);
            for (int i = 0; i < 150 && !carefulSound.Playing; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(carefulSound.Playing && !quickSound.Playing, "careful search sound follows card kind");
            Check(gm.exploreNoise == 3.5f && PlayerManager.Instance.ExploreStamina == stamina-3,
                "careful search with zombie");
            await ToSignal(GetTree().CreateTimer(4), SceneTreeTimer.SignalName.Timeout);
            var choices = ui.GetChildren().OfType<ExploreChooseUI>().Single();
            Check(choices.strategy == scene, "careful event pool opened");
            ui.DeleteUI(choices);
            scene.ReturnFromSearch();
            scene.Defeat();
            await ToSignal(GetTree().CreateTimer(5), SceneTreeTimer.SignalName.Timeout);
            var roomChoose = ui.GetChildren().OfType<RoomChooseUI>().Single();
            Check(deck.Blocked, "test defeat returns to room selection");
            var (transition, _, _) = ExploreTransition.Create(roomChoose, "TestEntry", "");
            var footsteps = transition.GetNode<AudioStreamPlayer>("Footsteps");
            Check(footsteps.Playing && footsteps.Stream.ResourcePath == "res://Assets/sound/explore_room_footsteps.wav",
                "room transition uses new footsteps");
            footsteps.Stop();
            transition.QueueFree();
            Engine.TimeScale = 1;
            var encounterSource = new Control();
            encounterSource.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            ui.AddChild(encounterSource);
            Check(ui.OpenBattleFromPool(1001, encounterSource, null, () => { }),
                "exploration encounter accepted");
            Check(encounterSource.IsVisibleInTree() &&
                encounterSource.GetNodeOrNull<ExploreEncounterWarning>("ExploreEncounterWarning") != null &&
                !ui.GetChildren().OfType<BattleScreen>().Any(), "warning appears before battle");
            Check(!ui.OpenBattleFromPool(1001, encounterSource, null, () => { }),
                "warning blocks duplicate battles");
            await ToSignal(GetTree().CreateTimer(1.8), SceneTreeTimer.SignalName.Timeout);
            Check(!encounterSource.Visible && ui.GetChildren().OfType<BattleScreen>().Count() == 1,
                "warning hands off to a single battle");
            foreach (var audio in ui.FindChildren("*", "AudioStreamPlayer", true, false).OfType<AudioStreamPlayer>())
                audio.Stop();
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
