# M4 C1 程序契约

本目录只登记 C1 冻结的契约与预期差异，不登记验收通过结论。

- `Assets/Scripts/IntroduceAndFridgeContracts.cs`：`ColdSku`、`PreOpenStage`、`PracticeStep`、`MagicFridgePhase`、`DayRuntime`、`MagicFridgeState` 数据槽，以及冷柜容量/预留/取放/下单公式。
- `Assets/Editor/M4Checks.cs`：只跑 C1 合同检查（当前 22 条），不跑 M2/M3 全量回归，不启动 Play Mode。
- `formal-diff.csv`：正式模式相对旧模式的预期差异模板；`status=planned` 表示尚未实现或尚未判定，不能当通过证据。

C1 边界：只写合同和空壳，不接入 `KitchenModel`、`CommerceState`、HUD、场景或营业流程；F1/D1/T2 开始后才消费这些契约。
