# 开始界面UI交接

2026-11-22，妮妮负责UI表现；瑞瑞负责接入主场景和业务。

> 2026-11-23 更新：白底已替换为用户提供的循环视频；旧切图已用透明 PSD/PNG 重新导出，右上角改为电脑现实时钟。“成都”保留。当前实现见 StartMenuArtAndClock.md 和 TitleVideoIntegration.md，下文为最初交接记录。


## 导入与使用

- 交付包：StartMenuUI.unitypackage。Unity版本2022.3.62f3c1，需要工程已有Unity UI（com.unity.ugui 1.0.0）。不依赖Spine、TMP或额外字体。
- Assets → Import Package → Custom Package，导入整包并保留.meta标识。
- 运行入口：Assets/NiniUI/StartMenu/StartMenuTest.unity。打开后点击Play；只有本测试场景包含Canvas、EventSystem、预览相机和演示回调。
- 接入主场景：将Assets/NiniUI/StartMenu/StartMenuPage.prefab拖入已有Canvas下；Canvas建议1920×1080基准、Scale With Screen Size、Screen Match Mode=Expand。同场景只保留一个EventSystem。
- 预制体根为1920×1080的RectTransform，自带前景、独立背景和两个按钮，不自带Canvas、相机或EventSystem。

## 视觉与资源

来源为用户提供的《开始界面嵌字版 大集合(1).psd》和1920×1080图例。另一源文件为SAI2，不是PSD；本次以可读取的PSD提取已完成的美术，源文件不修改。所有文字继续使用画稿中的嵌字，不重新排版或替换字体。

Art/Foreground.png保留标题、标签、时钟、提示及其余装饰；OpenBusiness.png、Settings.png分别为可交互按钮。两个按钮从静态前景移出，避免放大时露出重叠的旧按钮。PNG以原始尺寸导入、无损压缩、关闭非2次幂缩放和mipmap。

原稿坐标以左上为原点：开门营业切图范围(718,666)～(1206,850)，尺寸488×184，中心(962,758)；设置范围(40,968)～(195,1048)，尺寸155×80，中心(117.5,1008)。其中包含透明边距，按钮可见轮廓及文字仍在原稿位置。静态前景加两张按钮叠回白底，与PSD批准的RGB合成图逐像素一致。

用户已明确：当前先保留白色背景，之后会补交背景图。Background为独立Image，默认白色；交图后可在Inspector给它赋Sprite，或调用StartMenuPage.SetBackground(sprite)，不必改动按钮与前景。只移除了与画布边缘连通的纯白底，手绘图形和封闭区域内的白色细节保留；替换深色背景后应再检查细小白色抗锯齿边缘。

“制作名单”“下班回家”以及右下角提示本轮保留为图例中的美术显示，未擅自增加点击、退出游戏或Esc业务。时钟暂为稿中固定06:30成都，后续动态时间需瑞瑞另接。用户当前只要求开门营业、设置可点。

## 两个按钮的接口

StartMenuPage组件提供可在Inspector绑定的UnityEvent：

| 事件 | UI已做 | 瑞瑞要接的功能 |
|---|---|---|
| onOpenBusinessRequested | 点击放大到1.08倍，再恢复到原大小；结束后发送一次请求 | 根据主程序当前流程决定进入选猫、继续游戏或开门；UI本身不修改营业状态 |
| onSettingsRequested | 同样的放大与恢复动效；结束后发送一次请求 | 打开真实设置页，接音量、灯光等设置；本包没有制作设置页 |

增长0.12秒、恢复0.16秒是本地动效试样参数，可在Inspector调整。使用不受Time.timeScale影响的时间，暂停时也可点击。播放期间禁用两个按钮以防重复请求，恢复大小后才发事件；若页面中途关闭，取消动画并重置尺寸，不发送未完成请求。预览脚本只计数和写日志，不切换业务场景。

## 验证与边界

统一Unity版本下完成编译和Windows独立预览构建。程序事件检查覆盖两按钮绑定、真实UI点击事件、暂停时放大、达到目标倍率、结束归位、重复点击只回调一次、中途关闭与重开、背景可独立替换。截图分别检查1920×1080、1440×900、1280×720。自动事件检查不代替用户鼠标与整包业务验收。

截图、日志、独立预览程序与检查JSON仅放在本机工程外outputs/nini-start-ui，导入包不包含验收截图，也不包含PSD/SAI2源文件、Spine或选猫页。

未改共享场景、库存、订单、结算或营业逻辑。接手前已有的M3编辑器脚本修改不属于本轮新增，保持原样，未恢复或覆盖。本轮未暂存、未提交、未推送，main继续冻结。

## 本轮实际验证结果

2026-11-22：Windows独立预览13项检查通过、0失败，进程退出码0；检查了正常页面、两个按钮放大时的画面及三档分辨率，未见布局挤压或文本截断。重新将最终unitypackage导入一个仅配置UGUI 1.0.0的干净Unity 2022.3.62f3c1工程，复验退出码0：预制体、两个按钮、全部切图和测试场景可加载，没有Missing Script。该工程未安装Spine，证明本页没有隐含Spine依赖。源工程Editor也已进入StartMenuTest运行，editor-live.json及editor-live.png保留在工程外。负责人视觉验收、真实营业流程及设置页联调尚未宣称完成。
