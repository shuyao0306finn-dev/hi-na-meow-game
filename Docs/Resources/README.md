# 资源实际交接登记（P4）

日期：2026-11-24。登记基线：主检出 `develop`、`b72561a`，并读取本工作区当时已出现的 P1/P2/P3 音频与 UI 改动。执行者：Deepseek P4 资源登记。Unity 2022.3.62f3c1，入口 `Assets/Scenes/FirstOrder.unity`。

本目录只做资源登记，不认证正式交件，不替代 `Assets/Resources/M3/asset-manifest.json`，也不把程序合同壳、样例模型、程序生成音或模板页写成正式完成。P4 未启动 Unity，编译、运行与打包由统筹执行。

## 合入最新 develop 后的状态

2026-11-25 已整合 `8cb94f6`。当前烘饼阶段为 5 秒，状态点为 5/10/15/20 秒；音频在 Unity Play Mode 与 Windows Player 各通过 82 条断言。经营规则 49 项及暂停、存档恢复、跨日、破产重开联调通过，记录见 [实施与验证记录](实施与验证记录_20261125.md)。

该提交已接入 `Assets/Resources/Characters/` 下的四主角及三顾客、手绘冷柜/暂停/信箱/排行榜/上新页面、锅和加工进度。经营存档支持营业起点与完成日的 Closing 检查点，不能描述为任意中途状态的精确续档。音效 13 类仍未绑定正式 clip，BGM 仍为零首。

以下六类 CSV 和“初次盘点结论”保留 `b72561a` 的历史盘点口径；不能据旧表判定新接入资产缺失。当前接入以 `Docs/经营规则与UI接入_20261124.md` 及对应页面、角色交接记录为准。M3 manifest 的 83 个定位槽位仍未填写，说明正式 manifest 认证尚未完成，不代表当前试玩没有角色或 UI 资源。

## 初次盘点结论

本轮程序实施和最终验收见 [实施与验证记录](实施与验证记录_20261125.md)。音频探针在 Unity Play Mode 和 Windows Player 各通过 75 条断言；正式声音与角色等资源仍按下表记录交件状态。

- `Assets/Scenes/FirstOrder.unity` 的 `formalWorld` 为 `0`，是当前可试玩现场；`Assets/Scenes/M3Main.unity` 的 `formalWorld` 为 `1`，是正式入口。正式入口受 D1 缺件门约束。
- `Assets/Resources/M3/asset-manifest.json` 当前有 83 条资产记录和 23 条工位记录。83 条资产中，`sourcePath`、`guid`、`prefabOrTexture`、`pivot`、`colliderNotes`、`handBonePath` 的已填数量均为 **0**；这表示正式 3D 资源尚未交件，不表示工程里没有任何可运行样例。
- 工程内已有可运行样例：`KitchenScene.prefab`、食物与器皿预制体、`BiscuitCat.prefab`、部分猫动作、NiniUI 页面、通用按钮与若干加工粒子。它们只能登记为样例。`Assets/Resources/LocalCats/` 与 `Assets/LocalImports/` 还被 `.git/info/exclude` 排除，只在本机存在，不能作为干净拉取后可复现的正式交件。
- `Assets/Resources/M3/selection-assets.json` 的四张猫预览和正式选猫页均标记未交付；`end-assets.json` 的正式结束页也标记未交付。`Assets/M3/` 与 `Assets/M3A2/` 下的页面是可编辑模板或合同壳，不是正式美术。
- `Assets/Resources/Audio/KitchenAudioConfig.asset` 已建立 13 个稳定音效 ID，所有 `clip` 仍为空，`bgm` 为 `[]`。代码绑定入口已存在；正式声音素材未交付，运行时应安全静音。不能把旧程序 Tone、测试波形或占位音算作交件。
- 用户自由拍照与本地相册已实现，照片写入 `Application.persistentDataPath/Photos`。评价数据只有 `photoKey`，例如 `review/ORDER-03`；评价行没有绑定实际照片图像，也没有自动生成“二盘照片”。这两件事要分开登记。
- 完整存读档未实现。当前只有设置持久化、本机照片文件、重新体验和次日入口；订单、库存、评价、营业日等长期存档链路没有完成。这不是“缺一张素材”，不能由美术文件补齐。

## 六类登记表

| 类别 | 文件 | 登记重点 |
| --- | --- | --- |
| 角色和动作 | `01_角色与动作.csv` | 四主角、王大锤、首日三顾客、后续街坊；骨骼、手骨、站走拿放、托碗、托盘、灭火器和两盘空间 |
| 场景和模型 | `02_场景与模型.csv`、`02_M3清单83项.csv` | 可玩样例、23 工位、盆碗盘、原料包装、锅饼、钱堆、箱子、脏盘；逐项保留 M3 槽位状态 |
| 界面和动效 | `03_界面与动效.csv` | 开场、命名、HUD、平板五应用、设置、暂停、拍照、结算及 A1/A2 合同 |
| 制作特效 | `04_制作特效.csv` | 工位浅烟、泡泡、焦烟、火、灭火喷雾；暂停冻结与结束撤销 |
| 音频 | `05_音效13类.csv`、`05_BGM列表.csv` | 13 类音效的素材要求、目标路径、配置行与代码绑定；BGM 保持零首真实空表 |
| 文本和配图 | `06_文本与配图.csv` | 已实现首日文本、后续待交对白、四类评价模板、两盘内容、二盘照片、结算和存读档边界 |

`人工验收清单.md` 把需要人眼、人耳和实际操作确认的项目单列。所有未执行项均写“待人工验收”，不预填 PASS。

## 状态词义

| 状态 | 含义 |
| --- | --- |
| 已实现（程序/文本） | 代码或内置文本存在，但美术、声音或最终业务验收仍可能未完成 |
| 样例存在（非正式） | 文件可加载或被试玩使用，但没有通过 M3 正式槽位、来源许可和人工验收 |
| 正式未交付 | M3 manifest、A1/A2 配置或音频 clip 仍为空；不能用样例回填冒充 |
| 功能未实现 | 不是缺文件，而是相应程序链路尚未完成；历史表的状态须结合上方版本更新阅读 |
| 待人工验收 | 自动检查不能代替用户看画面、听声音、试握持与操作距离 |
| 本地专用 | 文件只在本机，受 `.git/info/exclude` 或 `.gitignore` 排除，干净检出不可复现 |

## 来源与许可台账

仓库内没有统一的第三方素材许可证目录。下表只记录能从工程和交件目录核对到的来源；“来源可追溯”不等同于“商用许可已核验”。正式发布前，每一项都应补上作者/供应方、许可名称、允许修改与再分发范围、获取日期和凭据文件。

| 编号 | 来源 | 工程内证据 | 许可证据现状 | 交接要求 |
| --- | --- | --- | --- | --- |
| S1 | Fengze 厨房场景与饮食模型 | `Assets/Art/FengzeFood/`、`Assets/export/`、`Assets/Resources/Art/KitchenScene.prefab`；`Docs/3D场景交付说明.md`、`Docs/程序交接_fengze街道合并_20261123.md` | 未发现随包许可文件 | 补作者、获取渠道、许可名称和可再分发证明 |
| S2 | Pan 角色与动作交件 2026-11-20 | `D:/Projects/Hi-na-meow/local-assets/received-20261120/`、`Assets/LocalImports/Received20261120/`；有 ZIP 与 SHA-256 清单 | 未发现许可文件；本地交件目录不入库 | 补书面授权与可入库范围；正式角色需重新以可跟踪资源交件 |
| S3 | KayKit Restaurant Bits | `Assets/KayKit/Packs/Bits/KayKit - Restaurant Bits (For Unity)/` | 仓库只有包路径，没有作者/许可/署名文件；作者与许可均待提供 | 补来源包版本、作者、许可与署名要求；确认脏盘和场景摆件可发布 |
| S4 | NiniUI 页面与 PSD 导出 | `Assets/NiniUI/`；`art-source.json` 记录《02_做饭时的画面底图＋嵌字》《04_平板桌面》《开始界面嵌字版》等来源名 | 原始 PSD 不在仓库，未见授权记录 | 补原稿持有者、授权范围、交付日期与署名要求 |
| S5 | 项目既有程序与试作资源 | `Assets/Scripts/`、`Assets/Resources/UI/`、程序生成的形状与材质 | 项目内生成，无第三方许可文件 | 保留代码来源；正式替换时不要改既有 GUID |
| S6 | 正式 SFX/BGM | `Assets/Audio/README.md`、`Assets/Resources/Audio/KitchenAudioConfig.asset` | 当前零个正式音频文件 | 每首/每条补来源、作者、许可、获取日期；测试 Tone 不入库 |
| S7 | Spine-Unity 运行库 | `Assets/Spine/` | 未发现许可证副本 | 由项目所有者核对 Spine 授权与发布范围 |
| S8 | 站酷快乐体 | `Assets/NiniUI/Fonts/ZCOOLKuaiLe.ttf`、`Assets/NiniUI/CookingHud/Art/ZCOOLKuaiLe.ttf` | 字体文件在仓库，未见许可文本 | 补字体许可、商用范围和署名要求 |
| S9 | 待交或当前无资源来源 | — | 没有文件、作者或许可证据 | 交件时补完整来源与许可；仅登记缺口 |

## 正式接入规则

M3 资产只认 `M3AssetRequirements.All` 与 `asset-manifest.json`。每个正式槽位至少要有同一 prefab 的 `sourcePath`、32 位小写 GUID、Resources key，并按表填写 pivot、位置、旋转、缩放、碰撞说明；`player.Cow`、`player.Siamese`、`player.Tabby`、`player.OrangeWhite` 还必须提供可解析的 `handBonePath`。角色正式视觉由 `KitchenWorld.TryReplaceFormalPlayer` 将手持锚点挂到手骨；顾客由 `TrySetFormalCustomer` 替换当前订单对应的 visual。手骨缺失时正式绑定失败，不能退回样例。

场景单位按现有 manifest 为米、Y 向上。工位位置、朝向、台面高深和接近距离以 23 条 `M3StationBinding` 为准。现有 `KitchenScene` 的 `Gameplay ·` 标记和样例尺寸只用于试玩，不能反填 manifest 并宣称正式通过。

导入新资产时保留其独立 `.meta`，不得重建或改写现有 GUID。正式 UI 页面遵守 `M3UI预制体接入.md`、`M3选猫页交付契约.md`、`M3结束页交付契约.md` 的节点、按钮动效、无 Collider、无自带 Canvas 和动态文本要求。特效遵守 `M3动作资源接入.md` 的 Animator/粒子暂停与 `ResetPresentation()` 约定。

音频素材目标目录为 `Assets/Audio/SFX/`、`Assets/Audio/BGM/`，配置真源是 `Assets/Resources/Audio/KitchenAudioConfig.asset`（GUID `50f66310aebc4062b11af1956c2cfafa`）。素材长度不推进业务：当前普通加工、洗碗、灭火各 2 秒，烘饼每阶段 5 秒、20 秒后起火；音频跟随真实模型状态。初次盘点采用的 8 秒阶段已随最新 develop 更新。

## 暂停、撤销与两盘

现有暂停事实统一来自 `PauseGate`。场景加工、锅与燃火持续声应在暂停时冻结，BGM、平板、冷冻柜和按钮声继续。多层页面只关闭一层时不能误恢复营业。当前 `M3BusinessVisualReceiver.ResetPresentation()`、`KitchenGame.ResetBusinessVisualPresentation()` 和 `PanWorkEffects` 已给出清理入口，但正式 Receiver 尚未配置到任何 prefab；样例加工粒子由 `PanWorkEffects` 驱动。交件后必须逐项实测暂停相位与结束撤销。

两盘的玩法数据已实现：`ORDER-03` 为两份饼、不同馅料、分两盘交付；先交一盘只显示部分交付，不收钱、不评价；第二盘交齐后才生成一条评价。`KitchenWorld.DrawPlatedCakes` 会在同一圆盘内并排布置两张饼，但这不等于有人测过两盘在台面、手持和交付口的空间。托盘模型、双盘托盘携带和四个角色的托物动作都没有正式交件。

## 后续交件与人工资源清单（仅登记）

以下条目供后续分批交接，不作为本轮合并或审批的立即前置条件；本轮现有试玩继续按缺件安全空配置运行。具体清单按类别列在各 CSV，汇总如下：

- 四主角正式模型由同一名资源交件人统一整理；同一骨架与四条可解析手骨路径，每个角色至少站、走、拿、放、托碗、托盘、灭火器动作。
- 王大锤正式模型和首日对话/动作；周一困、甄会烙、米吃饱三顾客的正式模型、点单/收餐/离开动作；后续街坊不在本轮扩写，等剧情定稿后再交。
- 23 个正式工位、22 个手持物、6 个饼态、6 种馅料、7 种原料外观、4 个特效和 4 个脏盘槽位；另补 PDF 单列但 M3 当前没有槽位的托盘。
- 正式开场、选猫、命名、HUD、平板五应用、设置、暂停、自由相机、结算及三档分辨率验收素材；A1/A2 正式页与四张猫预览。
- 首日成稿中没有进代码的后续对白、街坊对白、收工拍照台词；四类评价模板的最终文案确认；两盘评价照片的图片或可复现截图方案。
- 13 类 SFX 的目标音频文件；BGM 按实际交付登记，可保持零首。若有曲目，补稳定 ID、曲名、文件、排序、独立增益与来源许可。
- 项目所有者补 S1–S9 的授权凭据；这不是程序子代理可代填的材料。

完整存读档、自动评价照片、托盘携带与后续街坊剧情是功能待实现项，不上门向美术要文件来冒充完成。

## P4 本地静态核对

- 全部 CSV 可解析；`02_M3清单83项.csv` 为 83 行、83 个唯一资产 ID，与 `asset-manifest.json` 逐项一致。
- `05_音效13类.csv` 为 13 行、13 个唯一稳定 ID，与 `KitchenSfxIds.All` 一致；`05_BGM列表.csv` 只有表头，数据行 0。
- 表内 98 个 GUID 标记均能在当前 `Assets/**/*.meta` 中找到；本表引用的 83 个 M3 样例路径均实际存在。
- 以上只验证文档与现有路径，不是 Unity 编译、运行、玩家构建或正式资源验收。

## 本轮边界

P4 只写 `Docs/Resources/`。未修改 M3 manifest、计划、其他 Docs、Assets、场景、脚本或 .meta；未暂存、提交、推送；未启动 Unity；未创建或附加 worktree。
