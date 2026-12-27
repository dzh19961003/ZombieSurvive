using Godot;
using MyProject;
using System;
using System.Linq;
using System.Threading.Tasks;

// Headless integration checks. Only the in-memory configuration and save dictionary are used.
public partial class RoomDeckChecks : Node
{
    private static void Check(bool result, string name)
    {
        if (!result) throw new InvalidOperationException(name);
        GD.Print("PASS ", name);
    }

    private void CheckEncounterArt(ConfigManager config)
    {
        var scene = GD.Load<PackedScene>(ExploreEncounterWarning.ScenePath);
        foreach (var enemy in config.enemyList)
        {
            var warning = scene.Instantiate<ExploreEncounterWarning>();
            AddChild(warning);
            warning.Play(enemy, null, () => { });
            string image = $"res://Assets/Images/UI/Battle/{enemy.Image}";
            string expected = ResourceLoader.Exists(image + "_attack.png") ? image + "_attack.png" :
                ResourceLoader.Exists(image + ".png") ? image + ".png" :
                "res://Assets/Images/UI/Battle/battle_main_zombie_placeholder.png";
            var skulls = warning.GetNode<HBoxContainer>("Info/Skulls");
            Check(warning.GetNode<TextureRect>("Portrait").Texture.ResourcePath == expected &&
                warning.GetNode<Label>("Info/EnemyName").Text == enemy.Des &&
                skulls.GetChildCount() == Math.Clamp(enemy.Level, 0, 5) &&
                skulls.GetChildren().Cast<TextureRect>().All(icon =>
                    icon.Texture.ResourcePath.EndsWith("/battle_main_danger.tres")), $"encounter enemy {enemy.ID}");
            warning.Free();
        }
    }

    private static void CheckCarefulHistory(GameManager gm, ConfigManager config)
    {
        var hall = config.roomDic[1];
        var coffee = config.roomDic[2];
        var legacy = gm.GetSaveData();
        legacy.Remove("seenCarefulThemes");
        int Draw(Room room) => Consts.CarefulThemeId(gm.DrawCarefulEvent(room));
        string History() => gm.GetSaveData()["seenCarefulThemes"].AsString();

        var first = Enumerable.Range(0, 6).Select(_ => Draw(hall)).ToArray();
        var other = Enumerable.Range(0, 9).Select(_ => Draw(coffee)).ToArray();
        var saved = Json.Stringify(gm.GetSaveData());
        var before = History();
        gm.Rolls.CanSearchCarefully(hall);
        gm.Rolls.QuickLoot(hall, 1);
        Check(gm.DrawCarefulEvent(new Room { ID = -1 }) == 0 && History() == before,
            "preflight, quick search and empty pools leave careful history untouched");
        Draw(hall);
        gm.LoadSaveData(Json.ParseString(saved).AsGodotDictionary());
        gm.RestoreToMorning();
        Check(first.Concat(Enumerable.Range(0, 4).Select(_ => Draw(hall))).Distinct().Count() == 10,
            "save and morning restore preserve the partial cycle");
        Check(Enumerable.Range(0, 10).Select(_ => Draw(hall)).Distinct().Count() == 10 &&
            other.Append(Draw(coffee)).Distinct().Count() == 10, "only the exhausted room starts a new cycle");

        gm.LoadSaveData(legacy);
        Check(History() == "{}", "legacy save starts without seen themes");
        foreach (int id in new[] { 1, 2, 3, 4 })
        {
            var room = config.roomDic[id];
            var heads = room.EventPool2.SelectMany(pool => config.eventPoolDic[pool].Event.Split(','))
                .Select(int.Parse).ToHashSet();
            var expected = heads.Select(Consts.CarefulThemeId).ToHashSet();
            var draws = Enumerable.Range(0, 10).Select(_ => gm.DrawCarefulEvent(room)).ToArray();
            Check(expected.Count == 10 && draws.All(heads.Contains) &&
                expected.SetEquals(draws.Select(Consts.CarefulThemeId)), $"room {id} draws each theme once");
        }
        gm.NewGameStart();
        Check(History() == "{}", "new game clears every room's careful history");
    }

    public override async void _Ready()
    {
        try
        {
            var config = new ConfigManager();
            AddChild(config);
            CheckEncounterArt(config);
            AddChild(new PlayerManager());
            var gm = new GameManager();
            AddChild(gm);
            CheckCarefulHistory(gm, config);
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
            Check(gm.GetRoomProgress(room) == 0, "fresh room starts at zero progress");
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
            gm.AdvanceRoomProgress(room);
            gm.RefreshDeck(room, 1, true, true);
            Check(deck.Slots[1].Kind == CardKind.Elite && deck.All.Count(c => c.Enemy) == 1 &&
                  !gm.IsRoomExplored(room), "elite overrides noise and blocks completion");
            var scene = GD.Load<PackedScene>("res://UI/Explore/ExploreStrategyUI.tscn").Instantiate<ExploreStrategyUI>();
            ui.AddChild(scene);
            var stage = scene.GetNode<Control>("Stage");
            async Task WaitUntil(Func<bool> ready, string action)
            {
                ulong deadline = Godot.Time.GetTicksMsec() + 6000;
                while (!ready())
                {
                    if (Godot.Time.GetTicksMsec() > deadline) throw new TimeoutException(action);
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }
            Task WaitForCardInput() => WaitUntil(() =>
                stage.MouseBehaviorRecursive != Control.MouseBehaviorRecursiveEnum.Disabled, "card input");
            // RoomChooseUI normally triggers the reveal after entering a room.
            scene.RevealCards();
            var bossAppear = scene.GetNode<AudioStreamPlayer>("BossAppearSound");
            var zombieAppear = scene.GetNode<AudioStreamPlayer>("ZombieAppearSound");
            await WaitUntil(() => bossAppear.Playing, "boss reveal");
            Check(bossAppear.Playing && !zombieAppear.Playing, "boss has a separate roar");
            bossAppear.Stop();
            await WaitForCardInput();
            var metrics = scene.roomHeader.GetNode<Control>("StageCard/Metrics");
            var noiseCard = metrics.GetNode<Panel>("NoiseCard");
            var warningArt = noiseCard.GetNode<ColorRect>("Warning");
            var warningFx = (ShaderMaterial)warningArt.Material;
            var hit = metrics.GetNode<Button>("NoiseHit");
            var tip = metrics.GetNode<Panel>("NoiseTip");
            scene.roomHeader.SetNoise(6);
            Check(!warningArt.Visible && hit.Size == noiseCard.Size, "noise control covers normal card");
            scene.roomHeader.SetNoise(8);
            Check(warningArt.Visible && !noiseCard.GetNode<Panel>("Track").Visible &&
                Mathf.IsEqualApprox(warningFx.GetShaderParameter("fill_ratio").AsSingle(), 0.8f) &&
                warningFx.GetShaderParameter("sprite").As<Texture2D>().ResourcePath.EndsWith("/Cards/zombie.png"),
                "danger uses card zombie and actual noise ratio");
            await WaitUntil(() => noiseCard.Scale.X > 1.004f, "noise heartbeat");
            scene.roomHeader.SetNoise(9);
            hit.EmitSignal(Button.SignalName.Pressed);
            Check(tip.Visible && tip.GetNode<Label>("Text").Text == "噪音满后会引来丧尸" &&
                tip.GetGlobalRect().End.Y < hit.GlobalPosition.Y, "noise tip above meter");
            hit.EmitSignal(Button.SignalName.Pressed);
            Check(!tip.Visible, "second tap dismisses noise tip");
            scene.roomHeader.SetNoise(2);
            Check(!warningArt.Visible && noiseCard.Scale == Vector2.One && noiseCard.GetNode<Panel>("Track").Visible,
                "noise reset restores normal card");
            hit.EmitSignal(Button.SignalName.Pressed);
            await WaitUntil(() => !tip.Visible, "noise tip timeout");
            scene.roomHeader.SetNoise(gm.exploreNoise);
            Check(scene.quickBtn.action.Disabled && !scene.carefulBtn.action.Disabled, "last battle playable");
            scene.leaveBtn.EmitSignal(Button.SignalName.Pressed);
            Check(!ui.GetChildren().OfType<RoomChooseUI>().Any(), "blocked retreat");
            deck.EliteDefeated = true;
            gm.RefreshDeck(room, 1);
            scene.RefreshAll();
            scene.RevealCards();
            await WaitForCardInput();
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
            async Task CheckAppearance(string node)
            {
                scene.RefreshAll();
                scene.RevealCards();
                var sound = scene.GetNode<AudioStreamPlayer>(node);
                await WaitUntil(() => sound.Playing, node);
                Check(sound.Playing && sound.Bus == "Effects", node + " plays on reveal");
                sound.Stop();
                scene.RefreshAll();
                Check(!sound.Playing, node + " does not replay on refresh");
                await WaitForCardInput();
            }
            deck.Deal(1, 3, new(), false, false, false, 80, safeHouse: true);
            await CheckAppearance("SafeHouseAppearSound");
            deck.Deal(1, 3, new(){5001}, false, false, false, 80);
            await CheckAppearance("QuestAppearSound");
            deck.Deal(1, 3, new(), false, false, false, 80, wandering: true);
            await CheckAppearance("ZombieAppearSound");
            deck.Deal(1, 0, new(), false, false, true, 80);
            scene.RefreshAll();
            scene.RevealCards();
            var bagAppear = scene.GetNode<AudioStreamPlayer>("BagAppearSound");
            await WaitUntil(() => bagAppear.Playing, "bag reveal");
            Check(bagAppear.Playing && bagAppear.Stream.ResourcePath.EndsWith("/bag_appear.mp3"),
                "new bag plays appearance audio");
            bagAppear.Stop();
            scene.RefreshAll();
            Check(!bagAppear.Playing, "refresh does not replay held bag");
            await WaitForCardInput();
            // Do not block the search flow on a first-pickup confirmation in this test.
            foreach (int itemId in config.itemDic.Keys) gm.RecordPickup(itemId);
            int before = gm.GetBagItemCount(8);
            scene.carefulBtn.action.EmitSignal(Button.SignalName.Pressed);
            Check(gm.GetBagItemCount(8) == before + 1 && deck.Empty, "bag pickup after last attempt");
            gm.SetRoomExploreNum(1, 3);
            gm.exploreNoise = 9.5f;
            deck.Misses = 2;
            Engine.TimeScale = 5;
            await WaitForCardInput();
            deck.Slots[0] = new(CardKind.WanderingZombie, 2);
            deck.Slots[1] = new(CardKind.Quick);
            scene.RefreshAll();
            int stamina = PlayerManager.Instance.ExploreStamina;
            scene.carefulBtn.action.EmitSignal(Button.SignalName.Pressed);
            var quickSound = scene.GetNode<AudioStreamPlayer>("SearchPlayback/QuickSound");
            var carefulSound = scene.GetNode<AudioStreamPlayer>("SearchPlayback/CarefulSound");
            await WaitUntil(() => quickSound.Playing, "quick search");
            Check(quickSound.Playing && !carefulSound.Playing, "quick search sound follows card kind");
            Check(!zombieAppear.Playing, "zombie sound waits for card reveal");
            Check(gm.exploreNoise == 0.5f && gm.GetRoomExploreNum(1,8) == 2 &&
                PlayerManager.Instance.ExploreStamina == stamina-1 &&
                deck.Slots[1].Kind == CardKind.Zombie && deck.Slots[0].Id == 1,
                "quick search advances wandering countdown without adding noise");
            await WaitUntil(() => scene.GetNodeOrNull<NoiseSpawnWarning>("NoiseSpawnWarning") != null, "noise warning");
            Check(!ui.GetChildren().OfType<ExploreChooseUI>().Any(), "quick search skips event window");
            Check(gm.GetSaveData()["seenCarefulThemes"].AsString() == "{}", "quick card does not record an event");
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
            await WaitUntil(() => carefulSound.Playing, "careful search");
            Check(carefulSound.Playing && !quickSound.Playing, "careful search sound follows card kind");
            Check(gm.exploreNoise == 3.5f && PlayerManager.Instance.ExploreStamina == stamina-3,
                "careful search with zombie");
            await WaitUntil(() => ui.GetChildren().OfType<ExploreChooseUI>().Any(), "careful event");
            var choices = ui.GetChildren().OfType<ExploreChooseUI>().Single();
            Check(choices.strategy == scene, "careful event pool opened");
            var themes = Json.ParseString(gm.GetSaveData()["seenCarefulThemes"].AsString()).AsGodotDictionary();
            Check(themes["1"].AsGodotArray().Single().AsInt32() == Consts.CarefulThemeId(gm.currentEventID),
                "careful card records exactly the opened theme");

            var log = choices.roomHeader.EventScroll.GetNode<VBoxContainer>("EventHistory");
            var amounts = log.GetChild(0).FindChildren("*", "Control", true, false).OfType<ItemPickupCard>()
                .Select(card => card.GetNode<Label>("Amount").Text).ToArray();
            Check(amounts.Contains("−2") && amounts.Contains("+3"), "entry records actual stamina and noise");
            Check(!choices.optionBox.Visible && gm.GetRoomProgress(room) == 6, "costs precede text and completion");
            scene.AddCarefulNoise(7);
            scene.CompleteCarefulSearch();
            scene.CompleteCarefulSearch();
            Check(deck.All.Count(c => c.Kind == CardKind.Zombie) == 2, "noise encounter survives careful card replacement");
            Check(gm.GetRoomProgress(room) == 7, "careful chain advances exactly once");
            ui.DeleteUI(choices);

            var chain = (ExploreChooseUI)ui.CreateUI("res://UI/Explore/ExploreChooseUI.tscn");
            var glasses = config.exploreEventDic[6500];
            var originalDescription = glasses.Des;
            glasses.Des = "你往前走了几步，桌椅的影子落在脚边。" + originalDescription;
            chain.Init(scene, 6500);
            var writing = chain.GetNode<AudioStreamPlayer>("WritingSound");
            Check(writing.Playing && writing.Bus == "Effects" && writing.Stream.ResourcePath.EndsWith("diary_pencil.wav"),
                "event starts pencil audio");

            var history = chain.roomHeader.EventScroll.GetNode<VBoxContainer>("EventHistory");
            var panel = chain.roomHeader.EventScroll.GetParent<Control>();
            Check(!chain.optionBox.Visible && panel.Size.Y == 986, "fixed event history while typing");
            var prompt = chain.GetNode<Button>("Stage/Advance");
            var auto = chain.GetNode<Button>("Stage/AutoAdvance");
            await WaitUntil(() => prompt.Visible, "manual paragraph waiting");
            Check(!writing.Playing && history.GetChild(0).GetChild<Label>(0).GetLineCount() >= 2,
                "wrapped text finishes the entire paragraph before silencing audio");
            var paper = panel.GetNode<TextureRect>("Journal");
            Check(paper.Texture.GetSize() == new Vector2(980, 980) && paper.Texture.GetSize() == paper.Size,
                "square journal uses native texture size");
            await ToSignal(GetTree().CreateTimer(0.6, ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);
            Check(prompt.Visible && !auto.ButtonPressed && !chain.optionBox.Visible &&
                history.GetChild(0).GetChild<Label>(0).Text == config.exploreEventDic[6500].Des.Split('\n')[0],
                "manual mode waits on first paragraph");
            prompt.EmitSignal(Button.SignalName.Pressed);
            Check(writing.Playing, "pencil resumes on next paragraph");
            await WaitUntil(() => chain.optionBox.Visible, "glasses case");
            Check(!writing.Playing, "pencil stops before choices");
            Check(history.GetChild(0).GetChild<Label>(0).Text == config.exploreEventDic[6500].Des, "all lines retained");
            glasses.Des = originalDescription;
            Check(!prompt.Visible && panel.Size.Y == 986 && chain.optionBox.Position.Y == 1562, "options keep panel fixed");
            void Choose(int index) => chain.optionBox.GetChild(index).GetNode<Button>("Button")
                .EmitSignal(Button.SignalName.Pressed);
            Choose(0);
            await WaitUntil(() => prompt.Visible, "second event waiting");
            ulong started = Godot.Time.GetTicksMsec();
            auto.ButtonPressed = true;
            await WaitUntil(() => !prompt.Visible, "auto step");
            Check(Godot.Time.GetTicksMsec() - started >= 460, "auto mode waits half a second");
            await WaitUntil(() => chain.optionBox.GetChildCount() == 2, "glasses branches");
            Check(history.GetChildCount() == 2 && history.GetChild(0).GetChild<Label>(1).Text.Contains("打开眼镜盒"),
                "choice appended before next description");
            Choose(1);
            await WaitUntil(() => chain.optionBox.Visible, "repair kit");
            Check(history.GetChildCount() == 3 && history.GetChild(2).GetChildCount() == 2 &&
                history.GetChild(2).GetChild(1).GetChild(0) is ItemPickupCard, "item-only event has no empty status row");
            ui.DeleteUI(chain);

            var result = (ExploreChooseUI)ui.CreateUI("res://UI/Explore/ExploreChooseUI.tscn");
            var costs = new EventRewards();
            costs.AddStatus(ExplorationNoticeKind.Noise, 2);
            costs.AddStatus(ExplorationNoticeKind.ExploreStamina, -2);
            costs.AddStatus(ExplorationNoticeKind.Health, -1);
            costs.AddStatus(ExplorationNoticeKind.Armor, -1);
            result.Init(scene, 6315, costs);
            await WaitUntil(() => result.optionBox.Visible, "combined event rewards");
            var resultLog = result.roomHeader.EventScroll.GetNode("EventHistory");
            var entry = resultLog.GetChild(1);
            Check(entry.GetChildCount() == 3 && entry.GetChild(1).GetChildCount() == 2,
                "paper bag shows both items above effects");
            var horizontal = resultLog.GetChild<ScrollContainer>(0);
            Check(entry.GetChild(1).GetChild<Control>(0).Size.X == 244, "journal uses compact ink stamps");
            void Tap(Control target, float drag = 0)
            {
                var pos = target.GetGlobalTransformWithCanvas() * (target.Size / 2);
                var viewport = target.GetViewport();
                viewport.PushInput(new InputEventMouseButton { Position = pos, ButtonIndex = MouseButton.Left,
                    Pressed = true, ButtonMask = MouseButtonMask.Left }, true);
                if (drag != 0)
                {
                    var delta = new Vector2(drag, 0);
                    pos += delta;
                    viewport.PushInput(new InputEventMouseMotion { Position = pos, Relative = delta,
                        ButtonMask = MouseButtonMask.Left }, true);
                }
                viewport.PushInput(new InputEventMouseButton { Position = pos, ButtonIndex = MouseButton.Left }, true);
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var stamp = entry.GetChild(1).GetChild<Control>(0);
            var details = result.GetNode<WarehouseDetails>("WarehouseDetails");
            Tap(stamp, 40);
            Check(!details.Visible, "dragging a journal item skips preview");
            Tap(stamp);
            Check(details.Visible && details.GetNode<Label>("%ItemName").Text == stamp.GetNode<Label>("ItemName").Text,
                "journal item opens matching warehouse details");
            var action = details.GetNode<Button>("%ItemAction");
            Check(action.Visible && action.Disabled, "journal action visible but disabled");
            action.EmitSignal(Button.SignalName.Pressed);
            Check(details.Visible, "journal ignores forced action");
            details.GetNode<Button>("%Close").EmitSignal(Button.SignalName.Pressed);
            Check(!details.Visible && result.optionBox.Visible, "closing details preserves choices");
            await WaitUntil(() => horizontal.GetHScrollBar().MaxValue > horizontal.Size.X, "horizontal rewards");
            horizontal.ScrollHorizontal = 240;
            Check(horizontal.ScrollHorizontal > 0 && horizontal.GetChild(0).GetChildCount() == 4,
                "four entry effects scroll independently of rewards");
            ui.DeleteUI(result);
            scene.ReturnFromSearch();
            scene.Defeat();
            await ToSignal(GetTree().CreateTimer(5), SceneTreeTimer.SignalName.Timeout);
            var roomChoose = ui.GetChildren().OfType<RoomChooseUI>().Single();
            Check(deck.Blocked, "test defeat returns to room selection");
            await WaitUntil(() => !roomChoose.HasNode("RoomExitTransition"), "room selection ready for input");
            var supplies = roomChoose.roomRow.GetChild(0).GetNode<HBoxContainer>("Content/SupplyRow");
            var supplyTip = roomChoose.GetNode<Label>("Stage/SupplyTip");
            foreach (TextureButton icon in supplies.GetChildren())
            {
                Tap(icon);
                var index = (int)((AtlasTexture)icon.TextureNormal).Region.Position.X / 54;
                Check(supplyTip.Visible && supplyTip.Text == new[] { "药品", "食物", "装备", "材料" }[index],
                    "room supply tip matches " + index);
            }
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
