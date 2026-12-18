# 主界面 HUD 资源

主界面（`UI/MainUI.tscn`、`UI/sta_hunUI.tscn`、`UI/MainStatusCard.tscn`、`UI/propertyBar.tscn`）采用与新版基地家具弹窗一致的**温润圆角暗墨暗板风格**（`1080 × 1920` 目标画布）。

## 结构与资源复用

- **顶部与底部环境暗角**：由 `MainUI.tscn` 内的轻量级 `GradientTexture2D`（`TopShade` / `BottomShade`）实时生成，无需全屏遮罩大图。
- **状态卡与属性栏底板**：统一由 `StyleBoxFlat` 矢量圆角暗板（`#061d2e` + 灰青细边 `#4784a7` + 内凹深墨数据槽 `#03101b`）绘制，饱食格与饱食状态胶囊亦全部采用矢量圆角块动态着色。
- **角色头像**：`propertyBar.tscn` 通过 `Panel`（`clip_children = ClipAndDraw`）将 `Property/property_skin.png` 裁切为平滑圆角头像。
- **保留与复用贴图**：
  - `Status/status_day.png`：主界面右上角日记本图标。
  - `Status/status_full.png`、`Status/status_empty.png`：供 `UI/HungerGainNotice.tscn` 饱食度变化提示弹窗使用。
  - `sun_flat.svg`：主界面时间卡与探索地图 `UI/time.tscn` 共用的暖色天气图标。
  - `facility_entry*.png`、`facility_radio.png`：天台设施悬浮交互入口标牌与图标集。
