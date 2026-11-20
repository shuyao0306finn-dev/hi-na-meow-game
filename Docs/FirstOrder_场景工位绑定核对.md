# FirstOrder 场景工位绑定核对（2026-11-20）

以 `Assets/Scenes/SampleScene.unity` 中实际摆放的物体为依据；手绘草图只用于理解功能。`FirstOrder.unity` 现在包含完整厨房预制体和 23 个可在层级窗口检查的工位标记。`SampleScene.unity` 本身未改动。运行时只采用“已绑定”组的 8 个位置和交互盒尺寸，其余 15 个仍沿用旧工位，不能视为已对准美术资产。为维持现有试玩路线，运行时暂未给美术场景的内墙加物理碰撞，厨房外围边界与已识别的家具碰撞仍保留；这些待确认工位需要后续定点。

坐标为 `FirstOrder` 世界坐标。原场景美术整体平移 `(0, -0.5, -61.34)`，没有改变场景内部物体相对位置或缩放。标记组件 `SceneStationBinding` 的 `interactionCenter` 和 `interactionSize` 可在 Inspector 中单独调整；这不会缩放模型。

## 已绑定

| 工位 | 对应的场景物体 | 标记位置 (x, z) | 交互盒尺寸 (x, y, z) | 识别依据 |
| --- | --- | ---: | ---: | --- |
| 接水 Water | `kitchentable_sink` | (-2.97, 2.48) | (0.75, 0.60, 0.72) | 左侧小水槽 |
| 洗碗 DishSink | `kitchentable_sink_large` | (-1.88, 2.48) | (1.00, 0.60, 0.72) | 大水槽，旁边有脏盘和碗架 |
| 取盘 PlateShelf | `kitchentable_A_large`、`plate` 堆 | (-0.52, 2.48) | (0.85, 0.60, 0.75) | 水槽右边的盘子桌 |
| 切菜 Board | `knife (2)` 所在台面 | (-1.00, -2.49) | (0.72, 0.60, 0.65) | 平放的刀；墙上另有两把装饰刀 |
| 炒菜 Stove | `stove_multi`、`pot_B_stew` | (1.15, -2.91) | (1.05, 0.65, 1.05) | 南侧多头灶和锅 |
| 蛋烘糕锅 Pan | `stove_single`、`stove_single (1)`、四个 `pan_A` 锅体/锅盖 | (2.29, 0.31) | (0.75, 0.60, 1.35) | 选中时整组六个模型变青色；不再显示桌面矩形框 |
| 铁盆 BowlShelf | `pot_B (2)` | (-0.12, -2.466) | (0.75, 0.90, 0.65) | 按当前 SampleScene 的物体位置绑定，旧 `bowl` 在试玩厨房隐藏；选中时整盆变青色 |
| 土豆取料 PotatoShelf | `fridge_B`、`food_ingredient_potato` | (-3.40, -0.65) | (0.90, 0.70, 0.85) | 中左侧冰箱附近可见土豆模型 |

大部分已绑定交互盒的中心高度为 1.25 米；铁盆工位为 0.85 米，交互盒向上覆盖到镜头射线。位置和尺寸是初次对齐值，仍需在 Unity 游戏视图中由负责人检查手感。

## 待确认，未绑定到美术物体

| 工位 | 原因 |
| --- | --- |
| Flour 面粉 | 场景有 `food_ingredient_dough`，它是面团，不应当作面粉架 |
| Mixing 面糊搅拌台 | 未找到明确的搅拌设备或专用台面 |
| ToolShelf 搅拌器 | `icecream_scoop` 是冰淇淋勺，不是搅拌器 |
| HamShelf 火腿 | 现有 `food_ingredient_pepperoni` 不能直接认作火腿 |
| ChocolateShelf 巧克力 | 未找到明确模型 |
| Filling 装盘/放置台 | 多张通用台面相似，无法一一对应 |
| Filling2 装罐台 | 没有明确标记的装罐台 |
| Spare 准备台 | 多张通用台面相似，无法一一对应 |
| Delivery 取餐/收钱 | `moneydesk` 与传菜口分处不同区域，无法确定玩法应绑定哪一个 |
| SupplyWindow 补货窗 | 有 `deliiver_box1` 箱子，但未找到明确补货窗 |
| Trash 垃圾桶 | 未找到明确垃圾桶；木箱不能代替 |
| ExtinguisherShelf 灭火器 | 未找到明确灭火器 |
| FlossShelf 肉松 | 未找到明确模型或货架标签 |
| StrawberryShelf 草莓 | 冰箱内容无法从外观确认 |
| CreamShelf 奶油 | 冰箱内容无法从外观确认 |

## 场景资产自身的缺失引用

`SampleScene` 中 `Cube.220` 的网格 GUID `0cada8b8386f8d14eba65ce99e1fdbc1`、`Pot2 (1)` 的网格及材质 GUID `b3f5e4317dd129a4abb9e21d4662daa5` 在项目内找不到。这两处原有缺失没有拿别的物体代替。

## 检查方式

打开 `Assets/Scenes/FirstOrder.unity`，展开 `场景工位绑定 · 以 SampleScene 为准`。绿色线框是“已识别 · 运行时使用”的交互范围；“待确认 · 暂沿用旧工位”只记录缺口。美术厨房根对象为 `Artist kitchen scene`，墙面与天花板保留在预制体中。重新运行 `Meow Kitchen/Prepare First Order` 不应清空这些对象。

## 本地验证（2026-11-20）

- Unity Windows 构建：PASS。
- 独立运行版自动试玩：PASS；覆盖 23 个工位的可选性、8 个已识别工位的位置和交互盒、墙面和天花板保留、15 块布料与小猫碰撞关联、现有第一单流程。
- 画面核对：PASS；检查了本地 `../../outputs/FirstOrder_绑定画面_2026-11-20.png`，可见水槽、盘架、灶台、墙面和天花板。该截图只保存在本机，不提交到 Git。
- 人工手柄或键鼠试玩尚未进行；交互手感仍需在游戏视图中复核。

## 模型高亮与铁盆替换（2026-11-20）

- Pan 选中时，两个 `stove_single`、四个 `pan_A` 锅体/锅盖整体变青色；之前的桌面矩形框已停用。
- BowlShelf 改用当前 `SampleScene` 中的 `pot_B (2)`，源场景坐标为 `(-0.12, 0.942, 58.874)`。试玩厨房同步移动这个模型并隐藏旧 `bowl`，不修改 `SampleScene`。
- 这两处使用整模型高亮；其余工位仍保留原高亮方式，等待逐个确认。
- Unity Windows 构建与无图形独立运行版自动试玩：PASS；检查模型对应关系、旧盆隐藏、两处模型选中效果及原有第一单流程。
- 本地画面核对：PASS，检查 `../../outputs/FirstOrder_铁盆模型高亮_2026-11-20.png` 和 `../../outputs/FirstOrder_蛋烘糕模型高亮_2026-11-20.png`。截图只保存在本机，不提交到 Git。
- 图形模式完整证据流程仍在后续 Floss 素材 32px 截图判据处失败，与上述模型高亮无关。