# M4 C1/C2 程序契约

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
