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


## D1

- `Assets/Scripts/DayFlowState.cs`：`DayPhase` 增加 `PreOpen`；新增 `EvaluatePhase(model, started, dayOpen)`，旧模式恒 `Playing`，经济模式未开门为 `PreOpen`。
- `Assets/Scripts/KitchenModel.cs`：新增 `DayRuntime` 日运行事实、`BeginPreOpenDay()`、`TryOpenDay()`、`SetBusinessOpen()`；开店前 `Tick` 冻结 `waitingTime`，交付口按 F 返回“先开门营业”且零修改。
- `Assets/Scripts/KitchenGame.DayFlow.cs` / `KitchenGame.Selection.cs`：确认选猫后进入 `PreOpen`；`CurrentDayPhase` 与 `BusinessOpen` 是 HUD/顾客/交付的唯一读取点。
- `Assets/Scripts/CookingHudGameView.cs`：开店前不生成订单 HUD 快照；`KitchenWorld.Formal.cs` 与 `KitchenWorld.cs` 在开店前隐藏顾客，开门后由正式表现刷新创建。
- `Assets/Editor/M4D1Checks.cs`：只跑阶段、等待冻结、交付拒绝、开门一次与模型重置检查，不启动 Play Mode。

D1 边界：不接店门碰撞体与准星提示（D2）；不接首日练习门禁（T2）；次日 `PreOpen` 结转归 D3。

D1 回归迁移：M2 的正式纯模型 fixture 显式 `SetBusinessOpen(true)`；V7 的正式六架断言改为常温室三架 + 冷料不直取，奶油来源改为冷柜空碗门槛；V9 重开后再次交付前显式开门。旧模式与 `-prototype-smoke` 断言不变。


## D2

- `Assets/Scripts/DoorInteractable.cs`：独立店门命中体，不新增 `Spot`；只提供瞄准点，不写营业状态。
- `Assets/Scripts/KitchenWorld.cs` / `KitchenWorld.Formal.cs`：在出生点附近按视线无遮挡选点，生成小立牌式程序占位店门（立牌、`F · 开门营业` 文字、Trigger 碰撞体）；正式门模型/动画不做。
- `Assets/Scripts/KitchenGame.cs`：准星命中店门时显示 `F · 开门营业`，短按 F 只调用 `TryOpenDoor()`；开门后顾客出现、第一单文案出现、等待计时开始，店牌改为 `已开门`，再次按 F 无事件。
- `Assets/Scripts/KitchenGame.DayFlow.cs`：`TryOpenDoor()` 拒绝未确认、已开门、已开过、菜单/平板/冷冻柜/选猫结束模态；成功路径统一刷新表现与光标。

D2 边界：店门是程序占位；不做开门动画、门模型、音效资源；首日练习未完成时的门禁仍归 T2。

本地目视核对（2026-11-23）：通过。检查 `outputs/M4-D2-visual-final/开店前_店门提示.png`、`outputs/M4-D2-visual-final/开门后_第一单HUD.png`；小立牌不遮挡主厨房视野，开门前显示 `F · 开门营业`，开门后改为 `已开门`，HUD 出现第一单。截图仅保留本机，正式门模型与最终位置仍待美术确认。

## T1

- `Assets/Scripts/FirstDayDirector.cs`：开场 `TXT-OPEN-01..03` 的气泡索引、老板名/店名采集、默认名、12 字上限、空名/控制字符校验、同一次确认只写一次；移动累计口径复用 `IntroduceAndFridgeContract.MoveDone`。
- `Assets/Scripts/FirstDayTutorialView.cs`：程序合同壳；开场/命名模态，空格或点击只续一个气泡，命名框聚焦时文本输入不进入场景。
- `Assets/Scripts/KitchenGame.FirstDay.cs`：正式选猫确认后接入导演；模态期间 `PauseGate.openingModalOpen` 暂停四类营业时钟并释放光标；店名确认后统一松键门。
- `Assets/Scripts/PauseGate.cs`、`M3UiCommand.cs`、`KitchenGame.Commands.cs`、`KitchenGame.cs`：接入 `openingModalOpen`；旧调用点默认 false。
- `Assets/Editor/M4T1Checks.cs`：开场/命名/输入矩阵/占位符检查；不启动 Play Mode。

T1 边界：不做王大锤头像、正式对话框、场景箭头与正式命名页美术；开场只做 `01..03`，不把命名再次提交给对白。

## T2

- `Assets/Scripts/FirstDayDirector.cs`：练习 `Batter → Bake → PlateFold → Recycle → Done`，按模型事实取最远步；移动阈值后进入练习；着火/熟饼/焦饼优先于普通练习提示。
- `Assets/Scripts/KitchenModel.cs`：新增 `ClearPracticeItems()` 与 `TrashedFoldedCakeCount`；回收只把对折饼计入事实，清理只重置台面/手持/饼锅/洗碗并恢复碗、搅拌器、盘、灭火器，不回补库存、不改余额/订单/评价。
- `Assets/Scripts/FirstDayTutorialView.cs`：顶部任务标题+补充提示、底部王大锤短台词、`1/3`–`3/3` 练习进度、二次确认跳过按钮；进度只在练习阶段显示。
- `Assets/Scripts/KitchenGame.DayFlow.cs`：`TryOpenDoor()` 在练习完成/跳过且清理落地前拒绝开门；完成或跳过后才进入可开门态。
- `Assets/Scripts/TutorialState.cs`：`TUT-00A..D` 的触发/完成接入导演事实；文本占位符 `{老板名}`、`{店名}`、`{名次}` 从模型店铺档案取同一真源。
- `Assets/Editor/M4T2Checks.cs`：练习顺序、事实超前、回收、跳过幂等、清理、开门门禁与优先级检查；不启动 Play Mode。

T2 边界：不做正式箭头、头像、语音、逐字机与正式跳过按钮美术；首单必须另做一份，练习饼不进订单、不结账。

## T1/T2 本地检查

```text
Unity.exe -batchmode -quit -projectPath D:\Projects\Hi-na-meow\hi-na-meow-game ^
  -executeMethod M4T1Checks.Run -evidence-dir D:\Projects\Hi-na-meow\outputs\M4-T1

Unity.exe -batchmode -quit -projectPath D:\Projects\Hi-na-meow\hi-na-meow-game ^
  -executeMethod M4T2Checks.Run -evidence-dir D:\Projects\Hi-na-meow\outputs\M4-T2
```

最近结果：`M4_T1_CHECKS_PASS 29/0`、`M4_T2_CHECKS_PASS 17/0`；M4 C1/C2/D1 回归分别 `22/0`、`23/0`、`15/0`。证据仅保留在本机 `outputs/`，不入库。

## T3

- `Assets/Scripts/SupplyGuideState.cs`：第二单 `TXT-SUP-01..06` 的六步供给导演：打开上新、确认五项免费学习、订货、关平板、收箱、就绪；供给步骤优先于 `TUT-07/08/09`。
- `Assets/Scripts/TutorialState.cs`：`TUT-07/08/09` 保持原有触发/完成；新增 `TUT-COLD-01/02` 的第三单草莓与神奇冰箱事实，完成条件读取整颗草莓、冰箱加工态和草莓酱。
- `Assets/Scripts/TutorialPresentation.cs`：`TutorialCardInfo` / `TutorialBubbleState`，提供顶部标题、补充提示、单目标和「／」气泡推进；不写已播集合。
- `Assets/Scripts/KitchenModel.cs`、`CommerceState.cs`：最小日账本 `TodayPurchases`、`TeachingCost`、`TodayReceipts`、`TodayProfit`；成功下单记采购，实收记收入，练习清理按实际耗用记教学成本。
- `Assets/Editor/M4T3Checks.cs`：供给六步、冷柜/冰箱提示、TUT-07/08/09 与标准账本检查，不启动 Play Mode。

T3 边界：不代玩家解锁、下单、收箱或交付；不做利润 UI、日报、图表；教学成本不额外扣现金。

## T4

- `Assets/Scripts/FirstDayTutorialView.cs`：营业中叠层显示顶部任务标题/补充提示/单目标、底部王大锤短台词；练习进度和跳过只在练习阶段显示；业务提示不显示进度和跳过。
- `Assets/Scripts/KitchenGame.FirstDay.cs`：营业中空格只推进教程气泡；`F/E` 仍走取放/加工；平板/菜单/冷冻柜打开或火情时不消费。
- `Assets/Scripts/KitchenGame.Tutorial.cs`：`InitializeTutorial` 接入 Awake 的教程采样；正式 HUD、手绘 HUD 或教程叠层任一可用即可呈现，不再依赖旧 `hudView`。
- `Assets/Editor/M4T4Checks.cs`：C2 的 17 个 ID 全部有卡面、`TXT-SUP-01..06` 全部可查、气泡单步推进、UI 关闭重算与输入矩阵检查，不启动 Play Mode。

T4 边界：不做正式箭头、头像、对话框和跳过按钮美术；单目标以程序壳文字/标记表示，不绑正式美术目标。

## T3/T4 本地检查

```text
Unity.exe -batchmode -quit -projectPath D:\Projects\Hi-na-meow\hi-na-meow-game ^
  -executeMethod M4T3Checks.Run -evidence-dir D:\Projects\Hi-na-meow\outputs\M4-T3

Unity.exe -batchmode -quit -projectPath D:\Projects\Hi-na-meow\hi-na-meow-game ^
  -executeMethod M4T4Checks.Run -evidence-dir D:\Projects\Hi-na-meow\outputs\M4-T4
```

最近结果：`M4_T3_CHECKS_PASS 19/0`、`M4_T4_CHECKS_PASS 12/0`；C1/C2/D1/T1/T2 回归分别 `22/0`、`23/0`、`15/0`、`29/0`、`17/0`。当前构建 `outputs/M4-T3T4-build/MeowKitchen.exe`，`-prototype-smoke`、`-m2-smoke`、`-opening-ui-smoke` 均 PASS。

## D3

- `Assets/Scripts/KitchenModel.cs`：新增 `BeginNextDay()`；保留余额、常温/冷冻库存、解锁、评价、排行、店铺档案，清空台面/手持/饼锅/洗碗/当日订单/收款/账本并恢复基础器皿。
- `Assets/Scripts/CommerceState.cs`：`BeginNextDay()` 保留已解锁配方，只清当日货箱、序号与事件。
- `Assets/Scripts/KitchenGame.DayFlow.cs`：新增 `TryStartNextDay()`；先置 `nextDayApplied` 再执行，双击/连按只成功一次；次日进入 `PreOpen`，顾客隐藏、店门关闭，F 开门返回“次日营业内容尚未接入”。
- `Assets/Scripts/EndShiftView.cs`：EndOptions 增加程序按钮“开始下一天”；AwaitFinalMoney 隐藏，不挡收款。
- `Assets/Editor/M4D3Checks.cs`：保留/清空字段、次日 PreOpen、器皿恢复与重复调用检查，不启动 Play Mode。

D3 边界：不做磁盘存档/读档、次日顾客、次日订单和多日剧情。

## Q1

- `Assets/Scripts/KitchenGame.cs`：正式模式使用 `shareSingleBowl=true`；启动烟测/旧 M2 保持 false，当前非正式开场试玩保持原有共享碗行为。
- `Assets/Scripts/KitchenModel.cs`：正式第三单按已有 `deliveredCakes` 走第一盘 `已交 1 / 2`、第二盘交齐才 `served` 和收款；旧同盘模型保留为 legacy-only。
- `Assets/Editor/M4Q1Checks.cs`：正式两盘、错料/焦饼仍接收、重复收款与 legacy 同盘对照，不启动 Play Mode。
- `Assets/Editor/M3D3Checks.cs`：DayPhase 期望迁移到 `SelectCat/PreOpen/Playing/AwaitFinalMoney/EndOptions`，主三单 fixture 显式开门；同盘语义在该历史诊断中继续按 legacy-only 保留。

Q1 边界：不改订单价格、配料规则和评价规则；正式美术/两盘专用提示仍归后续 UI 任务。

## Q2

- `Assets/Editor/M4Q2Checks.cs`：开门、冷柜取放、下单/收箱、跳过、开始下一天各连按 20 次；暂停 60 秒恢复不补帧；生成 `idempotence` 与本地 `evidence-index.csv`。
- 本地回归已完成：M2 CP2 `14 PASS / 0 FAIL / 2 NOT_IMPLEMENTED`（V11/V12 仍按未实现记录）；M3-D3 `56/0 PASS`；M3-D2 confirm fixture `PASS`；M4 I1/I2/I3/F1/F2/S2 分别 `22/19/15/18/13/18` 全 PASS。
- 最终构建 `outputs/M4-FINAL-build/MeowKitchen.exe`；`-prototype-smoke`、`-m2-smoke`、`-opening-ui-smoke` 均 PASS。

Q2 已知项：M3-D1 正式资源门仍按 83 项缺件 `BLOCKED`，其历史 baseline capture 仍报既有 `WORLD_BASELINE_CAPTURE_EXCEPTION`；本次没有把缺件或该历史诊断包装成通过。M3 Play/V5 真人证据仍需正式资源齐全后补跑。
