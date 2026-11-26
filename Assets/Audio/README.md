# Audio assets

欧欧 2026-11-26 交付的 13 类正式 SFX、教程逐字声和三个可选锅状态提示导入在
`Assets/Audio/SFX`。13 个稳定 ID 与逐字声已绑定到
`Assets/Resources/Audio/KitchenAudioConfig.asset`；三个可选锅状态提示暂不启用，
默认使用 `SFX-PAN-STATE`。正式 BGM 尚未交付，BGM 列表仍为空。

- 不得把测试 Tone、临时生成波形或占位音保存为正式素材。
- 正式 BGM 的稳定 ID、曲名、排序与独立增益在配置资产中登记。
- 文件夹只用于交接；运行时配置的默认 Resources key 固定为
  `Audio/KitchenAudioConfig`。
- 音频长度不改变玩法时长：烘饼每阶段 8 秒，普通加工 2 秒。
