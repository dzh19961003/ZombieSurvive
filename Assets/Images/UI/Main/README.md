# 主界面 HUD 资源

主界面使用深蓝底、蓝色像素切角边框和项目默认像素字体，按 1080 × 1920 的目标画布布局。时钟的主界面样式在 `UI/MainUI.tscn` 的实例上覆盖，探索地图继续使用共用时钟场景。

## 复用

- 饱食度、时间、属性及睡觉共用 80 × 80 的 `hud_panel.png`，四侧九宫格边距均为 26 像素。
- 字体沿用 `Fonts/font_bold.tres`，通过现有 `building/warehouse/inventory_theme.tres` 继承。
- 床、闪电、拳头、鞋和大脑复用现有图片，心形直接使用 `Battle/hp_icon.png`。
- 头像框与血条复用 `health_track.svg` 的切角边框。

## 图标与底图

| 文件 | 原始尺寸 | 用途 |
| --- | --- | --- |
| rice_flat.png | 70 × 74 | 左上角米饭图标 |
| apple_active.png | 48 × 58 | 饱食度有效格 |
| apple_inactive.png | 48 × 58 | 饱食度空格 |
| hunger_strip.svg | 502 × 95 | 统一饱食状态底条 |
| health_track.svg | 408 × 52 | 血条和头像底框 |
| health_fill.svg | 392 × 40 | 血条填充 |
| sun_flat.svg | 32 × 32 | 时间面板天气图标 |

米饭和苹果由 imagegen 生成，按实际控件尺寸裁切为透明 PNG。文字、日期、属性和血量仍为项目实时更新的 Label。

## 旧资源清理

确认无引用后删除旧 HUD 图片 `UI/New/hunger.png`、`UI/New/foodProgress.png`、`UI/New/foodProgress_2.png` 及对应导入文件。物品系统仍使用的 `Items/rice_icon.png` 保留。

## 验证

- C# 编译通过。
- 在 Godot 中验证饱食度 0–3 的图标和状态名称、体力、血量、属性、日期及时间更新。
- 在 1080 × 1920 下与参考图等比例对照，并验证仓库和属性入口、睡觉确认弹窗及取消操作。测试未读写存档。
