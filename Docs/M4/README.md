# M4 C1/C2/I1 程序契约

本目录只登记契约与预期差异，不登记验收通过结论。

## C1

- `Assets/Scripts/IntroduceAndFridgeContracts.cs`：`ColdSku`、`PreOpenStage`、`PracticeStep`、`MagicFridgePhase`、`DayRuntime`、`MagicFridgeState` 数据槽，以及冷柜容量/预留/取放/下单公式。
- `Assets/Editor/M4Checks.cs`：只跑 C1 合同检查（当前 22 条），不跑 M2/M3 全量回归，不启动 Play Mode。
- `formal-diff.csv`：正式模式相对旧模式的预期差异模板；`status=planned` 表示尚未实现或尚未判定，不能当通过证据。

C1 边界：只写合同和空壳，不接入 `KitchenModel`、`CommerceState`、HUD、场景或营业流程；F1/D1/T2 开始后才消费这些契约。

## C2

- `Assets/Scripts/TutorialState.cs`：保留 M3-D4 已发布的 11 个营业内 ID；追加 `TUT-00A..D`、`TUT-COLD-01/02` 的文本、触发/完成文字与优先级。
- `Assets/Scripts/KitchenGame.Tutorial.cs`：教程采样的游戏层落点；C2 不接入 `Awake`/`Update`/HUD。
- `Assets/Editor/M4C2Checks.cs`：只跑教程 ID/文本/优先级合同检查，不跑 M2/M3 全量，不启动 Play Mode。

C2 边界：新 6 个 ID 的实际 `IsTriggered/IsCompleted` 由 T1/T2 接入 `FirstDayDirector` 后补齐；C2 不读模型、不写模型、不改 HUD。

## I1

- `Assets/Scripts/KitchenModel.cs`：正式模式新增 `coldStock`（火腿/草莓/淡奶油，首日各 0），新增 `ColdStockOf`、`ColdReservedOf` 与 `ColdCapacityPerItem`；`formalShelf` 收窄为土豆/肉松/巧克力三架。
- `Assets/Editor/M4I1Checks.cs`：只跑冷柜库存与正式货架收窄检查，不跑 M2/M3 全量，不启动 Play Mode。

I1 边界：只落模型库存与货架表；订货路由、冷柜页、UI 和取放命令分别留给 I2/S1。


## I2

- `Assets/Scripts/CommerceState.cs`：`StockOf/SetStock` 把冷料路由到 `coldStock`，常温料仍走 `shelfStock`；`CanSubmit` 与 `TryReceiveBox` 按 10 份上限和待收预留做原子校验。
- `Assets/Scripts/TutorialState.cs`：供给提示改为经 `CommerceState.StockOfIngredient` 读库存，避免冷料只看 `shelfStock`。
- `Assets/Editor/M4I2Checks.cs`：只跑订货/收箱/库存路由检查，不跑 M2/M3 全量，不启动 Play Mode。

I2 边界：不改价格、包规格、解锁价格；冷柜页与取放 UI 留给 S1/I3。


## I3

- `Assets/Scripts/CommerceState.cs`：新增 `TryTakeCold` / `TryPutBackCold`；火腿与整颗草莓要求空手，淡奶油要求空小碗；放回只接受同种 `coldRaw` 未加工原料，预留位不足整次拒绝。
- `Assets/Scripts/KitchenModel.cs`：`Item.coldRaw` 记录冷柜原料来源，供放回时区分原料与成品。
- `Assets/Editor/M4I3Checks.cs`：只跑冷柜取放合同检查，不跑 M2/M3 全量，不启动 Play Mode。

I3 边界：不接冷柜页，不做 UI 按钮；取料不记成本，放回不改余额。


## S1

- `Assets/Scripts/ColdStorageView.cs`：冷冻柜整页合同壳，三张卡、右侧滚动条、滚轮、返回、占位图标；拿取/放下按钮保持禁用。
- `Assets/Scripts/KitchenGame.ColdStorage.cs`：在正式模式把仓库冷冻柜 `HamShelf` 映射到整页；`StrawberryShelf`/`CreamShelf` 是厨房冰箱，留给 `F1` 的神奇冰箱；`Esc` 关闭；打开/关闭统一走 `NotifyColdStorageOpened/Closed`。
- `PauseGate` / `UiCursorState`：新增 `coldStorageOpen`，打开时暂停四类营业时钟并释放光标，Tab/场景输入不穿透。

S1 边界：不接 `TryTakeCold/TryPutBackCold`，卡片按钮仍是禁用的程序占位；正式皮肤、图标和滚轮音效不做。


## S2

- `Assets/Scripts/CommerceState.cs`：新增只读 `CanTakeCold` / `CanPutBackCold`，卡片按钮与命令共用同一套门禁。
- `Assets/Scripts/ColdStorageView.cs`：三张卡的拿取/放下按钮接 `KitchenGame.TryTakeColdFromStorage` / `TryPutBackColdFromStorage`；库存、待收预留、手持状态和失败原因实时刷新。
- `Assets/Scripts/KitchenGame.ColdStorage.cs`：页面命令入口；成功后刷新卡片，失败只回原因。
- `Assets/Editor/M4S2Checks.cs`：只跑按钮门禁的只读性与拒绝原因检查，不启动 Play Mode。

S2 边界：不改正式模式的小碗/一盘一份语义（留给 Q1）；淡奶油在正式模式没有空小碗时按钮保持禁用并显示原因。


## F1

- `Assets/Scripts/KitchenModel.cs`：新增 `Kind.Strawberry`；`Ingredient.Strawberry` 原料改为整颗、成品为草莓酱；`MagicFridgeState` 接入 `StrawberryShelf`/`CreamShelf` 两层厨房冰箱。
- `Assets/Scripts/IntroduceAndFridgeContracts.cs`：`MagicFridgeState` 增加放入/按住 F/松键保留/成品取出的状态机。
- `Assets/Editor/M4F1Checks.cs`：只跑整颗草莓与神奇冰箱状态机检查，不启动 Play Mode。

F1 边界：仍用程序占位视觉；正式冰箱动画、烟雾与音效不做；未切换正式小碗语义，当前允许空铁盆作为取酱容器的过渡兜底，Q1 再收口为小碗。


## F2

- `Assets/Scripts/KitchenModel.cs`：新增 `ClearMagicFridgeForDayEnd()`；`Reset()` 走 `MagicFridgeState.ResetDay()`；`HamShelf` 是仓库冷冻柜入口，`StrawberryShelf`/`CreamShelf` 是厨房冰箱。
- `Assets/Editor/M4F2Checks.cs`：检查松键保留、跨层共用状态、无空碗拒绝、取酱不重复扣料、日结清空与错误原料。
- 音效只沿用既有 `fridge_open` / `finish` cue，不新增音频资源。

F2 边界：通用台面/手持的跨日清理仍归 D3；F2 只清神奇冰箱加工态。
