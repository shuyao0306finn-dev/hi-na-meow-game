# 设置页接入记录（2026-11-23）

交接来源：妮妮《设置UI_轻弹与居中血槽音量_v2_20261123.zip》。保留包内素材与 .meta；沿用 Unity 2022.3.62f3c1 和现有 Spine 运行时。

## 已接入

- `OpeningUiAssets.settings` 指向 `Assets/NiniUI/Settings/SettingsPage.prefab`。主菜单设置与游戏内平板设置共用一个页面实例和一份本机设置。
- `KitchenGame.SettingsUi.cs` 安装页面；`SettingsKitchenBridge` 同时观察标题设置和真实 TabletState。标题返回主菜单，游戏中返回平板桌面；Tab/Esc 仍由原主程序处理。
- 移除旧标题设置的生成/按钮绑定，运行时删除旧平板 Settings 子对象。其余平板应用保留原入口。
- 灯光继续调用实际 `SetLights`。音响和滑条使用 `SettingsMasterAudio`，对音乐和游戏音效统一施加 AudioListener 总音量。
- 主音量使用独立 v2 持久化键；不存在时读取旧 BGM 设置。默认声音开启、音量 60。旧 SetBgm/SetMusicVolume 入口在新页面启用时转到主音量；BGM 自身保持 100%，防止二次衰减，原音效混音比例不变。
- 四条区域的轻弹、开关和按钮采用交接包原 Spine 动画。关闭会取消未完成的返回回调。
- 独立预览宿主/检查器不挂正式场景。未修改订单、库存、冷藏或引导流程。

## 本轮检查

Unity 编译和 Windows 构建通过。仅运行 `-settings-ui-check` 专项检查：两个入口与返回、实际鼠标命中、灯光、暂停中的开关动画、全局静音与恢复、滑条真实拖动与填充、0/100/37、保存重读、恢复默认，以及关闭中断后重新进入均通过。检查使用 MemoryStore，不覆盖玩家已有设置或老板名。

本地图片人工查看通过：`outputs/本地核对_设置UI接入/设置_主菜单入口_1440x900.png` 和 `设置_平板入口_1280x720.png`。页面完整、文字可见，猫头/音量槽居中，无旧设置叠层。检查截图和日志仅存工程外，不加入 Git。等待用户本人试玩验收。

新版界面已替换旧版控件名，历史 `-opening-ui-smoke` 对旧 LightButton/VolPlus 的断言不再适用；本轮未运行旧的全流程检查。

试玩：`outputs/厨房试玩_设置UI_v2/Windows/MeowKitchen.exe`。本轮未提交或推送。
