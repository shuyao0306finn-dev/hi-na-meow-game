# M3 UI 预制体与动画接入

2026-11-20；Unity 2022.3.62f3c1 中国版。可编辑资源已经随 `feature_m3_d1_d2_d3_interfaces` 提交，打开工程即可改，不需要先运行生成器。

| 资源 | 路径 | 已配置内容 |
|---|---|---|
| 选猫页 Prefab | `Assets/M3/SelectionPage/A1SelectionPageTemplate.prefab` | 四卡、姓名/店名/状态文字、确认/退出；根与四个 Selected 节点的 Animator；六个按钮 Animator |
| 结束页 Prefab | `Assets/M3A2/EndShiftPage_TEMPLATE.prefab` | AwaitPanel / EndOptionsPanel、动态文字、四按钮；根与两态面板的 Animator |
| 页面 Controller | `Assets/M3/UI/Animation/PageEnter.controller` | Enter → Visible；淡入、轻微缩放，0.24 秒后稳定显示 |
| 页面 Clip | `Assets/M3/UI/Animation/PageEnter.anim`、`PageVisible.anim` | 仅 CanvasGroup.alpha 与自身缩放 |
| 选中态 Controller / Clip | `Assets/M3/UI/Animation/SelectedPulse.controller`、`SelectedPulse.anim` | 0.9 秒循环呼吸；仅选中标记显隐后播放 |
| 共享按钮 Prefab / Controller / Clips | `Assets/Resources/UI/Button.prefab`、`ButtonAnim.controller`、`Anim/Button*.anim` | 现有 Normal / Highlighted / Pressed / Selected / Disabled 五态，保持已有 GUID |
| 独立预览场景 | `Assets/Scenes/M3UiPreview.unity` | Play 后切换选猫、未收款、已收款与重播动效；不依赖正式美术齐件 |

菜单 `Meow Kitchen/M3 接入/UI 预制体` 可打开两页骨架或独立预览场景。实际 prefab、Controller 和 Clip 均在 Project 中可直接编辑；Animator 组件已挂在 prefab 上，Clip 不发业务动画事件。生成菜单只补缺失资源，已有文件原样保留；修改后的素材不会因重新运行菜单被重置。

## 给 UI 同事的操作

1. 从 interface 分支建立资源分支；若从 develop 开始，先纳入本轮 UI 资源提交。原 develop 的接口合并不含本轮新资产。
2. 在 Prefab Mode 中打开对应 prefab，替换装饰、贴图、字体、按钮样式和动画曲线；不要改契约节点名称/组件。选猫四张真实 Sprite 的运行时映射仍从 `selection-assets.json` 读取。
3. 在独立预览场景点 Play。底部工具条用于切换三种状态和重播；预览按钮只做本地显示反馈，不执行开局、收款、评价、重开或退出业务。预览使用系统中文字体，正式运行仍由原视图注入字体。
4. 页面、面板和选中态 Animator 均为 `UnscaledTime`、`AlwaysAnimate`，不受营业暂停冻结。根动画只写自身 alpha/scale，按钮继续使用共享五个触发名。不得动画化 `interactable`、`blocksRaycasts`、`raycastTarget`，不通过 AnimationEvent 发业务命令。
5. A2 的 AwaitPanel 保持不接收射线；两态显隐由 `EndShiftView` 控制。无需给 controller 添加业务状态参数；启用面板时自动重播 Enter。动画不要绑定父 Canvas 或其他页面。
6. 按 A1/A2 交付契约复制到 Resources 正式候选路径，再填写映射。A1 候选须移除 `__M3_A1_TEMPLATE_ONLY__` 标记；两页保留运行时动态文本节点。资源自检与实际资源完成后，再由负责人显式设置交付标记。

这些是供换图和调动效的程序骨架。正式美术与真人/视觉验收继续按原判据完成，生产 JSON 的 delivered / formalPageDelivered 保持原状态。

## 程序验证与复跑

批处理 `-executeMethod M3UiScaffoldAssets.RunChecks` 检查真实 prefab/controller/clip 引用、字体、按钮回调、动效属性、姓名区域与卡片间距，以及重复生成保留资源/GUID。`M3UiScaffoldAssets.BuildWindowsPreview` 配合 `-evidence-dir` 在工程外构建独立 Windows 预览包。

预览程序参数 `-ui-scaffold-smoke -evidence-dir <工程外目录>` 在 `Time.timeScale=0` 时验证入场、选中呼吸、按钮高亮、两态切换和重新打开。它只验证资源预览；没有注入正式交付状态，也不替代业务流程与真人验收。截图及可执行文件留在本机 `outputs/M3-ui-scaffold/`，不进 Git。

2026-11-20 实跑：资产检查 14 PASS / 0 FAIL、D1/D2/D3 接口回归 45 PASS / 0 FAIL；Windows 预览包构建成功，同包图形与 headless 检查各 10 PASS / 0 FAIL、exit 0。已检查本机 `player-graphics-final/selection-1440x900.png`、`end-await-1440x900.png`、`end-options-1440x900.png`：文字可读、默认布局未见重叠，修正了姓名区与卡片相交的问题。这是程序骨架的 1440×900 预览检查，正式三档 UI 与美术判定仍未执行。
