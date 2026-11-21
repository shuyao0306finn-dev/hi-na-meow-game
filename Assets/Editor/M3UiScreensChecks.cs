using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Asset and import checks for the three editable UI templates.</summary>
public static class M3UiScreensChecks
{
    public static void Run()
    {
        var checks = new List<string>();
        int failures = 0;
        Action<string, bool> check = (id, ok) =>
        {
            checks.Add(id + "," + (ok ? "PASS" : "FAIL"));
            if (!ok) failures++;
        };
        try
        {
            var production = Snapshot("Assets/Resources");
            GameObject[] pages = Generate();
            string[] issues;
            check("MAINMENU-STRUCTURE", M3MainMenuUiScaffold.Validate(pages[0], out issues));
            checks.AddRange(issues.Select(i => "  " + i));
            check("SETTINGS-STRUCTURE", M3SettingsUiScaffold.Validate(pages[1], out issues));
            checks.AddRange(issues.Select(i => "  " + i));
            check("TABLET-STRUCTURE", M3TabletUiScaffold.Validate(pages[2], out issues));
            checks.AddRange(issues.Select(i => "  " + i));
            foreach (GameObject page in pages)
            {
                if (page == null) continue;
                string id = page.name;
                Transform[] nodes = page.GetComponentsInChildren<Transform>(true);
                check(id + "-NO-MISSING-SCRIPTS", nodes.All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0));
                check(id + "-NO-PERSISTENT-CALLBACKS", page.GetComponentsInChildren<Button>(true).All(b => b.onClick.GetPersistentEventCount() == 0));
                check(id + "-TEXT-FONTS", page.GetComponentsInChildren<Text>(true).All(t => t.font != null));
                check(id + "-NO-COLLIDERS", page.GetComponentsInChildren<Collider>(true).Length == 0 && page.GetComponentsInChildren<Collider2D>(true).Length == 0);
                Animator[] animators = page.GetComponentsInChildren<Animator>(true);
                check(id + "-UNSCALED-ANIMATORS", animators.Length > 0 && animators.All(a => a.runtimeAnimatorController != null && a.updateMode == AnimatorUpdateMode.UnscaledTime && a.cullingMode == AnimatorCullingMode.AlwaysAnimate && !a.applyRootMotion));
                check(id + "-BUTTON-TRIGGERS", page.GetComponentsInChildren<Button>(true).All(ValidButton));
                foreach (AnimationClip clip in animators.SelectMany(a => a.runtimeAnimatorController.animationClips).Distinct())
                {
                    bool safe = AnimationUtility.GetAnimationEvents(clip).Length == 0;
                    foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                    {
                        bool pageClip = AssetDatabase.GetAssetPath(clip).StartsWith("Assets/M3/UI/Animation/", StringComparison.Ordinal);
                        if (pageClip) safe &= binding.path == "" &&
                            ((binding.type == typeof(CanvasGroup) && binding.propertyName == "m_Alpha") ||
                            (binding.type == typeof(Transform) && binding.propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal)));
                        else safe &= !binding.propertyName.Contains("Interactable") && !binding.propertyName.Contains("BlocksRaycasts") && !binding.propertyName.Contains("RaycastTarget");
                    }
                    check(id + "-" + clip.name + "-PRESENTATION-ONLY", safe);
                }
            }
            var generated = Snapshot("Assets/M3/UI");
            Generate();
            check("REGENERATE-RETAINS-EDITS-AND-GUIDS", Same(generated, Snapshot("Assets/M3/UI")));
            check("PRODUCTION-RESOURCES-UNCHANGED", Same(production, Snapshot("Assets/Resources")));
        }
        catch (Exception error) { check("EXCEPTION", false); checks.Add(error.ToString()); }
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-evidence-dir");
        if (index >= 0 && index + 1 < args.Length)
        {
            Directory.CreateDirectory(args[index + 1]);
            File.WriteAllLines(Path.Combine(args[index + 1], "ui-screens-checks.csv"), checks);
        }
        Debug.Log("M3_UI_SCREENS_CHECKS pass=" + checks.Count(c => c.EndsWith(",PASS", StringComparison.Ordinal)) + " fail=" + failures + "\n" + string.Join("\n", checks));
        if (failures > 0) throw new InvalidOperationException("UI screens asset validation failed");
    }

    static GameObject[] Generate()
    {
        return new[] { M3MainMenuUiScaffold.CreateOrLoad(), M3SettingsUiScaffold.CreateOrLoad(), M3TabletUiScaffold.CreateOrLoad() };
    }

    static bool ValidButton(Button button)
    {
        Animator animator = button.GetComponent<Animator>();
        var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
        if (button.transition != Selectable.Transition.Animation || button.targetGraphic == null || controller == null) return false;
        return new[] { "Normal", "Highlighted", "Pressed", "Selected", "Disabled" }.All(name => controller.parameters.Any(p => p.name == name && p.type == AnimatorControllerParameterType.Trigger));
    }

    static Dictionary<string, string> Snapshot(string folder)
    {
        var snapshot = new Dictionary<string, string>();
        using (var sha = System.Security.Cryptography.SHA256.Create())
            foreach (string path in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                snapshot[path] = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
        return snapshot;
    }

    static bool Same(Dictionary<string, string> before, Dictionary<string, string> after)
    {
        return before.Count == after.Count && before.All(p => after.ContainsKey(p.Key) && after[p.Key] == p.Value);
    }
}
