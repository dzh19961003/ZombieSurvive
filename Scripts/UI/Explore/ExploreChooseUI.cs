using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class ExploreChooseUI : Control
{
    [Export] public ExploreRoomHeader roomHeader;
    [Export] public VBoxContainer optionBox;
    [Export] public ExploreBackdrop bgImage;
    [Export] private PackedScene cardScene;

    private const string OptionPath = "res://UI/Explore/eventOptionBar.tscn";
    private const string StrategyPath = "res://UI/Explore/ExploreStrategyUI.tscn";

    // 事件结束后回到下面那层探索策略界面，直接刷新它，不重新创建
    public ExploreStrategyUI strategy;

    private Room currentRoom;
    private ExploreEvent currentEvent;
    private WarehouseDetails itemDetails;
    private int subTaskId;
    private ExploreRolls Rolls => GameManager.Instance.Rolls;

    public override void _Ready()
    {
        itemDetails = GetNode<WarehouseDetails>("WarehouseDetails");
        CreateHistory();
        SetupReading();
        // F6 单跑这个场景时单例都不存在，用假数据把界面画出来
        if (GameManager.Instance == null || PlayerManager.Instance == null || ConfigManager.Instance == null)
        {
            ShowPreview();
            return;
        }
        GameManager.Instance.BagItemsChanged += RefreshVisibleOptions;
    }

    public override void _ExitTree()
    {
        writingSound?.Stop();
        if (GodotObject.IsInstanceValid(GameManager.Instance))
            GameManager.Instance.BagItemsChanged -= RefreshVisibleOptions;
    }

    // 只有仔细搜索和支线打开事件界面。
    internal void Init(ExploreStrategyUI owner, int forcedSubTask, EventRewards costs = null)
    {
        strategy = owner;
        automatic.ButtonPressed = owner?.AutoAdvance == true;
        searchCosts = costs;
        RefreshAll();

        int eventID = forcedSubTask != 0 ? forcedSubTask : GameManager.Instance.DrawCarefulEvent(currentRoom);
        if (eventID == 0)
        {
            GD.PrintErr("[ExploreChooseUI] 事件池为空，本次不出事件");
            BackToStrategy();
            return;
        }
        subTaskId = forcedSubTask;
        EnterEvent(eventID);
    }

    #region 界面刷新
    public void RefreshAll()
    {
        var gm = GameManager.Instance;
        Building building = ConfigManager.Instance.buildingDic[gm.currentBuildingID];
        currentRoom = ConfigManager.Instance.roomDic[gm.roomID];
        roomHeader.SetLocation(building.Name, currentRoom.Name, currentRoom.RoomLayer);
        RefreshNumbers();
        RefreshRoomProgress();
        roomHeader.SetNoise(gm.exploreNoise);
        bgImage.ShowRoom(currentRoom.Image);
    }

    public void RefreshNumbers()
    {
        roomHeader.RefreshStats();
    }

    private void RefreshRoomProgress()
    {
        roomHeader.SetProgress(GameManager.Instance.GetRoomProgress(currentRoom), currentRoom.ExploreNum);
    }
    #endregion

    private VBoxContainer history;
    private VBoxContainer entry;
    private EventRewards searchCosts;

    private void CreateHistory()
    {
        var scroll = roomHeader.EventScroll;
        var panel = scroll.GetParent<Control>();
        panel.SelfModulate = Colors.Transparent;
        panel.GetNode<Control>("Accent").Hide();
        var paper = GetNode<TextureRect>("Stage/Journal");
        paper.Reparent(panel, false);
        panel.MoveChild(paper, 0);
        paper.Position = new Vector2(0, 3);
        scroll.OffsetLeft = 96;
        scroll.OffsetRight = -62;
        var thumb = new StyleBoxFlat { BgColor = new Color("#956535b0") };
        thumb.SetCornerRadiusAll(3);
        thumb.ContentMarginLeft = thumb.ContentMarginRight = 3;
        thumb.ContentMarginTop = thumb.ContentMarginBottom = 12;
        var scrollbar = scroll.GetVScrollBar();
        foreach (var key in new[] { "grabber", "grabber_highlight", "grabber_pressed" })
            scrollbar.AddThemeStyleboxOverride(key, thumb);
        scrollbar.AddThemeStyleboxOverride("scroll", new StyleBoxEmpty());
        // 纸张保持静止，横线随正文移动，物品和属性行也保留中线。
        paper.Draw += () =>
        {
            for (int y = 33 - scroll.ScrollVertical % 46; y <= 861; y += 46)
                if (y >= 33) paper.DrawRect(new Rect2(94, y, 808, 2), new Color("#875b3c42"));
        };
        scrollbar.ValueChanged += _ => paper.QueueRedraw();
        roomHeader.EventText.Hide();
        history = new VBoxContainer { Name = "EventHistory", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        history.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(history);
        // 内容增长时跟随最新一行，手动回看不改变范围。
        scrollbar.Changed += () => scroll.ScrollVertical = (int)scrollbar.MaxValue;
        scroll.GuiInput += input => DragHistory(input, null);
    }

    private void DragHistory(InputEvent input, ScrollContainer row)
    {
        if (input is not InputEventMouseMotion move || !move.ButtonMask.HasFlag(MouseButtonMask.Left)
            || DisplayServer.IsTouchscreenAvailable()) return;
        if (row != null && Mathf.Abs(move.Relative.X) > Mathf.Abs(move.Relative.Y))
            row.ScrollHorizontal -= Mathf.RoundToInt(move.Relative.X);
        else
            roomHeader.EventScroll.ScrollVertical -= Mathf.RoundToInt(move.Relative.Y);
    }

    private Label AppendText(string text, bool choice = false)
    {
        if (!choice)
        {
            if (IsInstanceValid(entry) && entry.GetParent() == history && entry.GetChild(-1) is Label)
            {
                var divider = new Control { CustomMinimumSize = new Vector2(0, 32), MouseFilter = MouseFilterEnum.Ignore };
                divider.Draw += () =>
                {
                    var mid = divider.Size.X / 2;
                    var ink = new Color("#9e785980");
                    divider.DrawRect(new Rect2(mid - 56, 15, 42, 2), ink);
                    divider.DrawRect(new Rect2(mid + 14, 15, 42, 2), ink);
                    divider.DrawColoredPolygon(new Vector2[] { new(mid, 10), new(mid + 6, 16),
                        new(mid, 22), new(mid - 6, 16) }, new Color("#976b4c"));
                };
                entry.AddChild(divider);
            }
            entry = new VBoxContainer();
            entry.AddThemeConstantOverride("separation", 14);
            history.AddChild(entry);
        }
        var label = (Label)roomHeader.EventText.Duplicate();
        label.AddThemeConstantOverride("line_spacing", 14);
        label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        label.Text = choice ? ">  " + text : text;
        label.AddThemeColorOverride("font_color", new Color(choice ? "#a44212" : "#402d20"));
        label.Show();
        entry.AddChild(label);
        return label;
    }

    private HBoxContainer AddCardRow(VBoxContainer parent, int count, bool first = false)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 78) };
        row.AddThemeConstantOverride("separation", 36);
        Control container = row;
        if (count > 3)
        {
            var scroll = new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever,
                VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
                CustomMinimumSize = new Vector2(0, 78)
            };
            container = scroll;
            scroll.AddChild(row);
            scroll.GuiInput += input => DragHistory(input, scroll);
        }
        parent.AddChild(container);
        if (first) parent.MoveChild(container, 1);
        return row;
    }

    private ItemPickupCard AddCard(HBoxContainer row)
    {
        var card = cardScene.Instantiate<ItemPickupCard>();
        row.AddChild(card);
        return card;
    }

    private void BindItemPreview(ItemPickupCard card, int id)
    {
        Vector2? start = null;
        card.MouseFilter = MouseFilterEnum.Pass;
        card.MouseDefaultCursorShape = CursorShape.PointingHand;
        card.GuiInput += input =>
        {
            // 拖动交给外层滚动区，只有轻点物品才拦截翻页。
            if (input is InputEventMouseMotion move && start.HasValue &&
                start.Value.DistanceTo(move.GlobalPosition) >= 12) start = null;
            if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click) return;
            if (click.Pressed)
            {
                start = click.GlobalPosition;
                return;
            }
            bool tap = start.HasValue && start.Value.DistanceTo(click.GlobalPosition) < 12;
            start = null;
            pressPosition = null;
            if (tap && itemDetails.OpenPreview(id)) writingSound.Stop();
        };
    }

    private void AppendRewards(EventRewards rewards, OverflowSuppliesUI overflow = null)
    {
        var parent = entry;
        var config = ConfigManager.Instance;
        var items = config?.itemDic ?? MyProject.Tools.JsonLoader.LoadToDic<MyProject.Item>("item");
        var effects = config?.effectTypeDic ?? MyProject.Tools.JsonLoader.LoadToDic<EffectType>("effect_type");
        void AddItems()
        {
            if (rewards.Items.Count == 0) return;
            var row = AddCardRow(parent, rewards.Items.Count, first: true);
            foreach (var (id, amount) in rewards.Items)
            {
                var card = AddCard(row);
                card.SetItem(items[id], amount);
                if (config != null && GameManager.Instance != null && PlayerManager.Instance != null)
                    BindItemPreview(card, id);
            }
        }

        if (overflow == null) AddItems();
        else
        {
            overflow.Rewards = rewards;
            rewards.RefreshItems = () =>
            {
                if (IsInstanceValid(parent) && parent.IsInsideTree()) AddItems();
            };
        }

        AppendChanges(parent, rewards, effects);
    }

    private void AppendChanges(VBoxContainer parent, EventRewards rewards, IReadOnlyDictionary<int, EffectType> effects)
    {
        HBoxContainer statuses = null;
        // 搜索先扣体力，但展示顺序固定为噪音、获得的属性、探索体力。
        foreach (var (id, amount) in rewards.Changes.OrderBy(pair => pair.Key switch
        {
            Consts.ExplorationNoiseEffectId => 0,
            10016 => 2,
            _ => 1
        }))
        {
            if (id != Consts.ExplorationNoiseEffectId && !effects.ContainsKey(id)) continue;
            statuses ??= AddCardRow(parent, rewards.Changes.Count);
            if (id == Consts.ExplorationNoiseEffectId)
                AddCard(statuses).SetStatus(ExplorationNoticeKind.Noise, amount);
            else
                AddCard(statuses).SetEffect(effects[id].Type, UIManager.GetEffectIcon(id, effects), amount);
        }
    }

    private void SetOptionsVisible(bool visible)
    {
        optionBox.Visible = visible;
        if (!visible) ClearChildren(optionBox);
    }

    private Button advance;
    private Button automatic;
    private Label printing;
    private AudioStreamPlayer writingSound;
    private readonly Queue<string> pendingParagraphs = new();
    private const float CharactersPerSecond = 36f;
    private int paragraphStart;
    private double elapsed;
    private bool waiting;
    private Vector2? pressPosition;

    private void SetupReading()
    {
        SetProcess(false);
        advance = GetNode<Button>("Stage/Advance");
        automatic = GetNode<Button>("Stage/AutoAdvance");
        Tools.StyleCheckButton(automatic, journal: true);
        writingSound = GetNode<AudioStreamPlayer>("WritingSound");
        VisibilityChanged += () =>
        {
            if (!IsVisibleInTree()) writingSound.Stop();
        };
        automatic.Toggled += enabled =>
        {
            if (strategy != null) strategy.AutoAdvance = enabled;
            if (waiting) elapsed = 0;
        };
        advance.Pressed += AdvanceParagraph;
        var pulse = advance.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
        pulse.TweenProperty(advance, "modulate:a", 0.28f, 0.8);
        pulse.TweenProperty(advance, "modulate:a", 1f, 0.8);
        roomHeader.EventScroll.GuiInput += input =>
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
            {
                if (click.Pressed) pressPosition = click.Position;
                else
                {
                    if (pressPosition.HasValue && pressPosition.Value.DistanceTo(click.Position) < 12)
                        AdvanceParagraph();
                    pressPosition = null;
                }
            }
            else if (input is InputEventMouseMotion motion && pressPosition.HasValue &&
                pressPosition.Value.DistanceTo(motion.Position) >= 12) pressPosition = null;
        };
    }

    // 配置里的换行才是停顿点。屏幕上的折行交给 Label 排版。
    private void PrintExploreParagraphs(string description)
    {
        printing = AppendText("");
        pendingParagraphs.Clear();
        foreach (var paragraph in description.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            pendingParagraphs.Enqueue(paragraph);
        SetProcess(true);
        StartParagraph();
    }

    private void StartParagraph()
    {
        elapsed = 0;
        waiting = false;
        advance.Hide();
        if (!pendingParagraphs.TryDequeue(out var next))
        {
            SetProcess(false);
            printing.VisibleCharacters = -1;
            printing = null;
            FinishDescription();
            return;
        }
        int length = next.EnumerateRunes().Count();
        string previous = printing.Text;
        printing.Text = previous.Length == 0 ? next : previous + "\n" + next;
        paragraphStart = printing.GetTotalCharacterCount() - length;
        printing.VisibleCharacters = paragraphStart;
        // 日记音轨每 0.75 秒一组笔触，按段落时长选一个能连续播放的起点。
        const float takeSeconds = 0.75f;
        float seconds = length / CharactersPerSecond;
        int maxTake = Mathf.Max(0, Mathf.FloorToInt(((float)writingSound.Stream.GetLength() - seconds) / takeSeconds));
        if (IsVisibleInTree()) writingSound.Play(Random.Shared.Next(maxTake + 1) * takeSeconds);
    }

    public override void _Process(double delta)
    {
        if (printing == null || itemDetails.Visible || !IsVisibleInTree() || IsQueuedForDeletion()) return;
        if (Engine.TimeScale <= 0) return;
        elapsed += delta / Engine.TimeScale;
        if (waiting)
        {
            if (automatic.ButtonPressed && elapsed >= 0.5) StartParagraph();
            return;
        }
        if (!writingSound.Playing) writingSound.Play();
        int visible = paragraphStart + (int)(elapsed * CharactersPerSecond);
        if (visible >= printing.GetTotalCharacterCount()) FinishParagraph();
        else printing.VisibleCharacters = visible;
    }

    private void AdvanceParagraph()
    {
        if (printing == null || IsQueuedForDeletion()) return;
        if (waiting) StartParagraph();
        else FinishParagraph();
    }

    private void FinishParagraph()
    {
        writingSound.Stop();
        printing.VisibleCharacters = -1;
        if (pendingParagraphs.Count == 0)
        {
            StartParagraph();
            return;
        }
        elapsed = 0;
        waiting = true;
        advance.Show();
    }

    #region 展示一个事件
    private void ShowEvent(int eventID)
    {
        if (!ConfigManager.Instance.exploreEventDic.TryGetValue(eventID, out ExploreEvent ev))
        {
            GD.PrintErr($"[ExploreChooseUI] 找不到事件 {eventID}");
            BackToStrategy();
            return;
        }
        currentEvent = ev;
        GameManager.Instance.currentEventID = eventID;
        if (ev.HeadType == 1) ClearChildren(history);
        if (searchCosts != null)
        {
            AppendChanges(history, searchCosts, ConfigManager.Instance.effectTypeDic);
            searchCosts = null;
        }
        SetOptionsVisible(false);
        RefreshNumbers();
        RefreshRoomProgress();

        // 仅在配置分段处等待，全部打印完成后结算。
        string description = (ev.Des ?? "").Replace("{roomName}", currentRoom.Name);
        PrintExploreParagraphs(description);
    }

    private void FinishDescription()
    {
        var rewards = new EventRewards();
        var ui = UIManager.Instance;
        ui.WithEventRewards(rewards, () => GiveRewards(rewards));
        AppendRewards(rewards, ui.ActiveOverflowSupplies);
        SpawnOptions();
    }

    private void RefreshVisibleOptions()
    {
        if (IsQueuedForDeletion() || optionBox.GetChildCount() == 0) return;
        ClearChildren(optionBox);
        SpawnOptions();
    }

    private static void ClearChildren(Node parent)
    {
        foreach (Node node in parent.GetChildren())
        {
            parent.RemoveChild(node);
            node.QueueFree();
        }
    }

    private void SpawnOptions()
    {
        SetOptionsVisible(true);
        var ev = currentEvent;
        var scene = GD.Load<PackedScene>(OptionPath);
        if (ev.Option.Count == 0)
        {
            // 空配置也能正常收尾，不给有选项的事件追加任何退出行。
            var only = scene.Instantiate<EventOptionBar>();
            optionBox.AddChild(only);
            only.Setup("继续", true, null, 0, () => FinishEvent(false));
            return;
        }
        for (int i = 0; i < ev.Option.Count; i++)
        {
            int rank = i;   // 闭包里要固定住当前序号
            bool isExit = Rolls.IsExit(ev.ID, i);

            bool enough = true;
            Texture2D demandTex = null;
            int need = 0;
            if (!isExit && i < ev.Demand.Count)
            {
                int demand = ev.Demand[i];
                need = i < ev.DemandNum.Count ? ev.DemandNum[i] : 0;
                enough = CheckDemand(demand, need, out demandTex);
            }

            var bar = scene.Instantiate<EventOptionBar>();
            optionBox.AddChild(bar);
            if (ev.Option.Count < 3) bar.CustomMinimumSize = new Vector2(980, 136);
            bar.Setup(ev.Option[i], enough, demandTex, need,
                () => OnOptionClicked(rank));
        }
    }

    // 关键工具查角色持有，其余物品仅查探索背包。
    private bool CheckDemand(int demand, int need, out Texture2D icon)
    {
        icon = null;
        var gm = GameManager.Instance;

        if (demand >= 10000)
        {
            if (UIManager.Instance != null) icon = UIManager.Instance.GetItemIcon(demand);
            return GetProperty(demand) >= need;
        }

        if (ConfigManager.Instance.itemDic.TryGetValue(demand, out var item))
        {
            if (UIManager.Instance != null) icon = UIManager.Instance.GetItemIcon(demand);
            if (item.IsImportant == 1) return PlayerManager.Instance.HasItem(demand, need);
        }
        return gm.GetBagItemCount(demand) >= need;
    }

    private int GetProperty(int demand)
    {
        var pm = PlayerManager.Instance;
        switch (demand)
        {
            case 10001: return (int)pm.Hp;
            case 10003: return pm.Strength;
            case 10004: return pm.Agility;
            case 10005: return pm.Intelligence;
            case 10010: return (int)pm.Armor;
            case 10016: return pm.ExploreStamina;
            default: return 0;
        }
    }
    #endregion

    #region 事件结算
    // 描述打印完毕后发奖励。itemID/itemNum 成对，属性直接加，物品从池子里抽后进背包
    private void GiveRewards(EventRewards rewards)
    {
        var ev = currentEvent;
        var gm = GameManager.Instance;
        var pm = PlayerManager.Instance;
        int stars = ConfigManager.Instance.buildingDic[gm.currentBuildingID].Stars;

        for (int i = 0; i < ev.ItemID.Count; i++)
        {
            // 每栏只定一次稀有度，同栏的多件物品从同一档按权重抽取。
            int id = Rolls.Reward(ev.ID, i, stars);
            if (id == 0) continue;
            int num = i < ev.ItemNum.Count ? ev.ItemNum[i] : 0;

            // 100000 是剧情标记（记下"蓉市生物研究所"），item 表里没有，别往背包塞脏数据
            if (id == 100000)
            {
                GD.Print($"[ExploreChooseUI] 剧情标记 {id} / {num}，跳过发放");
                continue;
            }

            if (id == Consts.ExplorationNoiseEffectId)
            {
                if (subTaskId == 0 && strategy != null) strategy.AddCarefulNoise(num);
                else gm.ApplyEventNoise(currentRoom, num);
                roomHeader.SetNoise(gm.exploreNoise);
            }
            else if (id is 10006 or 10007 or 10008)
            {
                int gained = pm.GainExperienceFromEffect(id, num);
                rewards.AddEffect(id, gained);
            }
            else if (id >= 10000)
            {
                pm.AddItem(id, num);
                if (id is not (10001 or 10010 or 10016))
                    rewards.AddEffect(id, num);
            }
            else
            {
                // 同一个物品抽到多次就合并成一格显示
                var drawn = new Dictionary<int, int>();
                for (int j = 0; j < num; j++)
                {
                    int itemID = Rolls.Item(id);
                    drawn[itemID] = drawn.GetValueOrDefault(itemID) + 1;
                }
                foreach (var (itemID, count) in drawn)
                {
                    gm.CollectExplorationLoot(itemID, count);
                }
            }
        }

        if (ev.StateID != null)
            foreach (int sid in ev.StateID)
                if (sid > 0) pm.GetState(sid);

        RefreshNumbers();
    }

    #endregion

    #region 选项点击与收尾
    private void OnOptionClicked(int rank)
    {
        if (IsQueuedForDeletion() || !optionBox.Visible) return;
        var ev = currentEvent;
        SetOptionsVisible(false);
        AppendText(ev.Option[rank], choice: true);
        var gm = GameManager.Instance;

        // isRemove=1 的物品需求，选中后从背包扣掉
        if (rank < ev.Demand.Count && rank < ev.DemandNum.Count && rank < ev.IsRemove.Count
            && ev.IsRemove[rank] == 1 && ev.Demand[rank] < 10000
            && ConfigManager.Instance.itemDic.TryGetValue(ev.Demand[rank], out var required)
            && required.IsImportant != 1)
        {
            int removed = gm.RemoveBagItem(ev.Demand[rank], ev.DemandNum[rank]);
            GD.Print($"[ExploreChooseUI] 需求消耗物品 {ev.Demand[rank]} ×{removed}");
        }

        int next = Rolls.Next(ev.ID, rank);
        if (next == 9999 || next == 9998)
        {
            FinishEvent(next == 9998);
            return;
        }

        EnterEvent(next);
    }

    private void EnterEvent(int eventId)
    {
        if (ConfigManager.Instance.exploreEventDic.TryGetValue(eventId, out var nextEvent) && nextEvent.EventType == 202)
        {
            int pool = nextEvent.EnemyPool > 0 ? nextEvent.EnemyPool : currentRoom.EnemyPool;
            if (UIManager.Instance.OpenBattleFromPool(pool, this, bgImage.Texture,
                () => ResumeEvent(eventId), OnDefeat))
                return;
        }

        ResumeEvent(eventId);
    }

    private void ResumeEvent(int eventId)
    {
        if (IsQueuedForDeletion())
            return;
        Show();
        ShowEvent(eventId);
    }

    private void FinishEvent(bool keySubTaskDone)
    {
        // Commit once per card. A skipped key task keeps its card and reserved attempt.
        var gm = GameManager.Instance;
        if (subTaskId == 0) strategy?.CompleteCarefulSearch();
        else if ((keySubTaskDone || !gm.IsKeySubTask(subTaskId))
            && gm.MarkRoomSubTaskDone(currentRoom.ID, subTaskId))
            gm.AdvanceRoomProgress(currentRoom);
        BackToStrategy();
    }

    private void OnDefeat()
    {
        UIManager.Instance.DeleteUI(this);
        if (GodotObject.IsInstanceValid(strategy)) strategy.Defeat();
    }

    private void BackToStrategy()
    {
        var ui = UIManager.Instance;
        Hide();
        ui.DeleteUI(this);
        if (strategy != null && GodotObject.IsInstanceValid(strategy))
            strategy.ReturnFromSearch();
        else if (ui.CreateUI(StrategyPath) is ExploreStrategyUI replacement)
            replacement.RevealCards();
    }
    #endregion

    #region F6 单跑预览（假数据，不读项目单例）
    private void ShowPreview()
    {
        roomHeader.SetLocation("街角咖啡", "店铺大厅", 1);
        roomHeader.SetStamina(22);
        roomHeader.SetNoise(8);
        roomHeader.SetProgress(3, 8);
        bgImage.ShowRoom("room_1");
        var costs = new EventRewards();
        costs.AddStatus(ExplorationNoticeKind.Noise, 2);
        costs.AddStatus(ExplorationNoticeKind.ExploreStamina, -2);
        var effects = ConfigManager.Instance?.effectTypeDic
            ?? MyProject.Tools.JsonLoader.LoadToDic<EffectType>("effect_type");
        AppendChanges(history, costs, effects);
        AppendText("收银台后有个铁皮柜，柜门上挂着一把锁。\n锁孔边的油漆已经被刮花了。");
        AppendText("翻找收银台的抽屉", true);
        AppendText("你在几张旧收据下面找到一把钥匙。\n钥匙柄上贴着一小块胶布，写着“夜班”。");
        AppendText("用钥匙打开铁皮柜", true);
        AppendText("锁舌弹开，柜门砰的一声撞在墙上。\n你接住滑下来的棒球棍，下面还压着些物资。");
        var rewards = new EventRewards();
        rewards.AddItem(502, 1);
        rewards.AddItem(244, 1);
        rewards.AddItem(2, 2);
        rewards.AddStatus(ExplorationNoticeKind.Noise, 2);
        rewards.AddEffect(10008, 15);
        AppendRewards(rewards);
        AppendText("门外传来拖沓的脚步声。\n那声音越来越近，最后停在了门口。");
        SetOptionsVisible(true);
        var scene = GD.Load<PackedScene>(OptionPath);
        string[] texts = { "检查柜子里的暗格", "关上柜门，退回大厅", "贴近柜门，听听外面的动静" };
        for (int i = 0; i < 3; i++)
        {
            var bar = scene.Instantiate<EventOptionBar>();
            optionBox.AddChild(bar);
            bar.Setup(texts[i], true, i == 2 ? UIManager.GetEffectIcon(10005, effects) : null, i == 2 ? 20 : 0, () => { });
        }
    }
    #endregion
}

internal sealed class EventRewards
{
    internal readonly Dictionary<int, int> Items = new();
    internal readonly Dictionary<int, double> Changes = new();
    internal Action RefreshItems;

    internal void AddItem(int id, int count) => Items[id] = Items.GetValueOrDefault(id) + count;

    internal void AddStatus(ExplorationNoticeKind kind, double amount) => AddEffect(kind switch
    {
        ExplorationNoticeKind.Health => 10001,
        ExplorationNoticeKind.Armor => 10010,
        ExplorationNoticeKind.ExploreStamina => 10016,
        ExplorationNoticeKind.Noise => Consts.ExplorationNoiseEffectId,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    }, amount);

    internal void AddEffect(int id, double amount)
    {
        double total = Math.Round(Changes.GetValueOrDefault(id) + amount, 1);
        if (total == 0) Changes.Remove(id);
        else Changes[id] = total;
    }
}
