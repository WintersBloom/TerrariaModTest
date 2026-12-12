# 原版昆虫类 NPC 贴图（弹幕 / 粒子参考）

来源：`C:\Program Files (x86)\Steam\steamapps\common\Terraria\Content\Images\NPC_<id>.xnb`
提取工具：`_tmp\xnbtool`（`dotnet run --no-build -- npc <ids...>`）
NPCID 常量取自 tModLoader 1.4.4.9 的 `Terraria.ID.NPCID`（`_tmp\NPCID.cs`，ilspycmd 反编译）。

总览图见 `_preview_insects.png`（按 ID 顺序拼贴，左上角数字是 ID）。

| 文件 | NPCID 常量 | 中文名 | 尺寸(px) | 帧数(约) |
|---|---|---|---|---|
| `NPC_205.png` | `Moth` | 蛾（地下丛林） | 80×198 | 3 |
| `NPC_355.png` | `Firefly` | 萤火虫 | 10×64 | 4 |
| `NPC_356.png` | `Butterfly` | 蝴蝶 | 24×576 | 24（8 色 × 3 帧） |
| `NPC_444.png` | `GoldButterfly` | 金蝴蝶 | 24×74 | 3 |
| `NPC_477.png` | `Mothron` | 蛾怪（日食 Boss） | 156×720 | 5 |
| `NPC_478.png` | `MothronEgg` | 蛾怪蛋 | 38×42 | 1 |
| `NPC_479.png` | `MothronSpawn` | 小蛾怪 | 62×204 | 3 |
| `NPC_595.png` | `BlackDragonfly` | 黑蜻蜓 | 20×48 | 3 |
| `NPC_596.png` | `BlueDragonfly` | 蓝蜻蜓 | 20×48 | 3 |
| `NPC_597.png` | `GreenDragonfly` | 绿蜻蜓 | 20×48 | 3 |
| `NPC_598.png` | `OrangeDragonfly` | 橙蜻蜓 | 20×48 | 3 |
| `NPC_599.png` | `RedDragonfly` | 红蜻蜓 | 20×48 | 3 |
| `NPC_600.png` | `YellowDragonfly` | 黄蜻蜓 | 20×48 | 3 |
| `NPC_601.png` | `GoldDragonfly` | 金蜻蜓 | 20×48 | 3 |
| `NPC_604.png` | `LadyBug` | 瓢虫 | 26×160 | 8 |
| `NPC_605.png` | `GoldLadyBug` | 金瓢虫 | 26×160 | 8 |
| `NPC_653.png` | `HellButterfly` | 地狱蝴蝶 | 24×72 | 3 |
| `NPC_661.png` | `EmpressButterfly` | 女皇蝴蝶 | 24×72 | 3 |

## 做弹幕时的用法

- 昆虫类贴图都是**纵向排列的帧**：`帧数 = 高度 / 单帧高度`，单帧高度按上表推算（如蝴蝶 24×24、蜻蜓 20×16、瓢虫 26×20）。
- 直接引用：`ModContent.Request<Texture2D>("OurMod/Assets/VanillaInsectNPCs/NPC_596")`。
  注意 `build.txt` 里这些被 `buildIgnore` 排除，正式引用前要先把 `Assets/VanillaInsectNPCs/*` 从 ignore 里去掉，否则游戏运行时读不到。
- 这些是**NPC 贴图**，不是弹幕贴图：尺寸普遍偏大（蝴蝶 24×24、蛾怪 156×144），当弹幕用要缩小或裁掉翅膀外侧。
- 翅膀扇动只有 3 帧，做弹幕建议**只取一帧**当静态贴图，靠 `Projectile.rotation` + 拖尾 + Dust 动起来，比逐帧播放更像原版剑气。

## 已知缺口

- 1.4.4.9 的 `NPCID` 里**没有草蛉（Lacewing）**，那是 1.4.5 才加的。
- 蝎子(`Scorpion` 367)、蚱蜢(`Grasshopper` 377)、椿象(`Stinkbug` 669) 属于同类昆虫但不在"蝴蝶蛾子"范围，需要可另提。
