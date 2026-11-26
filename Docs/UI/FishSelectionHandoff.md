# 大鱼选猫起名页 UI 交接

2026-11-22，妮妮负责表现接入，瑞瑞负责业务与整包联调。

> 2026-11-23 用户更新：玩家第三张卡改为橘白猫，使用用户提供的饼干头像。新增原头像 Texture2D 与独立角色名字段，第三张 Spine 卡面去除旧烘焙身份，材料绑定新卡面，原动画 JSON/atlas/高亮/按压/勾选保持。FishCatChoice 的索引2为 OrangeWhite；粉红猫仅作为顾客甄会烙的身份，不属于玩家卡。以下为原始交接记录。


## 基线与入口

- 独立工程：D:/CodexProjects/meow-ui-nini；UI 分支 feature/nini-ui-fish-first-page。
- develop 基线：55cc9ca02d825f3bfbfd83f1f60673cc10aa5305。
- 素材来源：fish 的 5d1721d8e8a62a7842e7079e62ee40275866d305，按原 GUID 引入 Assets/ui 与 Assets/Spine；没有合入 fish 的共享场景修改。
- Unity 2022.3.62f3c1，Spine Unity package.json 为4.3.121，骨骼 JSON 导出版本4.3.26。
- 场景：Assets/NiniUI/FishSelectionTest.unity。
- 页面：Assets/NiniUI/FishSelectionPage.prefab；根没有额外 Canvas，独立测试场景提供 Canvas/Scaler/EventSystem。
- Editor 菜单：Meow Kitchen/妮妮UI/生成并打开选猫测试页。生成器会重建本专用测试场景及页面，使用前先保存其他场景。
- 构建入口 NiniFishUiBuild.Build；OpenAndPlay 可打开本测试场景并进入 Play。
- UI 构建使用专用场景列表，不写入 EditorBuildSettings。

## 本轮用户明确修正

以用户提供的1920×1080整页效果图为排版依据：四卡在左侧两行两列；右侧两个可编辑名字；右下开张按钮。卡片以大鱼画的奶牛猫、狸花猫、粉红猫、暹罗猫为准，业务角色 ID 交给瑞瑞对齐。

输入框初始留空，图中的“霸气豪喵”作为示例文字处理。空白/纯空格姓名使开张按钮不可执行。暂用12字符上限，属于待主程序统一的测试参数。字体使用用户交付的站酷快乐体，路径 Assets/NiniUI/Fonts/ZCOOLKuaiLe.ttf。

用户同意暂用Unity图形补出右上角选择勾，FishSelectionMark为可替换部件。2026-11-22按P2纠正：选中表现由FishCard.shader在原手绘轮廓上进行橙边、浅黄底变色，保留原卡片文字与头像；Spine继续负责鼠标动态。标记位于每张卡最上层，不参与射线遮挡。

粉红猫原PNG为479×339，其余卡片为415×341或411×339，不能共用原来的415×341图集页面映射。实际页面改用Assets/NiniUI/Normalized/Card0～3_SkeletonData.asset，各自使用正确PNG尺寸与411×337内容区域。四张PNG导入设置NPOT=None，防止导入时缩放破坏图集像素映射；保留原GUID和图片像素文件。原目录导出文件仍留作来源。

## 素材核对

Assets/ui/source 中实际内容：

- 01_选猫和起名画布_0004_图层组1.png：1697×949的页面底板。
- 选猫和起名-嵌字(1)_0022_别担心!...png：703×44，实际已含标题与上方提示，不能再次重复绘制标题。
- inout.png：651×369，名字输入区的两个空框与底板。
- PS _ 形象和名字都不会影响游戏体验和玩法，请老板放心!.png：595×372，实际含右侧两个字段标签、改名提示和PS，须整组按透明画布位置使用。
- cow.png：单张奶牛猫内容图，当前整卡由Spine贴图提供，不叠加它。

本页使用的 SkeletonDataAsset：

| 展示顺序 | 资源 | 动画 |
|---|---|---|
| 0 奶牛猫 | Assets/ui/animation/cat1/cat_SkeletonData.asset | highlighted / pressed / selected |
| 1 狸花猫 | Assets/ui/animation/cat2/cat_SkeletonData 1.asset | highlighted / pressed / selected |
| 2 粉红猫 | Assets/ui/animation/cat3/cat_SkeletonData 3.asset | highlighted / pressed / selected |
| 3 暹罗猫 | Assets/ui/animation/cat4/cat_SkeletonData 2.asset | highlighted / pressed / selected |
| 开张 | Assets/ui/animation/start/start_SkeletonData.asset | highlighted / pressed / selected，以及交付的别名 |

四卡有共享JSON与atlas引用，不能只拷cat2/3/4的PNG就当成独立完整导出。随工程保留源目录与meta。首轮导入发现重复旧导出 Assets/ui/animation/cat.atlas.txt、cat.atlas 1.txt 都声明cat.png，但该目录中仅有cat0.png，对应旧自动材质曾报“Material is missing texture: cat_Material”。本页实际选用的四卡材质分别指向各自目录cat.png，运行时可加载。未擅自重命名cat0.png或覆盖原图集。

如要整理源交付，请大鱼按每个骨骼一个文件夹重新导出：同名JSON或.skel.bytes、.atlas.txt、图集声明的所有PNG；不要把Spine工程源文件代替运行时导出。缺失勾选符号已按用户授权用Unity部件补齐。

## 接口与边界

| UI操作 | 妮妮负责 | 瑞瑞接入 |
|---|---|---|
| 点击四张卡之一 | pressed反馈、selected保持、唯一勾选标记；SelectionChanged(index) | 将0奶牛/1狸花/2粉红/3暹罗对到最终角色ID。不可强行映射成旧OrangeWhite |
| 输入老板名 | InputField，站酷快乐体，编辑与空白检查 | 最终命名限制、存档、设置页后续改名 |
| 输入店铺名 | InputField，固定“的蛋烘糕店”后缀；输入仅保存自定义部分 | 模型档案与店铺显示名组合，避免后缀重复 |
| 点击“就这样，开张！” | 播放pressed，等待结束后发StartRequested(index,playerName,shopName)，过程防重入 | 收到请求后验证业务条件、保存、角色实例与主场景切换，失败时保留页面并显示反馈 |

页面不直接调用KitchenGame、不改营业日、不改订单、库存、结算，不恢复已取消的旧搭档机制。UI测试中开张后页面保留，以便反复检查；正式页面何时关闭由瑞瑞的适配层决定。原M3角色契约与delivered/formalPageDelivered标记均未更改。正式接入前要对齐新的四猫ID、输入与页面契约，不直接把测试prefab当旧M3契约已通过。

## 本地验证与复跑

- NiniFishUiBuild.Build 在统一Unity版本下生成页面、场景并构建Windows独立预览。
- 预览程序加 -fish-ui-smoke -evidence-dir <工程外目录>，检查四卡所需动画、选择与勾的互斥、空白姓名禁用、有效姓名启用、暂停时间下点击动效结束、同一播放过程只发出一次开张请求，并截取1440×900、1920×1080、1280×720画面。
- 这些是程序驱动的事件/状态检查，不代替用户鼠标、中文输入法与主游戏业务验收。动态UI使用UnscaledTime，timeScale=0仍可完成动效。
- 截图仅保留在本机工程外 outputs/nini-fish-ui/checks，不入Git。代码、素材、页面、场景和本说明为拟交接内容。

2026-11-22首轮36项事件检查曾通过，但视觉结论被负责人截图纠正：粉红猫卡宽度不对，实际打开页面没有显示勾。该结果不作为最终视觉验收。现已新增逐卡选中截图，修正图集映射、材质选中效果和标记层级，再次构建与回归后以grid-fix目录为本轮证据。主程序角色ID与正式场景联调仍未执行。ProjectSettings、Packages、Assets/Scenes及原业务脚本相对develop基线未修改，暂存区为空。

## 合并流程

本轮保持未暂存、未提交、未推送。先由负责人确认本地页面效果，再按仓库AGENTS.md逐次取得提交及推送授权，最后向develop发起合并请求。main保持冻结。不得用本页测试通过代替整包联调通过。

## P2对齐修正实测

本轮重新编译与Windows构建成功，36项状态检查通过，逐张检查grid-fix/selected-card-0～3.png。1920×1080截图中，上排与下排左列在Y500/Y860处的边线像素范围均为X187～195和X587～590；右列左边线均为X615～623，右边线仅有手绘线条约1像素的起伏。粉红猫额外透明画布不再使边框变窄。所有卡片的整体放大／剪切变换被固定，避免原hover动画停留在放大状态破坏网格。勾为每卡独立的Selected子节点，置于内容上方。

本机可通过Library/nini-ui-preview.request发出一次性打开测试页并进入Play的请求；Editor辅助脚本只消费此文件，不影响正式游戏与构建。该本机请求文件不入Git。Editor截图及36项结果继续只保留工程外。

编辑器勾选修复：Selected节点显式添加CanvasRenderer，FishSelectionMark也声明RequireComponent，避免仅有选中状态却没有实际绘图组件。最终Editor已重新进入Play，editor-live-result.json记录revision=grid-fix-v2、selected=0、markVertices=34；已检查editor-live.png，默认奶牛猫右上角勾选可见，四张卡边框对齐。最终Windows回归36 PASS / 0 FAIL，尚未提交、推送或宣称负责人已验收。
