# 平板桌面UI交接清单

2026-11-22，妮妮负责桌面UI，瑞瑞负责业务数据、真实相机/相册及主场景联调。画稿来源为本轮用户交付的两份《04_平板桌面》PSD和P1效果图，源文件保持不变。**用户本轮确认：今日进账目标暂定每天500，可后续更改。**

## 导入和查看

1. 团队版本Unity 2022.3.62f3c1，依赖Unity UI（UGUI 1.0.0）。本桌面不依赖Spine或TMP。
2. 导入TabletDesktopUI.unitypackage，保留.meta。独立入口Assets/NiniUI/TabletDesktop/TabletDesktopTest.unity，Play即可看桌面、动态数据及八个控件的缩放。该独立场景只发送入口事件，不包含主程序的五个应用。
3. 接现有MeowKitchen程序时，再导入TabletDesktopProgramAdapter.unitypackage。它依赖已有TabletState、TabletView、ReviewStore等主程序代码，不要单独导入一个没有主程序的空工程。
4. 对应真实程序的本地测试入口：Assets/NiniUI/Integration/TabletDesktopLogicTest.unity。它使用当前游戏的真实五个应用UI和评价账本，可点击进入/返回；相机和相册记录入口请求。该测试不启动厨房或写玩家设置。不要把测试用模型、PhoneEntry、预览控制器复制进正式场景。

预览操作：Tab开关平板；Esc在应用内回桌面、桌面再关闭。仅在逻辑测试场景中，R增加一条测试评价，I增加100测试进账，N进入下一测试营业日并将测试进账归零。上述示例进账130和测试评价不代表真实存档数据。

## 资产清单

| 文件 | 用途 |
|---|---|
| Assets/NiniUI/TabletDesktop/TabletDesktop.prefab | 可直接放进Canvas的桌面，不自带Canvas、相机、EventSystem |
| TabletDesktopPage.cs | 显示数据、电脑实时钟、八个按钮的缩放和导航事件 |
| TabletDesktopData.cs | snapshot、动作枚举和UnityEvent接口 |
| TabletGlyphCenter.cs | 按实际渲染字形居中，用于时钟、进账数和红点数字 |
| TabletDesktopPreview.cs、TabletDesktopTest.unity | 独立表现预览和自动检查 |
| Art/ | 手绘底框、五个应用、返回、相机/相册、提示框、进账框和条纹、猫、静态嵌字、站酷快乐体 |
| art-source.json | 来源、1920×1080基准、目标500及暂定状态 |
| Assets/NiniUI/Integration/TabletDesktopKitchenBridge.cs | 桌面接现有程序的可选桥接 |
| TabletDesktopLogicPreview.cs、TabletDesktopLogicTest.unity | 本地真实程序UI测试，正式游戏不挂预览控制器 |
| Assets/Editor/NiniTabletDesktopBuild.cs（本地工程） | 重建、导出及构建工具，不是导入包依赖 |

五个应用按钮按原稿坐标和比例提取；标签保留原有嵌字。相机和相册从底座中分离，可以各自放大，底座不会重复显示旧图标。原稿底部提示保留，按P1使用整条棕色底。整体1920×1080居中，原稿中看起来黑的透明边界不硬画为黑色背景。独立测试先用白底相机，正式场景由已有场景背景承接。

## 主场景接入

- 将TabletDesktop.prefab实例放入已有Overlay Canvas；推荐独立UI基准1920×1080、Expand。
- 现有程序Canvas基准是1440×900时，不改公共CanvasScaler：桥接会将这个1920×1080桌面按实际Canvas空间等比缩放。不要同时手动再缩放一层。
- 将TabletDesktopKitchenBridge挂在始终激活的独立控制物体上，指定game、page、existingPrograms（通常为game.tabletView）。不能挂在会被自己隐藏的桌面根上。
- 桥接观察game.tablet.IsOpen和Current。只有平板已打开且处于Desktop时显示新桌面；同时临时隐藏旧桌面所在Frame和Scrim。进入应用后显示原有TabletView，不叠两层桌面；关闭平板后隐藏桌面。
- 保留现有五个应用页面及其业务逻辑。本轮未重画应用内容页，旧内容页仍是现有程序UI，等收到对应稿后再替换。

## 手机、Tab、返回和暂停

现有KitchenGame.Update已经监听Tab，**正式桥接不再监听Tab/Esc**。平板整体仍以TabletState作为暂停来源，不新增Time.timeScale或第二个暂停开关。

主HUD“手机TAB”的点击只保留一个开关处理者：如果已经通过CookingHudKitchenBridge调用了tablet.Toggle()+RefreshCursor()，继续沿用，新的平板桥接观察状态就会显示；不要再把同一次事件额外绑到新桥接，否则会开关两次。如果HUD尚未接线，可将它的手机事件只绑定到TabletDesktopKitchenBridge.OpenFromPhone。

左上返回按钮发Back，桌面中关闭平板；应用内返回仍沿用现有TabletView/TabletState.Back。Tab在任何应用层直接关闭；Esc按既有逐层返回。真正进入平板的暂停在HUD点击或Tab状态改变时就生效，不等待桌面按钮动画。

## 八个控件的事件与映射

TabletDesktopPage.onActionRequested提供TabletDesktopAction枚举：

| 画稿控件 | 动作 | 已接当前程序 |
|---|---|---|
| 设置 | Settings | tablet.OpenApp(TabletApp.Settings) |
| 小喵信箱 | Inbox | tablet.OpenApp(TabletApp.Reviews) |
| 上新 | Unlocks | tablet.OpenApp(TabletApp.Unlocks) |
| 订货 | Supply | tablet.OpenApp(TabletApp.Supply) |
| 美食大赛 | Contest | tablet.OpenApp(TabletApp.Ranking)，当前实际内容为现有人气排行；没有新增比赛机制 |
| 相机 | Camera | 转发桥接onCameraModeRequested，需瑞瑞绑定真正相机模式 |
| 照片 | Album | 转发桥接onPhotoAlbumRequested，需瑞瑞绑定真实照片列表/查看器 |
| 左上返回 | Back | tablet.Close()+RefreshCursor() |

所有控件缩放1→约1.08→1，总长0.24秒，使用不受游戏暂停影响的时间。缩放期间拦截连点，归位后发送一次导航请求；页面中途关闭时取消未完成请求并复位，再打开仍可点击。应用按钮导航时平板本身已是暂停层，反馈结束后切页不会让营业在等待中推进。

**当前基线没有真实相机模式或相册的公开入口。** 本轮完成这两个图标的点击、缩放和独立事件，未把“写日志”宣称为拍照或查看照片已实现。瑞瑞需要在上述两个事件里接：进入拍照并接管暂停/镜头；快门时隐藏UI；实际保存路径与失败重试；照片列表与点开查看；Esc返回。相机或相册应先接管自身模态暂停，再关闭平板，避免中间恢复一帧营业；没有绑定时保留平板打开。

## 动态数据

独立接入调用page.Apply(TabletDesktopSnapshot)。接现有程序可使用桥接，但不能从余额差额推算收入。

| 数据 | 契约 |
|---|---|
| day | 实际营业日序号，不是日历日期；持续运营后由主程序跨日事件更新。显示第一天、第二天等，较大日数仍可显示 |
| dayStatus | 左上“营业”等状态，按主程序传入 |
| todayReceipts | 当天已经实际收取的营业进账，不能使用小鱼干余额、总历史收入或尚未收取的桌面餐费 |
| dailyIncomeTarget | TabletDesktopPage可调整字段，默认500。它是进度目标，不是收入上限，不自动发奖励或改变结算 |
| unreadReviews | 当前未读顾客评价数；桥接直接读取model.reviews.UnreadCount |
| canInteract | 主程序当前允许操作桌面的权限 |

进账条=clamp(todayReceipts/dailyIncomeTarget)。0为空，250为一半，500及以上满格，800仍显示800。目标无效时按0进度处理。条纹从原稿中分为完整底槽和完整填充，变化时边框保留。

目前基线没有独立“当日实收总额”和正式跨日接口。瑞瑞应从真实当日账本，在开店、收钱、跨日、读档及恢复UI时调用：

`bridge.SetBusinessSummary(actualDay, actualTodayReceipts, actualStatus);`

未接这份数据时桥接显示第—天、进账—，避免把默认测试值当成真实进账。新日归零由主程序决定；UI不自行跨日、清账或扣款。主程序如果更新为统一视图snapshot，也可直接调用page.Apply并替换这个桥接的数据读取部分。

中间时钟独立使用**运行游戏的电脑本地DateTime.Now**，24小时制HH:mm，每分钟刷新，打开时立即校准；游戏暂停时照样反映现实时间，不跟营业时长走，不负责推进营业日。

## 未读与红点

红点数为实际未读数，0时整个红点隐藏；1、2、12、100等显示真实数量，多位数自动扩展红点宽度并保持白色数字在中心。没有新评价时左下提示也同步更换，不继续提示“有一条”。

进入桌面、点设置、上新、订货、排行，以及反复关闭/打开都不清未读。只有当前程序的评价页真正显示到的评价按既有MarkVisibleReviewsRead/MarkReviewRead逻辑标记，随后从同一ReviewStore重新读取数量。只查看部分时剩余未读保留；全部查看后归零，之后新评价继续冒红点。不要在点击信箱按钮的事件中直接写unread=0。

## 验证记录和边界

2026-11-22验证结果：

- Unity 2022.3.62f3c1下编译、独立桌面Windows构建与现有程序UI测试构建通过。
- 桌面表现76项自动检查通过、0失败：目标500/可改目标、实际进账数字、超目标满格、0/1/2/12/100/1000未读、实际白色字形居中、营业日持续变化、暂停下现实时间、八个可见控件的鼠标命中、缩放/归位、一次点击只发一次正确请求、中途关闭与再打开。
- 真实现有程序UI28项检查通过、0失败：五个应用实际路由及旧内容页显示、应用返回、平板暂停来源、真实ReviewStore新增/部分已读/全已读/再次新增、手机重新打开、业务摘要更新；相机/相册验证的是入口事件和暂停不提前释放。
- 最终TabletDesktopUI.unitypackage已重新导入一个独立Unity UI工程，八个控件、字体、切图、预制体和场景加载通过，没有Missing Script；该独立检查不需要MeowKitchen或Spine。可选适配包在现有主程序工程编译并运行验证，不宣称它能导入没有主程序的空工程。
- 本机视觉复核：checks/tablet-1920x1080.png、tablet-1440x900.png、tablet-1280x720.png，以及unread-12.png；未见布局挤压，图标/嵌字保持原稿位置，红点多位数居中。logic-checks/app-1.png确认现有评价页实际显示。用户本人视觉验收、真实主场景收入/跨日和拍照/相册联调仍待完成。

测试截图和日志只存工程外D:/CodexProjects/outputs/nini-tablet-ui，不进入git或交接ZIP。

本轮仅增加独立UI资源、两个测试入口及可选适配，不修改共享场景、旧应用页面、订单、库存或结算。独立UI测试中示例数据不应被当成真实业务联调通过。未暂存、提交或推送；main继续冻结。
