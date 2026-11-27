# Audio assets

欧欧 2026-11-26 交付的正式 SFX、教程逐字声和三个可选锅状态提示导入在
`Assets/Audio/SFX`。原 13 类稳定 ID 与逐字声已绑定到
`Assets/Resources/Audio/KitchenAudioConfig.asset`；三个可选锅状态提示暂不启用，
默认使用 `SFX-PAN-STATE`。2026-11-27 补充的搅面糊、开始营业和信箱评论提示音也已加入；
重复的冰箱、打字和烙饼素材没有再次导入。七首 BGM 位于 `Assets/Audio/BGM` 并已配置。

- 不得把测试 Tone、临时生成波形或占位音保存为正式素材。
- 正式 BGM 的稳定 ID、曲名、排序与独立增益在配置资产中登记。
- 切菜、炒菜、烙饼滋滋和奶油搅打的源素材 RMS 较低，配置中已提高各自增益，避免被 BGM 掩蔽。
- 文件夹只用于交接；运行时配置的默认 Resources key 固定为
  `Audio/KitchenAudioConfig`。
- 音频长度不改变玩法时长：烘饼每阶段 8 秒，普通加工 2 秒。
