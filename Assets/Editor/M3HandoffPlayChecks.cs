using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Real M3Main lifecycle, synthetic visual prerequisites; no formal-art verdict.</summary>
public static class M3HandoffPlayChecks
{
    const string Key = "MeowKitchen.HandoffPlay";
    [Serializable] class Result
    {
        public string scope = "REAL_M3MAIN_SYNTHETIC_PRESENTATION_FIXTURE";
        public string formalAcceptance = "NOT_EXECUTED";
        public bool originalFormalBlocked;
        public int pass, fail;
        public List<M3HandoffChecks.Case> cases = new List<M3HandoffChecks.Case>();
    }
    static KitchenGame game;
    static Result result;
    static GameObject fixture;
    static Animator animator;
    static ParticleSystem particles;
    static int stage, lastFrame, startFrame;
    static float pauseTime, resumedAt;
    static string path;

    public static void Run()
    {
        path = Argument("-evidence-dir");
        if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("-evidence-dir is required");
        Directory.CreateDirectory(path);
        SessionState.SetString(Key + ".path", path);
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".done", false);
        EditorSceneManager.OpenScene("Assets/Scenes/M3Main.unity");
        Hook();
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod] static void Hook()
    {
        EditorApplication.playModeStateChanged -= Changed;
        EditorApplication.playModeStateChanged += Changed;
    }
    static void Changed(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            path = SessionState.GetString(Key + ".path", "");
            result = new Result(); stage = 0; startFrame = Time.frameCount; lastFrame = -1;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key + ".done", false))
        {
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(SessionState.GetBool(Key + ".pass", false) ? 0 : 1);
        }
    }
    static void Tick()
    {
        if (!Application.isPlaying || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        try
        {
            if (Time.frameCount - startFrame > 600) throw new TimeoutException("600 frames exceeded");
            if (stage == 0)
            {
                game = UnityEngine.Object.FindObjectOfType<KitchenGame>();
                if (game == null || game.model == null) return;
                result.originalFormalBlocked = game.FormalBlocked;
                Check("ORIGINAL-GATE", game.formalWorld && game.FormalBlocked, "Missing formal assets remain blocked before fixture");
                game.automated = true; game.started = true;
                SetReady(true);
                game.model.StartWash(); game.model.Tick(0.5f, false);
                fixture = new GameObject("FIXTURE_NOT_FORMAL_PRESENTATION");
                fixture.transform.SetParent(game.world.transform, false);
                animator = fixture.AddComponent<Animator>();
                animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("UI/ButtonAnim");
                animator.speed = 0.75f;
                particles = fixture.AddComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main; main.playOnAwake = false; main.duration = 10f; main.loop = true;
                var receiver = fixture.AddComponent<M3BusinessVisualReceiver>();
                typeof(M3BusinessVisualReceiver).GetField("washingParticles", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(receiver, new[] { particles });
                resumedAt = Time.realtimeSinceStartup; stage = 1;
            }
            else if (stage == 1 && Time.realtimeSinceStartup - resumedAt > 0.2f)
            {
                Check("PRODUCTION-LATEUPDATE", game.BusinessVisualFacts.Washing && Mathf.Abs(game.BusinessVisualFacts.WashProgress - 0.25f) < 0.001f && particles.isPlaying, "Real KitchenGame drives installed prefab receiver");
                game.menuOpen = true; stage = 2;
            }
            else if (stage == 2 && animator.speed == 0f)
            {
                pauseTime = particles.time; resumedAt = Time.realtimeSinceStartup; stage = 3;
            }
            else if (stage == 3 && Time.realtimeSinceStartup - resumedAt > 0.25f)
            {
                Check("PAUSE-FRAMES", game.BusinessVisualFacts.Paused && particles.isPaused && Mathf.Abs(particles.time - pauseTime) < 0.01f, "Particle time stays frozen across actual frames");
                game.menuOpen = false; stage = 4;
            }
            else if (stage == 4 && animator.speed > 0f)
            {
                Check("RESUME-SPEED", Mathf.Abs(animator.speed - 0.75f) < 0.001f, "Resume restores artist animation speed");
                resumedAt = Time.realtimeSinceStartup; stage = 5;
            }
            else if (stage == 5 && Time.realtimeSinceStartup - resumedAt > 0.15f)
            {
                Check("RESUME-PARTICLES", particles.isPlaying && particles.time > pauseTime, "Resume continues existing particle timeline");
                game.menuOpen = true; stage = 6;
            }
            else if (stage == 6 && animator.speed == 0f)
            {
                SetReady(false);
                Check("REPLAY", game.Replay(), "Real D3 Replay accepted without formal startup bypass");
                Check("REPLAY-CLEAR", !game.started && !game.model.wash.Running && !particles.isPlaying && !particles.isPaused && Mathf.Abs(animator.speed - 0.75f) < 0.001f, "Replay clears old presentation and model work");
                Finish();
            }
        }
        catch (Exception ex) { Check("EXCEPTION", false, ex.ToString()); Finish(); }
    }
    static void SetReady(bool value)
    {
        typeof(KitchenGame).GetProperty("FormalReady").SetValue(game, value, null);
        typeof(KitchenGame).GetProperty("FormalIssues").SetValue(game, Array.Empty<string>(), null);
    }
    static void Check(string id, bool pass, string detail)
    {
        result.cases.Add(new M3HandoffChecks.Case { id = id, pass = pass, detail = detail });
        if (pass) result.pass++; else result.fail++;
    }
    static void Finish()
    {
        EditorApplication.update -= Tick;
        File.WriteAllText(Path.Combine(path, "handoff-play-checks.json"), JsonUtility.ToJson(result, true));
        SessionState.SetBool(Key + ".pass", result.fail == 0);
        SessionState.SetBool(Key + ".done", true);
        if (fixture != null) UnityEngine.Object.Destroy(fixture);
        EditorApplication.ExitPlaymode();
    }
    static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1];
        return null;
    }
}
