# Audio assets

正式 SFX 与 BGM 由资源负责人交付后再导入本目录，并在
`Assets/Resources/Audio/KitchenAudioConfig.asset` 中绑定。当前工程没有正式音频，
配置保持空 clip、空 BGM 列表，运行时会安全静音。

- 不得把测试 Tone、临时生成波形或占位音保存为正式素材。
- 正式 BGM 的稳定 ID、曲名、排序与独立增益在配置资产中登记。
- 文件夹只用于交接；运行时配置的默认 Resources key 固定为
  `Audio/KitchenAudioConfig`。
- 音频长度不改变玩法时长：烘饼每阶段 8 秒，普通加工 2 秒。
