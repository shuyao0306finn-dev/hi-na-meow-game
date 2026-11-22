using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 音效资源的最小 EditMode 接入口径：六个 cue 都能从 Resources 加载出有效 AudioClip。
/// 只验“文件已导入且路径与代码一致”，不把自动通过当成试听或正式 V12 结论。
/// 入口：-batchmode -quit -executeMethod AudioCueChecks.RunAndExit
/// </summary>
public static class AudioCueChecks
{
    public static void RunAndExit()
    {
        bool pass = Run();
        EditorApplication.Exit(pass ? 0 : 1);
    }

    public static bool Run()
    {
        bool pass = true;
        foreach (string path in KitchenGame.AudioCuePaths)
        {
            AudioClip clip = Resources.Load<AudioClip>(path);
            string detail = clip == null
                ? "missing"
                : clip.length.ToString("0.00") + "s / " + clip.frequency + "Hz / " + clip.channels + "ch";
            bool ok = clip != null && clip.length > .1f;
            Debug.Log((ok ? "AUDIO-CUE PASS " : "AUDIO-CUE FAIL ") + path + " (" + detail + ")");
            if (!ok) pass = false;
        }
        Debug.Log(pass ? "AUDIO_CUES_PASS" : "AUDIO_CUES_FAIL");
        return pass;
    }
}
