# 固定营业HUD交接

2026-11-22，妮妮负责UI表现，瑞瑞负责主程序数据和整包联调。依据用户本轮提供的《完整游戏策划案_神奇冰箱与实操教程版》及确认：**营业条按当天接待进度，圆环按订单时间**。这一确认覆盖旧版固定营业倒计时的设想。

本轮布局补充请先读CookingHudCircleTextFixHandoff.md：圆圈内全部状态、配料数量及圈下方说明均已统一居中，新增HudStatusTextCenter.cs必须一起导入；时间和余额的数据约定保持下文所述。

## 导入、运行和场景接入

- 团队版本：Unity 2022.3.62f3c1；依赖Unity UI（com.unity.ugui 1.0.0），不需要Spine或TMP。
- 导入CookingHudUI.unitypackage，保留全部.meta。测试入口：Assets/NiniUI/CookingHud/CookingHudTest.unity，打开后Play。
- 正式接入：将Assets/NiniUI/CookingHud/CookingHud.prefab拖入已有Canvas。建议CanvasScaler采用1920×1080、Scale With Screen Size、Expand；根RectTransform保持1920×1080、居中。保留主场景原有的一个EventSystem。
- 预制体不包含Canvas、相机、背景或演示计时器，底部场景区域透明；白底来自测试场景的预览相机。不要将测试场景的白底相机、CookingHudPreview和EventSystem一起搬入主场景。
- 预览数字键0–7切换：开店前、周一困首单、甄会烙三拼、米吃饱双份、双份已交第一盘、全部交齐待收款、当日结束、奶油×2。P暂停预览订单时钟；Tab只记录预览请求，不打开真实平板。

## 文件清单

| 文件 | 用途 |
|---|---|
| CookingHud.prefab | 场景直接使用的固定HUD |
| CookingHudPage.cs | 更新文字、头像、配料、进度和点击反馈；提供请求事件 |
| CookingHudData.cs | 主程序传给HUD的数据结构与枚举 |
| HudTimerArc.cs | 订单圆环，顺时针耗尽，保留美术外框 |
| CookingHudPreview.cs、CookingHudTest.unity | 独立预览与自动检查，不接管正式游戏 |
| Art/ | PSD导出的底框、按钮、贴纸、五种食材图标、三位已明确对应的顾客头像、站酷快乐体 |
| art-source.json | 素材来源和缺件记录 |
| 交接ZIP中的可选主程序桥接/CookingHudKitchenBridge.cs及.meta | 对当前develop公开接口的适配参考；依赖MeowKitchen，刻意不放进独立unitypackage |
| Assets/Editor/NiniCookingHudBuild.cs（本地工程） | 重建测试页和导出包的编辑器工具，不是运行时依赖 |

## 数据接入约定

正式运行由瑞瑞在主程序状态改变后或每帧调用CookingHudPage.Apply(snapshot)。HUD没有另起一份正式营业计时器，也不修改订单、余额、库存和结算。AdvancePreviewClock只供预览使用，正式场景不可再调用它，避免重复计时。

| snapshot字段 | 需要主程序提供的实际值 |
|---|---|
| day、clockText | day读取实际营业日。用户2026-11-22最新补充：左上时钟跟现实同步，HUD使用运行电脑的DateTime.Now、HH:mm，每分钟刷新，打开时校准；游戏暂停仍走现实时间。clockText只为兼容旧调用保留，不再影响显示。营业日不会随电脑日历自动跨日 |
| completedCustomers、totalCustomers | 当天已完成接待数与当天实际客数。进度=完成数/实际客数，平滑过渡。界面不显示总客数，不提前列出后续顾客。0客时为0 |
| balance | 实际小鱼干余额；消费、收入都读同一份余额，不在HUD估算 |
| customerName、customerId、visitCount、orderId | 当前已接订单的顾客名、头像映射键、实际到访次数和订单ID。visitCount默认1仅为字段默认值，正式场景必须提供真实次数 |
| phase | None/Finished隐藏订单；Waiting等待；Partial只交齐部分；AwaitPayment全部交齐待收款 |
| waitLimit、elapsedWait | 当前订单阈值秒数、从正式确认接单开始累计的有效等候秒数 |
| paused | 主程序统一暂停状态，仅用于显示“已暂停”；实际冻结由主程序负责 |
| plates | 最多两盘；每盘最多三种不同馅料，重复加料用count，不额外占格。每盘有独立delivered标记 |
| phoneAvailable、photoAvailable | 是否可点击，取真实输入/模态层权限 |

HudIngredient顺序为Potato、Ham、Floss、Strawberry、Cream、Chocolate。例如双份奶油传HudNeed(Cream,2)，不是用两盘代替同一份中的双倍奶油。每一份独立一行，已交盘保留“已交付”，尚未交齐继续计时。超过支持容量的玩法必须先扩展布局，不能直接截断正式订单。

首日等待阈值180/240/300秒来自最新策划；后续建议单馅180秒、两三馅225秒、双份300秒，正式数值从订单配置传入，不由UI按配料数重算。圆环剩余比率=clamp(1-elapsedWait/waitLimit)。恰好等于阈值不判久等，只有elapsedWait>waitLimit显示“久等”；圆环耗尽仍保留订单，不能自动失败、清单或赶走顾客。本轮没有擅定中间“紧张”区间，因此未超时统一显示“宽裕”。

暂停、平板、相机、冷冻柜和模态对白冻结有效等候时间；可操作的实操教学照常计时。全部交齐时停止等待，待收款阶段保留当前订单。部分交付不能标记整单完成。进度条是否在付款完成时计入接待完成，由主程序统一事实源决定，HUD只显示传入的completedCustomers。

## 按钮和程序责任

| 交互 | UI已完成 | 瑞瑞接入 |
|---|---|---|
| 手机按钮 | 点击发送onPhoneRequested，0.24秒放大到约1.06倍并归位；防重复点击 | 打开/关闭现有平板并立即更新统一暂停和鼠标状态 |
| Tab | 正式HUD不新增键盘监听 | 沿用KitchenGame已有Tab入口，避免一次按键开关两次 |
| 拍照按钮 | 点击发送onPhotoRequested，同样的点击反馈 | 进入真正相机模式、立即暂停、限制镜头、快门和隐藏UI、保存成功路径/失败重试、Esc退出 |
| 小鱼干右侧加号 | 保留原稿图形 | 本轮未授权充值/获取页，不绑定任何扣款或奖励 |

两个请求均在点击当帧发送，不能等缩放动画结束才暂停。动画采用不受Time.timeScale影响的时间。页面关闭时终止动画、重置缩放，不补发请求。

当前基线没有可供按钮直接调用的正式拍照模式入口；私人截图辅助方法不是拍照玩法。本包完成的是拍照入口、反馈和事件，不代表相机玩法已实现。

## 可选桥接的使用边界

将ZIP内CookingHudKitchenBridge.cs及.meta放入现有MeowKitchen工程，挂到单独物体并指定game/page。其手机事件调用现有tablet.Toggle()+RefreshCursor()；仅在此桥接里绑定一次，不能又在Inspector把同一事件绑定第二次。拍照事件再由瑞瑞绑定真实相机模式。

桥接目前读取balance、waitingTime、waitSeconds、cakes、served、book.index等已有公开字段，已在本地游戏工程编译验证。基线的双份仍按整单served处理，不能提供新策划的逐盘交付事实；当前也没有真实跨日、到访次数和正式订单确认事件。瑞瑞升级主程序后应统一生成snapshot，补齐逐盘delivered、正式接单状态、实际日期/时钟、到访次数和真实当天进度，再替换此临时适配。不要让HUD去修改主程序或伪造这些状态。

旧版HudView的重叠订单、时钟、余额显示，需要瑞瑞在主场景接入时关掉相应旧区域。本轮未直接改共享场景和HudView，避免影响主程序窗口。

## 美术和缺件

固定框、角落布局按1920×1080原稿位置提取。三馅和双盘会在订单框内按独立格/行展开。营业条由原稿部分填充层拆成完整底槽与完整条纹，动态裁切时外框始终保留。手机、拍照裁去了图层右侧游离笔迹；按钮文字用用户给的站酷快乐体。

六种食材PNG现已齐全：土豆丝、火腿肠、肉松、草莓酱、奶油、巧克力。用户2026-11-22补交的《土豆丝.png》已接到Art/Potato.png及ingredientSprites[Potato]，替换先前文字占位。只裁去透明边距，保留原画比例；左侧图标区和整张长条框中心的“×1/×2”位置保持最新居中版。导入为Sprite、单图、关闭NPOT缩放和mipmap。缺图文字回退仍保留供异常情况使用。

已使用《角色设计/正方形头像》中明确命名的周一困、甄会烙、米吃饱。customerIds与customerSprites对应为monday→Monday.png、zhen→Zhen.png、mi→Mi.png（区分大小写，键均小写）。**策划中的花婶、阿栗、方老师缺少明确对应关系**，已询问用户；补交头像或确认现有文件映射后，成对扩展这两个数组。未知ID隐藏头像，不沿用上一位顾客的图。建议透明或完整方形PNG，至少256×256。

原稿示意的甄会烙头像与顾客命名不一致，本次采用美术目录中明确标为“甄会烙头像”的文件。后续如用户指定新的头像，以用户确认替换。

## 验证与交付状态

截图、日志、独立预览和检查JSON均保留在工程外D:/CodexProjects/outputs/nini-hud-ui，不纳入git或交接ZIP。独立包只包含HUD，交接ZIP另带文本清单和可选主程序适配。

本地工作分支feature/nini-ui-fish-first-page，独立工程D:/CodexProjects/meow-ui-nini。未修改共享场景、主程序订单/库存/结算；已有M3编辑器修改保留原样。本轮未暂存、提交或推送，main继续冻结。此交付供本地视觉验收和瑞瑞接入，不能把演示检查当成完整游戏业务联调通过。

2026-11-22本地验证：统一Unity编译和Windows构建通过；最终独立预览31项自动检查通过、0失败，覆盖三组首单阈值、模型时间驱动、暂停冻结、双盘和部分交付、交齐停表、余额、重复份数、头像匹配、缺图回退、严格超时边界、超时保留订单、两个按钮当帧请求/防连点/暂停下放大与归位。最终unitypackage再次导入独立Unity 2022.3.62f3c1 UI工程，预制体、字体、静态切图、两个按钮及测试场景加载通过，没有Missing Script。

本机人工视觉复核通过：checks/scenario-2.png（三拼与土豆丝文字）、scenario-3.png（双盘）、scenario-5.png（待收款）、timer-half.png（半环）、timer-late.png（久等保留单），以及hud-1920x1080.png、hud-1440x900.png、hud-1280x720.png；原稿固定框位置和角落布局未见挤压。图片只保留在上述工程外outputs。用户本人视觉验收、真实鼠标操作和瑞瑞整包联调仍待完成。
