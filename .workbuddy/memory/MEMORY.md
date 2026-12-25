# ZombieSurvive 项目约定

## 基本信息
- 引擎：Godot 4.7
- 语言：C#
- 类型：2D 手机游戏（僵尸生存）
- 分辨率：1080×1920，竖屏，Canvas Items 拉伸

## 战斗丧尸立绘

- 默认交付同一角色的待机、攻击、受击三张透明 PNG。统一用 600×638 画布，构图到大腿中段，三张保持相同的尺度和对齐基准。衣着符合中国现代生活或职业背景，恐怖程度以外卖小哥为上限，避免血腥和猎奇。
- 后续立绘把脸和手上的灰褐脏污、暗红旧血渍画得比外卖小哥和双头丧尸现有立绘更明显。攻击表情用压眉、皱鼻、咬牙等动作表现得更狰狞。
- 每个角色用一张通用受击图，定格命中当下。不同角色可用躯干回退、肩膀受力侧转、手臂因惯性甩开等动作。丧尸没有痛觉，脸保留空洞或松弛的表情，避免做出捂住伤处、护挡或皱脸忍痛的动作。
- 女性丧尸的受击幅度更小，以肩膀轻偏、躯干短促回退和发丝或衣料的轻微惯性表现命中。
- 后续丧尸在待机时能看见指甲和指节的初步变异，攻击时利爪从原有指甲位置明显伸长。编号越靠后、实力越强的角色，攻击利爪越长，手部变异越明显。
- `enemy_5` 是穿 JK 风工作制服的年轻成年女性网咖前台，可以用工牌和接待耳麦突出职业。
- 生成的正式立绘直接放进 `Assets/Images/UI/Battle/`，文件名取 `Config/enemy.json` 的 `image(string)` 值。待机用 `<image>.png`，攻击用 `<image>_attack.png`，受击用 `<image>_behit.png`。多个敌人条目共用同一个 `image` 时只放一套。
- 只有用户明确要求时才录制视频。

## 用户背景
- C# 初学者，Godot 不熟，代码要注释详细、避免过度抽象

## 框架约定
- 根场景 Main.tscn 永不卸载，UIManager/SceneLoader/ConfigManager/SaveManager 全挂在这里
- 不使用 GetTree().ChangeSceneToFile()，统一走 SceneLoader.Instance.GoTo()
- 子场景动态挂入 SceneContainer 节点
- 打开/关闭UI面板用 UIManager.Instance.ShowPanel(路径) / HidePanel(路径)
- 存档系统：实现 ISaveable 接口 + AddToGroup("Save")，SaveManager 自动发现
- 探索进度：【新规则已废除百分比】房间探索度/搜索度百分比全部作废，改用最大次数
  room.exploreNum 与剩余次数 GameManager.roomExploreNum[roomID]，读写统一走
  GetRoomExploreNum / CostRoomExploreNum / SetRoomExploreNum（已接存档，不要直接查字典）。
  旧 GetExploreProgress / AddExploreProgress / SetExploreProgress 只服务旧代码，新流程不用
- 类型坑：多个脚本只 using 了 Godot.Collections，没 using System.Collections.Generic，
  写 Dictionary<int,int> 实际是 Godot.Collections.Dictionary，报错栈会指向引擎 Dictionary.cs
  input_event 仍会触发。UIManager.IsSceneClickBlocked() 自动扫描直接子节点判定
  （Visible=true + mouse_filter≠Ignore + 宽高各占屏幕80%以上），新增面板无需写任何代码；
  建筑脚本点击前调一次即可。MainUI 因 mouse_filter=Ignore 天然放行

## 转场/淡入节奏控制
- 纯代码创建全屏 Control 用 CanvasLayer(Layer=100) 挂到 UIManager.Instance 下，保证盖住所有面板
- 控制节奏用 Task.Delay(16) 按帧步进，和 TextTyper 的淡入写法一致（项目已验证可用）
- StartMenu.OpenDiary() 是"日记前转场"的统一收口（新游戏/继续/睡觉 三条路径都走它）
- 纯代码建 Control 的锚点要用 SetAnchorsPreset(Control.LayoutPreset.FullRect, false)，
  不能用属性初始化器里的 AnchorsPreset（类型转换报 CS0266）；GrowDirection 同理别强转 int

## 探索事件表（第五大点起的新流程）
- 事件读 Config/explore_event.json（84条，生成类 ExploreEvent），不是旧 Config/event.json（10条）
- 快速搜索→room.EventPool、仔细搜索→room.EventPool2（旧 GM.LoadEvent 是反的，别照抄）；
  起始事件只留 headType=1 且 eventType 非 102/103
- 10000 是属性/物品分界；nextEvent 9999 普通结束 / 9998 关键支线结束 / 指向 202 触发战斗
- 支线阈值 = ceil(exploreNum × triggerProgress/100)，已探索次数（exploreNum - 剩余）达标必触发
- 事件链走完回 ExploreStrategyUI：策略界面不销毁，详情界面 DeleteUI 后调 strategy.RefreshAll()
- 每做完一个 UI 必须按 Docs/UI视觉验证流程.md 跑一遍（Tools/ui_visual_check.py --preset xxx）

## 目录结构
- Scripts/Tools/ — 工具类（ConfigManager、UIManager、SceneLoader、SaveManager等）
- Scripts/GameLogic/ — 游戏逻辑
- UI/ — 面板预制体 .tscn
- Scene/ — 游戏子场景 .tscn
- Docs/ — 说明文档
