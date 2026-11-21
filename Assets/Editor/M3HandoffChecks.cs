using System;
using System.Collections.Generic;
using System.IO;
using MeowKitchen;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Content handoff fixtures; never certifies formal art or human acceptance.</summary>
public static class M3HandoffChecks
{
    [Serializable] public class Case { public string id; public bool pass; public string detail; }
    [Serializable] public class Report
    {
        public string scope = "CONTRACT_FIXTURE_NOT_FORMAL_ACCEPTANCE";
        public string unity;
        public int pass, fail;
        public List<Case> cases = new List<Case>();
    }

    static Report report;
    static string fixtureFolder;
    static string evidence;

    public static void Run()
    {
        report = new Report { unity = Application.unityVersion };
        evidence = Argument("-evidence-dir") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../outputs/M3-interfaces/checks"));
        Directory.CreateDirectory(evidence);
        string folderName = "__M3HandoffFixture_" + Guid.NewGuid().ToString("N");
        fixtureFolder = "Assets/Resources/" + folderName;
        string[] configs = { "Assets/Resources/M3/asset-manifest.json", "Assets/Resources/M3/selection-assets.json", "Assets/Resources/M3/end-assets.json" };
        var originals = new Dictionary<string, string>();
        foreach (string path in configs) originals[path] = File.ReadAllText(path);
        try
        {
            string guid = AssetDatabase.CreateFolder("Assets/Resources", folderName);
            Check("TEMP-01", !string.IsNullOrEmpty(guid), "Unique fixture folder created");
            CheckWorld();
            CheckPages();
            CheckBusinessVisuals();
        }
        catch (Exception error) { Check("EXCEPTION", false, error.ToString()); }
        finally
        {
            if (AssetDatabase.IsValidFolder(fixtureFolder)) AssetDatabase.DeleteAsset(fixtureFolder);
            foreach (string path in configs) Check("UNCHANGED-" + Path.GetFileName(path), File.ReadAllText(path) == originals[path], "Production config unchanged");
            Check("TEMP-02", !AssetDatabase.IsValidFolder(fixtureFolder), "Fixture assets removed");
            File.WriteAllText(Path.Combine(evidence, "handoff-checks.json"), JsonUtility.ToJson(report, true));
        }
        Debug.Log("M3_HANDOFF_CHECKS pass=" + report.pass + " fail=" + report.fail);
        if (Application.isBatchMode) EditorApplication.Exit(report.fail == 0 ? 0 : 1);
    }

    static void CheckWorld()
    {
        M3AssetManifest manifest; string original, error;
        bool read = M3WorldAssetHandoff.ReadManifest(out manifest, out original, out error);
        Check("D1-READ", read && manifest != null, error ?? "Read incomplete manifest independently");
        if (!read) return;
        var go = new GameObject("FIXTURE_NON_FORMAL");
        GameObject prefab;
        try { prefab = PrefabUtility.SaveAsPrefabAsset(go, fixtureFolder + "/World.prefab"); }
        finally { UnityEngine.Object.DestroyImmediate(go); }
        M3AssetRecord row = JsonUtility.FromJson<M3AssetRecord>(JsonUtility.ToJson(manifest.Find("world.payment")));
        bool assigned = M3WorldAssetHandoff.AssignPrefab(row, prefab, out error);
        Check("D1-ASSIGN", assigned && row.guid == AssetDatabase.AssetPathToGUID(row.sourcePath) && Resources.Load<GameObject>(row.prefabOrTexture) == prefab, error ?? "Locator fields refer to one prefab");
        row.pivot = "fixture origin"; row.colliderNotes = "fixture no collision";
        M3AssetIssue[] issues = M3WorldAssetHandoff.ValidateSlot(manifest, row);
        Check("D1-LOCAL", issues.Length == 0, "Single slot accepted while unrelated assets remain missing: " + issues.Length);
        var bad = JsonUtility.FromJson<M3AssetRecord>(JsonUtility.ToJson(row));
        bad.localScale = Vector3.zero;
        Check("D1-INVALID", M3WorldAssetHandoff.ValidateSlot(manifest, bad).Length > 0, "Invalid scale refused");
        string fixtureJson = Path.Combine(evidence, "fixture-manifest.json");
        File.WriteAllText(fixtureJson, original);
        M3AssetManifest written; string writtenText;
        bool saved = M3WorldAssetHandoff.WriteSlot(fixtureJson, original, row, false, out written, out writtenText, out issues, out error);
        Check("D1-WRITE", saved, error ?? "Wrote only selected slot");
        if (!saved) return;
        bool preserved = manifest.stations.Length == written.stations.Length;
        for (int i = 0; i < manifest.stations.Length && preserved; i++)
            preserved &= JsonUtility.ToJson(manifest.stations[i]) == JsonUtility.ToJson(written.stations[i]);
        foreach (M3AssetRecord old in manifest.assets)
            if (old.assetId != row.assetId && JsonUtility.ToJson(old) != JsonUtility.ToJson(written.Find(old.assetId))) preserved = false;
        Check("D1-PRESERVE", preserved, "Other requirement rows and station bindings retained");
        written.Find("world.supplyBox").pivot = "Unrelated concurrent edit";
        File.WriteAllText(fixtureJson, JsonUtility.ToJson(written, true));
        row.pivot = "Second edit";
        saved = M3WorldAssetHandoff.WriteSlot(fixtureJson, writtenText, row, true, out written, out writtenText, out issues, out error);
        Check("D1-CONCURRENT-OTHER", saved && written.Find("world.supplyBox").pivot == "Unrelated concurrent edit", error ?? "Other slot concurrent update retained");
        if (saved)
        {
            string stale = writtenText;
            written.Find(row.assetId).pivot = "External edit of same slot";
            File.WriteAllText(fixtureJson, JsonUtility.ToJson(written, true));
            string before = File.ReadAllText(fixtureJson);
            saved = M3WorldAssetHandoff.WriteSlot(fixtureJson, stale, row, true, out written, out writtenText, out issues, out error);
            Check("D1-CONCURRENT-SAME", !saved && File.ReadAllText(fixtureJson) == before, error ?? "Same slot conflict refused without overwrite");
        }
        go = new GameObject("scene instance");
        try
        {
            string before = JsonUtility.ToJson(row);
            bool sceneAccepted = M3WorldAssetHandoff.AssignPrefab(row, go, out error);
            Check("D1-SCENE-REFUSED", !sceneAccepted && before == JsonUtility.ToJson(row), error);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
        string undoBase = File.ReadAllText(fixtureJson);
        bool undone = M3WorldAssetHandoff.TryRestoreManifestSnapshot(fixtureJson, undoBase, original, out error);
        Check("D1-UNDO", undone && File.ReadAllText(fixtureJson) == original, error ?? "Matching disk snapshot restored");
        bool redone = M3WorldAssetHandoff.TryRestoreManifestSnapshot(fixtureJson, original, undoBase, out error);
        Check("D1-REDO", redone && File.ReadAllText(fixtureJson) == undoBase, error ?? "Redo restores saved snapshot");
        undone = M3WorldAssetHandoff.TryRestoreManifestSnapshot(fixtureJson, original, original, out error);
        Check("D1-UNDO-EXTERNAL", !undone && File.ReadAllText(fixtureJson) == undoBase, error ?? "External changes preserved during Undo");
    }

    static void CheckPages()
    {
        string[] issues;
        string a1Path = fixtureFolder + "/Selection.prefab";
        GameObject a1 = M3SelectionAssetHandoff.CreateOrReplaceTemplate(a1Path, false, false);
        Check("A1-TEMPLATE", a1 != null && M3SelectionAssetHandoff.ValidatePage(a1, true, out issues), "Editable template accepted by shared structure validator");
        Check("A1-NOT-DELIVERY", a1 != null && !M3SelectionAssetHandoff.ValidatePage(a1, false, out issues), "Template is explicitly not formal art");
        if (a1 != null)
        {
            string before = File.ReadAllText(a1Path);
            M3SelectionAssetHandoff.CreateOrReplaceTemplate(a1Path, false, false);
            Check("A1-NO-OVERWRITE", File.ReadAllText(a1Path) == before, "Existing template retained");
            CheckButtons("A1", a1, 6);
            string candidatePath = fixtureFolder + "/SelectionCandidate.prefab";
            string copied = M3SelectionAssetHandoff.DuplicateToFormalCandidate(a1Path, candidatePath, false, false);
            Check("A1-COPY", copied == candidatePath && AssetDatabase.LoadAssetAtPath<GameObject>(candidatePath) != null, "Candidate created without setting delivery flag");
            string candidateGuid = AssetDatabase.AssetPathToGUID(candidatePath);
            string candidateBefore = File.ReadAllText(candidatePath);
            copied = M3SelectionAssetHandoff.DuplicateToFormalCandidate(a1Path, candidatePath, false, false);
            Check("A1-COPY-NO-OVERWRITE", copied == null && File.ReadAllText(candidatePath) == candidateBefore, "Existing candidate is protected unless replacement is explicit");
            copied = M3SelectionAssetHandoff.DuplicateToFormalCandidate(a1Path, candidatePath, false, true);
            Check("A1-COPY-PRESERVE-GUID", copied == candidatePath && candidateGuid == AssetDatabase.AssetPathToGUID(candidatePath), "Explicit replacement retains target meta GUID");
        }
        var a1Report = M3SelectionAssetHandoff.RunChecks(false);
        Check("A1-INDEPENDENT", a1Report.pass && !a1Report.deliveryReady, a1Report.summary);
        string a2Path = fixtureFolder + "/End.prefab";
        bool created = M3EndAssetHandoff.CreateEditableTemplate(a2Path, out issues);
        Check("A2-TEMPLATE", created && M3EndAssetHandoff.ValidateEndPagePrefab(a2Path, out issues), "Independent end template validation");
        if (!created) return;
        GameObject a2 = AssetDatabase.LoadAssetAtPath<GameObject>(a2Path);
        string saved = File.ReadAllText(a2Path);
        Check("A2-NO-OVERWRITE", !M3EndAssetHandoff.CreateEditableTemplate(a2Path, out issues) && File.ReadAllText(a2Path) == saved, "Existing prefab retained");
        CheckButtons("A2", a2, 4);
        GameObject clone = UnityEngine.Object.Instantiate(a2);
        try
        {
            var invalid = new GameObject("InvalidCollider", typeof(BoxCollider));
            invalid.transform.SetParent(clone.transform, false);
            Check("A2-INVALID", !M3EndAssets.ValidateFormalPage(clone, out issues), "Shared runtime validator rejects UI collider");
        }
        finally { UnityEngine.Object.DestroyImmediate(clone); }
    }

    static void CheckButtons(string prefix, GameObject page, int expected)
    {
        Button[] buttons = page.GetComponentsInChildren<Button>(true);
        bool correct = buttons.Length == expected;
        foreach (Button button in buttons) correct &= button.transition == Selectable.Transition.Animation && button.onClick.GetPersistentEventCount() == 0;
        Check(prefix + "-BUTTONS", correct, "Expected buttons use animation and have no persistent business callbacks");
    }

    static void CheckBusinessVisuals()
    {
        var model = new KitchenModel();
        model.pan = new Item(Kind.OpenCake);
        int balance = model.balance, flour = model.flourStock;
        float[] times = { 7.99f, 8f, 15.99f, 16f, 23.99f, 24f, 31.99f, 32f };
        int[] stages = { 0, 1, 1, 2, 2, 3, 3, 4 };
        for (int i = 0; i < times.Length; i++)
        {
            model.bakeTime = times[i];
            M3BusinessVisualState state = M3BusinessVisualState.Sample(model, false, false, null, false);
            Check("VIS-STAGE-" + i, state.Baking && state.PanStage == stages[i] && state.OnFire == (i == 7), "bakeTime=" + times[i] + " stage=" + state.PanStage);
        }
        model.pan = null; model.bakeTime = 0; model.held = new Item(Kind.FlourBowl);
        model.Work(Spot.Water, 0.5f);
        float progress = model.held.progress;
        var work = M3BusinessVisualState.Sample(model, false, false, Spot.Water, true);
        var pausedWork = M3BusinessVisualState.Sample(model, true, false, Spot.Water, true);
        Check("VIS-WORK", work.Working && Mathf.Abs(work.WorkProgress - 0.25f) < 0.001f, "Configured two-second progress=" + work.WorkProgress);
        Check("VIS-READONLY", model.held.progress == progress && model.balance == balance && model.flourStock == flour && pausedWork.Paused, "Sampling paused facts leaves rules untouched");
        model.held = null; model.StartWash(); model.Tick(0.5f, false);
        var wash = M3BusinessVisualState.Sample(model, true, false, null, false);
        Check("VIS-WASH", wash.Washing && Mathf.Abs(wash.WashProgress - 0.25f) < 0.001f, "Wash phase is sampled, not advanced");
        var root = new GameObject("Receiver contract fixture");
        try
        {
            Animator animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("UI/ButtonAnim");
            animator.speed = 0.7f;
            var receiver = root.AddComponent<M3BusinessVisualReceiver>();
            receiver.Apply(new M3BusinessVisualState { Paused = true });
            receiver.Apply(new M3BusinessVisualState { Paused = true });
            Check("VIS-ANIM-PAUSE", animator.speed == 0f, "Repeated pause keeps speed zero");
            receiver.Apply(default);
            Check("VIS-ANIM-RESUME", Mathf.Abs(animator.speed - 0.7f) < 0.001f, "Resume restores original artist speed");
            var child = new GameObject("Working particles");
            child.transform.SetParent(root.transform, false);
            ParticleSystem particles = child.AddComponent<ParticleSystem>();
            var main = particles.main; main.playOnAwake = false; main.loop = true;
            typeof(M3BusinessVisualReceiver).GetField("workingParticles", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(receiver, new[] { particles });
            var active = new M3BusinessVisualState { Working = true };
            receiver.Apply(active); particles.Simulate(0.4f, true, false); particles.Play(true);
            active.Paused = true; receiver.Apply(active); float time = particles.time;
            receiver.Apply(active);
            Check("VIS-PARTICLE-PAUSE", particles.isPaused && Mathf.Abs(time - particles.time) < 0.001f, "Paused particle time preserved");
            active.Paused = false; receiver.Apply(active);
            Check("VIS-PARTICLE-RESUME", particles.isPlaying && Mathf.Abs(time - particles.time) < 0.001f, "Resume does not restart particle time");
            receiver.ResetPresentation();
            Check("VIS-RESET", !particles.isPlaying && !particles.isPaused && Mathf.Abs(animator.speed - 0.7f) < 0.001f, "Replay clears presentation and restores speed");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static void Check(string id, bool pass, string detail)
    {
        report.cases.Add(new Case { id = id, pass = pass, detail = detail ?? "" });
        if (pass) report.pass++; else report.fail++;
    }
    static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1];
        return null;
    }
}
