# M3 UI 预制体与动画接入

2026-11-21；Unity 2022.3.62f3c1 中国版。已有选猫页与结束页资源可直接编辑；本轮新增开始主界面、设置页和平板页模板也已放入同一 feature 分支，打开工程即可改，不需要先运行生成器。

| 资源 | 路径 | 已配置内容 |
|---|---|---|
| 选猫页 Prefab | `Assets/M3/SelectionPage/A1SelectionPageTemplate.prefab` | 四卡、姓名/店名/状态文字、确认/退出；根与四个 Selected 节点的 Animator；六个按钮 Animator |
| 结束页 Prefab | `Assets/M3A2/EndShiftPage_TEMPLATE.prefab` | AwaitPanel / EndOptionsPanel、动态文字、四按钮；根与两态面板的 Animator |
| 页面 Controller | `Assets/M3/UI/Animation/PageEnter.controller` | Enter → Visible；淡入、轻微缩放，0.24 秒后稳定显示 |
| 页面 Clip | `Assets/M3/UI/Animation/PageEnter.anim`、`PageVisible.anim` | 仅 CanvasGroup.alpha 与自身缩放 |
| 选中态 Controller / Clip | `Assets/M3/UI/Animation/SelectedPulse.controller`、`SelectedPulse.anim` | 0.9 秒循环呼吸；仅选中标记显隐后播放 |
| 共享按钮 Prefab / Controller / Clips | `Assets/Resources/UI/Button.prefab`、`ButtonAnim.controller`、`Anim/Button*.anim` | 现有 Normal / Highlighted / Pressed / Selected / Disabled 五态，保持已有 GUID |
| 独立预览场景 | `Assets/Scenes/M3UiPreview.unity` | Play 后切换选猫、未收款、已收款与重播动效；不依赖正式美术齐件 |
| 主菜单／设置／平板预览场景 | `Assets/Scenes/M3UiScreensPreview.unity` | 三页独立本地预览；主菜单、设置与平板五软件之间切换；开关与音量反馈不写存档 |
| 开始主界面模板 | `Assets/M3/UI/MainMenu/MainMenuPage_TEMPLATE.prefab` | 标题、背景、开始/设置/退出按钮；按钮沿用共享五态动画，无业务回调 |
| 设置页模板 | `Assets/M3/UI/Settings/SettingsPage_TEMPLATE.prefab` | 店灯开关、BGM 开关、音量显示条与静音／±10／最大四按钮、返回；保留运行时语义节点 |
| 游戏内平板模板 | `Assets/M3/UI/Tablet/TabletPage_TEMPLATE.prefab` | 从正式 Tablet 复制层级和按钮引用，加入页面入场动画；原正式 prefab 不变 |
| 三页专属动画 | `Assets/M3/UI/Animation/MainMenuEnter.controller`、`SettingsPage.controller`、`SettingsPanel.controller`、`TabletPageEnter.controller` | 入场淡入与轻微缩放；按页另有对应 Animation Clip |

2026-11-21 新增三页均为接入模板，不含持久化业务按钮回调，也没有替换 `Assets/Resources/UI/Intro.prefab`、`Pause.prefab` 或 `Tablet.prefab`。主界面根节点需放在项目现有 Overlay Canvas 下；设置页模板可供主菜单设置入口换图，游戏内设置软件仍保留在平板模板原有层级中。三页按 1440×900 uGUI 设计空间制作，接入时保留脚本查找所依赖的节点名与组件。Unity 导入后将模板根名称设为对应文件名；平板的运行时查找依赖 `Frame/...` 等相对路径，不依赖模板根名称。

Unity 菜单入口位于 `Meow Kitchen/M3 接入/UI 预制体`：开始主界面骨架、设置页骨架、平板页面骨架。批处理校验分别调用 `M3MainMenuUiScaffold.GenerateAndValidate`、`M3SettingsUiScaffold.RunChecksAndExit`、`M3TabletUiScaffold.RunChecksAndExit`；请顺序运行，避免同一工程的 Unity AssetDatabase 并发写入。主菜单设置入口、设置开关/音量和退出按钮的业务绑定由运行时接入负责。

本轮提供的三张参考图在当前环境给出的桌面路径不可读取，因此版式先遵循项目已有 uGUI 规范与节点合同；图像资源接入时再按参考图调整视觉，不把当前占位样式视为最终美术验收。

菜单 `Meow Kitchen/M3 接入/UI 预制体` 可打开已有两页骨架和本轮三页模板；实际 prefab、Controller 和 Clip 均在 Project 中可直接编辑。Animator 组件已挂在 prefab 上，Clip 不发业务动画事件。生成菜单只补缺失资源，已有文件原样保留；修改后的素材不会因重新运行菜单被重置。

## 给 UI 同事的操作

1. 本轮模板当前位于 `feature_m3_ui_screens_scaffold`；资源分支从该分支创建，或在本轮改动提交并合入目标分支后再开始。已有 develop 接口合并不含这些新模板。
2. 在 Prefab Mode 中打开对应 prefab，替换装饰、贴图、字体、按钮样式和动画曲线；不要改契约节点名称/组件。选猫四张真实 Sprite 的运行时映射仍从 `selection-assets.json` 读取。
3. 选猫页与结束页使用 `M3UiPreview`；本轮三页使用 `M3UiScreensPreview`，菜单入口为 `Meow Kitchen/M3 接入/UI 预制体/打开主菜单设置平板预览`。点 Play 后通过底部工具条切页、重播动效；主菜单开始按钮进入平板预览，设置入口打开设置，平板五软件可切换。预览在内存中演示店灯、BGM 和音量反馈，不运行营业模型或写存档。预览使用系统中文字体，正式运行仍由原视图注入字体。
4. 页面、面板和选中态 Animator 均为 `UnscaledTime`、`AlwaysAnimate`，不受营业暂停冻结。根动画只写自身 alpha/scale，按钮继续使用共享五个触发名。不得动画化 `interactable`、`blocksRaycasts`、`raycastTarget`，不通过 AnimationEvent 发业务命令。
5. A2 的 AwaitPanel 保持不接收射线；两态显隐由 `EndShiftView` 控制。无需给 controller 添加业务状态参数；启用面板时自动重播 Enter。动画不要绑定父 Canvas 或其他页面。
6. 按 A1/A2 交付契约复制到 Resources 正式候选路径，再填写映射。A1 候选须移除 `__M3_A1_TEMPLATE_ONLY__` 标记；两页保留运行时动态文本节点。资源自检与实际资源完成后，再由负责人显式设置交付标记。
7. 本轮三个模板的页面与按钮 Animator 均已设为 `UnscaledTime`。共享按钮源文件保持原样，通过模板实例覆盖设置；在平板冻结营业时钟时仍能播放按钮反馈。页面动画只写自身 alpha／scale，无 AnimationEvent。生成菜单仅补缺失资源；修改过的 Prefab、Controller、Clip 和 GUID 保留。

这些是供换图和调动效的程序骨架。正式美术与真人/视觉验收继续按原判据完成，生产 JSON 的 delivered / formalPageDelivered 保持原状态。

## 程序验证与复跑

本轮三页：批处理 `-executeMethod M3UiScreensChecks.Run -evidence-dir <工程外目录>` 检查实际导入、三页节点契约、Missing Script、字体、按钮触发参数、暂停动效配置、纯表现曲线、重复生成保留改动／GUID，以及生产 Resources 保持不变。`M3UiScreensPreviewAssets.BuildWindowsPreview` 以同一参数在工程外构建 `Windows/M3UiScreensPreview.exe`。

三页预览包参数为 `-ui-screens-smoke -evidence-dir <工程外目录>`；自动验证在 `Time.timeScale=0` 下运行。截图与可执行文件放在本机 `D:/Projects/Hi-na-meow/outputs/M3-ui-screens/`，不进入 Git。该场景仅演示模板，正式游戏仍由既有视图与业务接口接入。

2026-11-21 本轮实跑：`assets/ui-screens-checks.csv` 为 **45 PASS / 0 FAIL**；D1/D2/D3 接口回归 **45 PASS / 0 FAIL**；Windows 构建成功，同包图形与无图形预览各 **26 PASS / 0 FAIL、exit 0**。预览覆盖三页暂停入场、共享按钮五态、设置开关与音量、设置返回、平板五软件切换／重开、平板设置反馈和返回桌面。自动检查通过调用预览回调驱动，不代替真人鼠标试玩。

本机逐张检查 `player-graphics/m3-main-1440x900.png`、`m3-settings-1440x900.png`、`m3-tablet-desktop-1440x900.png` 及 `m3-tablet-{settings,reviews,unlocks,supply,ranking}-1440x900.png`，八张均为 **PASS（程序模板 1440×900 布局）**：中文可读，未见文字截断或重叠，返回与页面状态清楚。已修正首版平板按钮文字对比度，以及设置页恢复中间音量后截取到旧置灰动画的问题。`player-graphics/all-pages.png` 为上述截图的本机拼图。正式参考图对齐、美术交付、三档分辨率和真人验收尚未执行。

接手时主界面校验器将导入后的文件根名称、持久 Prefab 的 Animator 参数表误判为故障；现已按导入文件名与 `AnimatorController.parameters` 校验。接手时平板模板无法由 Unity 加载，已备份到工程外并由 Unity 重新生成。三页原 GUID 均保留。新的独立预览只绑定模板副本；生产 Resources／ProjectSettings／Packages 共 67 个文件保持不变，接手时已有 150 个 GUID 保留。

批处理 `-executeMethod M3UiScaffoldAssets.RunChecks` 检查真实 prefab/controller/clip 引用、字体、按钮回调、动效属性、姓名区域与卡片间距，以及重复生成保留资源/GUID。`M3UiScaffoldAssets.BuildWindowsPreview` 配合 `-evidence-dir` 在工程外构建独立 Windows 预览包。

预览程序参数 `-ui-scaffold-smoke -evidence-dir <工程外目录>` 在 `Time.timeScale=0` 时验证入场、选中呼吸、按钮高亮、两态切换和重新打开。它只验证资源预览；没有注入正式交付状态，也不替代业务流程与真人验收。截图及可执行文件留在本机 `outputs/M3-ui-scaffold/`，不进 Git。

2026-11-20 实跑：资产检查 14 PASS / 0 FAIL、D1/D2/D3 接口回归 45 PASS / 0 FAIL；Windows 预览包构建成功，同包图形与 headless 检查各 10 PASS / 0 FAIL、exit 0。已检查本机 `player-graphics-final/selection-1440x900.png`、`end-await-1440x900.png`、`end-options-1440x900.png`：文字可读、默认布局未见重叠，修正了姓名区与卡片相交的问题。这是程序骨架的 1440×900 预览检查，正式三档 UI 与美术判定仍未执行。
