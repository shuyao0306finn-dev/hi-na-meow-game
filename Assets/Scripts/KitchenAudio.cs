using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// 正式音效接入层。三条总线彼此独立：
    ///   BGM       —— 沿用 <see cref="bgmSource"/>，只受设置页的音乐开关 / 音量控制；
    ///   UISFX     —— 开始点击、评价提示、冰箱取料、读评价时的打字声；
    ///   营业 SFX  —— 搅拌与烙饼循环，随 PauseGate 暂停 / 恢复。
    /// 因此把环境音乐拉到 0 时，关键操作音仍然听得见（V12 的边界）。
    ///
    /// 资源约定：六个 mp3 放在 <c>Assets/Resources/Audio/</c>，文件名与
    /// <see cref="AudioCuePaths"/> 一一对应。找不到文件时只降级到旧合成提示音，
    /// 不伪造“已接入”状态，并在 Console 留下缺件警告。
    /// </summary>
    public partial class KitchenGame
    {
        public const string AudioResourceRoot = "Audio/";
        public const string CueStartPlay = AudioResourceRoot + "start_play";
        public const string CueReviewMessage = AudioResourceRoot + "review_message";
        public const string CueTyping = AudioResourceRoot + "typing";
        public const string CueFridgeOpen = AudioResourceRoot + "fridge_open";
        public const string CueMixBatter = AudioResourceRoot + "mix_batter";
        public const string CueBakeSizzle = AudioResourceRoot + "bake_sizzle";

        /// <summary>供编辑器检查逐项加载；顺序与策划给音效的用途一致。</summary>
        public static readonly string[] AudioCuePaths =
        {
            CueStartPlay, CueReviewMessage, CueTyping, CueFridgeOpen, CueMixBatter, CueBakeSizzle,
        };

        // 各条音效的基准增益。音乐总线仍由 LocalSettings 的百分比控制；这里只做素材间平衡。
        const float StartPlayGain = .55f;
        const float ReviewMessageGain = .60f;
        const float TypingGain = .22f;
        const float FridgeOpenGain = .50f;
        const float MixBatterGain = .35f;
        const float BakeSizzleGain = .30f;

        AudioSource uiSource, typingSource, mixLoopSource;
        readonly AudioSource[] bakeLoopSources = new AudioSource[KitchenModel.BakingSpots.Length];
        AudioClip startPlayClip, reviewMessageClip, typingClip, fridgeOpenClip, mixBatterClip, bakeSizzleClip;
        bool mixAudioRequested;

        /// <summary>
        /// 在 Awake 里、旧合成提示音建立之后调用一次。所有声源都挂在 KitchenGame 根上，
        /// 2D 播放，不参与场景内声源距离衰减。
        /// </summary>
        void InitializeAudioCues()
        {
            uiSource = CreateCueSource("UI SFX", 1f);
            typingSource = CreateCueSource("Review typing", TypingGain);
            mixLoopSource = CreateCueSource("Batter mixing loop", MixBatterGain);
            for (int i = 0; i < bakeLoopSources.Length; i++)
            {
                bakeLoopSources[i] = CreateCueSource("Pan sizzle " + (i + 1), BakeSizzleGain);
                // 两口锅同时烙饼时错开一点音高，避免完全同相叠加。
                bakeLoopSources[i].pitch = i == 0 ? .97f : 1.03f;
            }

            startPlayClip = LoadAudioCue(CueStartPlay);
            reviewMessageClip = LoadAudioCue(CueReviewMessage);
            typingClip = LoadAudioCue(CueTyping);
            fridgeOpenClip = LoadAudioCue(CueFridgeOpen);
            mixBatterClip = LoadAudioCue(CueMixBatter);
            bakeSizzleClip = LoadAudioCue(CueBakeSizzle);
        }

        AudioSource CreateCueSource(string name, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = Mathf.Clamp01(volume);
            return source;
        }

        static AudioClip LoadAudioCue(string resourcePath)
        {
            AudioClip clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null)
                Debug.LogWarning("[MeowKitchen][Audio] 缺少 Resources/" + resourcePath + "；该事件改用旧提示音或不播循环。");
            return clip;
        }

        /// <summary>点“开始游戏 / 开始游玩 / 确认并开始营业”后的即时反馈。</summary>
        internal void PlayStartPlay() { PlayUiCue(startPlayClip, StartPlayGain, clickClip); }

        /// <summary>交付成功、评价入账时的新消息提示；同一个评价只由交付路径触发一次。</summary>
        internal void PlayReviewArrived() { PlayUiCue(reviewMessageClip, ReviewMessageGain, finishClip); }

        /// <summary>从冰箱上层 / 第二层取料成功。当前没有独立冰箱面板，先挂在冰箱取料事件上。</summary>
        internal void PlayFridgeOpen() { PlayUiCue(fridgeOpenClip, FridgeOpenGain, clickClip); }

        /// <summary>
        /// 打开评价页且存在未读评价时播放一次“顾客正在打字”。按评价条数去重，
        /// 平板重绘 / 反复打开同一批评价不会重播；离开评价页立即停止。
        /// </summary>
        internal void PlayReviewTyping()
        {
            if (typingSource == null) return;
            AudioClip clip = typingClip != null ? typingClip : clickClip;
            if (clip == null) return;
            if (typingSource.isPlaying) typingSource.Stop();
            typingSource.clip = clip;
            typingSource.volume = TypingGain;
            typingSource.Play();
        }

        internal void StopReviewTyping()
        {
            if (typingSource != null && (typingSource.isPlaying || typingSource.time > 0f))
                typingSource.Stop();
        }

        void PlayUiCue(AudioClip clip, float gain, AudioClip fallback)
        {
            if (clip == null) clip = fallback;
            if (clip == null || uiSource == null) return;
            uiSource.PlayOneShot(clip, Mathf.Clamp01(gain));
        }

        /// <summary>由 ApplyInteraction 在“这一帧确实在搅拌”时打点，帧末统一驱动循环。</summary>
        void RequestMixAudio() { mixAudioRequested = true; }

        /// <summary>
        /// 每帧推进营业循环音。必须在 Update 的 Paused 早退之前调用：
        /// 暂停时 Pause（保留播放位置），恢复后从原位置继续；松开 F / 出锅 / 起火时 Stop。
        /// </summary>
        void UpdateBusinessAudio(bool paused)
        {
            DriveLoop(mixLoopSource, mixBatterClip, mixAudioRequested, paused, MixBatterGain);
            mixAudioRequested = false;

            for (int i = 0; i < bakeLoopSources.Length; i++)
            {
                int phase = model == null ? -1 : model.PanPhase(KitchenModel.BakingSpots[i]);
                // 0..3 是倒糊 / 起泡 / 熟 / 焦；起火阶段交给警告音，不再叠烙饼声。
                bool wanted = phase >= 0 && phase < 4;
                DriveLoop(bakeLoopSources[i], bakeSizzleClip, wanted, paused, BakeSizzleGain);
            }
        }

        static void DriveLoop(AudioSource source, AudioClip clip, bool wanted, bool paused, float gain)
        {
            if (source == null) return;
            if (clip == null)
            {
                if (source.isPlaying || source.time > 0f) source.Stop();
                return;
            }
            if (source.clip != clip) source.clip = clip;
            source.loop = true;
            source.volume = Mathf.Clamp01(gain);

            if (wanted && !paused)
            {
                if (!source.isPlaying)
                {
                    if (source.time > 0f) source.UnPause();
                    else source.Play();
                }
            }
            else if (paused)
            {
                if (source.isPlaying) source.Pause();
            }
            else if (source.isPlaying || source.time > 0f)
            {
                source.Stop();
            }
        }

        /// <summary>
        /// 重开 / 重玩一局时清掉所有短音与循环，避免上一回合的搅拌或烙饼声残留。
        /// BGM 由 ApplyBgm 按设置重新接管，不在这里停。
        /// </summary>
        void StopTransientAudio()
        {
            if (audioSource != null) audioSource.Stop();
            if (uiSource != null) uiSource.Stop();
            StopReviewTyping();
            if (mixLoopSource != null) mixLoopSource.Stop();
            for (int i = 0; i < bakeLoopSources.Length; i++)
                if (bakeLoopSources[i] != null) bakeLoopSources[i].Stop();
            mixAudioRequested = false;
        }
    }
}
