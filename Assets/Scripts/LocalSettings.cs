using System;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// U1：本机设置（店灯 / 环境音乐开关 / 音乐音量）。
    /// 键名与默认值是冻结点③的一部分，改动须同时改 M2 主文档并留痕：
    ///   hina.settings.v1.lightsOn   = 1   （1 开 0 关）
    ///   hina.settings.v1.bgmOn      = 1   （1 开 0 关）
    ///   hina.settings.v1.musicVolume= 60  （整数百分比 0..100）
    /// 三条边界（冻结点③）：
    ///   ① 单键缺失 / 损坏 / 越界只回该键默认值，不影响其他键；
    ///   ② 非法输入（音量越界、非整数）拒绝，不写坏值；
    ///   ③ 回合重开与程序重启清营业数据但保留设置 —— 设置不挂在 KitchenModel 上。
    /// </summary>
    public interface ISettingsStore
    {
        bool HasKey(string key);
        int GetInt(string key, int fallback);
        void SetInt(string key, int value);
        void DeleteKey(string key);
        void Flush();
    }

    /// <summary>正式落盘：Unity PlayerPrefs（Windows 下应到注册表，退出再启动仍在）。</summary>
    public sealed class PrefsStore : ISettingsStore
    {
        public bool HasKey(string key) { return PlayerPrefs.HasKey(key); }
        public int GetInt(string key, int fallback) { return PlayerPrefs.GetInt(key, fallback); }
        public void SetInt(string key, int value) { PlayerPrefs.SetInt(key, value); }
        public void DeleteKey(string key) { PlayerPrefs.DeleteKey(key); }
        public void Flush() { PlayerPrefs.Save(); }
    }

    /// <summary>检查用内存实现：不碰真实 PlayerPrefs，可注入损坏值做边界用例。</summary>
    public sealed class MemoryStore : ISettingsStore
    {
        readonly System.Collections.Generic.Dictionary<string, int> values = new System.Collections.Generic.Dictionary<string, int>();
        public bool HasKey(string key) { return values.ContainsKey(key); }
        public int GetInt(string key, int fallback) { return values.ContainsKey(key) ? values[key] : fallback; }
        public void SetInt(string key, int value) { values[key] = value; }
        public void DeleteKey(string key) { values.Remove(key); }
        public void Flush() { }
        public int Count { get { return values.Count; } }
    }

    public sealed class LocalSettings
    {
        public const string KeyLights = "hina.settings.v1.lightsOn";
        public const string KeyBgm = "hina.settings.v1.bgmOn";
        public const string KeyVolume = "hina.settings.v1.musicVolume";
        public const int DefaultLightsOn = 1;
        public const int DefaultBgmOn = 1;
        public const int DefaultMusicVolume = 60;
        public const int MinVolume = 0;
        public const int MaxVolume = 100;

        readonly ISettingsStore store;

        public bool lightsOn = DefaultLightsOn == 1;
        public bool bgmOn = DefaultBgmOn == 1;
        public int musicVolume = DefaultMusicVolume;

        public LocalSettings() : this(new PrefsStore()) { }
        public LocalSettings(ISettingsStore backing) { store = backing ?? new MemoryStore(); Load(); }

        public ISettingsStore Store { get { return store; } }

        /// <summary>读三条键。任何一条缺失 / 越界 / 类型不符只回该键默认值。</summary>
        public void Load()
        {
            lightsOn = ReadFlag(KeyLights, DefaultLightsOn) == 1;
            bgmOn = ReadFlag(KeyBgm, DefaultBgmOn) == 1;
            musicVolume = ReadVolume(KeyVolume, DefaultMusicVolume);
        }

        int ReadFlag(string key, int fallback)
        {
            if (!store.HasKey(key)) return fallback;
            int value = store.GetInt(key, fallback);
            return (value == 0 || value == 1) ? value : fallback;
        }

        int ReadVolume(string key, int fallback)
        {
            if (!store.HasKey(key)) return fallback;
            return ClampOr(fallback, store.GetInt(key, fallback));
        }

        static int ClampOr(int fallback, int value)
        {
            return (value >= MinVolume && value <= MaxVolume) ? value : fallback;
        }

        public void Save()
        {
            store.SetInt(KeyLights, lightsOn ? 1 : 0);
            store.SetInt(KeyBgm, bgmOn ? 1 : 0);
            store.SetInt(KeyVolume, musicVolume);
            store.Flush();
        }

        /// <summary>卷名条回调：越界值拒绝且不改当前值，返回 false。</summary>
        public bool SetMusicVolume(int percent)
        {
            if (percent < MinVolume || percent > MaxVolume) return false;
            musicVolume = percent;
            store.SetInt(KeyVolume, musicVolume);
            store.Flush();
            return true;
        }

        public bool SetLights(bool on)
        {
            lightsOn = on;
            store.SetInt(KeyLights, lightsOn ? 1 : 0);
            store.Flush();
            return true;
        }

        public bool SetBgm(bool on)
        {
            bgmOn = on;
            store.SetInt(KeyBgm, bgmOn ? 1 : 0);
            store.Flush();
            return true;
        }

        /// <summary>Legacy BGM values still store the shared settings-screen sound state for migration.</summary>
        public static float VolumeFromPercent(int percent)
        {
            int safe = ClampOr(DefaultMusicVolume, percent);
            return safe / 100f;
        }

        public float BgmVolume { get { return VolumeFromPercent(musicVolume); } }
    }
}
