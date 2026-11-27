using System;
using System.Collections.Generic;
using UnityEngine;

namespace NiniUI.Cookbook
{
    [CreateAssetMenu(menuName = "妮妮UI/菜谱展示配置")]
    public sealed class CookbookCatalog : ScriptableObject
    {
        public TextAsset source;
        public List<CookbookRawBinding> rawIcons = new List<CookbookRawBinding>();
        [NonSerialized] CookbookDefinition definition;
        public CookbookDefinition Definition
        {
            get
            {
                if (definition == null && source) definition = JsonUtility.FromJson<CookbookDefinition>(source.text);
                return definition;
            }
        }
        public void Reload() { definition = null; }
        public Sprite RawIcon(string key) => rawIcons.Find(x => x.key == key)?.sprite;
        public string RawName(string key) => Definition?.rawIcons == null ? null : Array.Find(Definition.rawIcons, x => x.key == key)?.rawName;
        CookbookStepDefinition Step(string id) => Definition?.steps == null ? null : Array.Find(Definition.steps, x => x.stepId == id);

        public CookbookPlateView Build(CookbookOrderLine line)
        {
            var view = new CookbookPlateView();
            if (Definition == null || Definition.schemaVersion != 1 || Definition.recipes == null || Definition.rawIcons == null || line == null)
                return Missing(view, "No compatible display configuration or order line");
            var recipe = Array.Find(Definition.recipes, x => x.recipeId == line.recipeId);
            if (recipe == null) return Missing(view, "Unknown recipeId: " + line.recipeId);
            view.title = recipe.displayName;
            var groups = new List<CookbookFillingGroup>();
            if (line.hasTargetOverride || (line.targetFillings != null && line.targetFillings.Count > 0))
            {
                if (line.targetFillings == null || line.targetFillings.Count == 0)
                    return Missing(view, "Authoritative target list is empty");
                var seen = new HashSet<string>();
                foreach (var filling in line.targetFillings)
                {
                    if (filling == null || filling.count < 1 || !seen.Add(filling.key))
                        return Missing(view, "Invalid target filling count/key");
                    var module = Array.Find(Definition.recipes, r => r.fillingGroups != null &&
                        Array.Exists(r.fillingGroups, g => g.fillingKey == filling.key));
                    var group = module == null ? null : Array.Find(module.fillingGroups, g => g.fillingKey == filling.key);
                    if (group == null) return Missing(view, "Missing filling module: " + filling.key);
                    groups.Add(new CookbookFillingGroup { fillingKey = filling.key, stepId = group.stepId,
                        repeatCount = filling.count, afterEach = group.afterEach });
                }
                // If a host changes the recipe targets, name the actual target rather than a stale recipe title.
                if (!SameTargets(recipe.fillingGroups, line.targetFillings))
                {
                    var names = new List<string>();
                    foreach (var f in line.targetFillings)
                    {
                        var raw = Array.Find(Definition.rawIcons, x => x.key == f.key);
                        names.Add((raw == null ? f.key : raw.finalFillingName) + (f.count > 1 ? "×" + f.count : ""));
                    }
                    view.title = string.Join("·", names);
                }
            }
            else if (recipe.fillingGroups != null) groups.AddRange(recipe.fillingGroups);
            else return Missing(view, "Recipe has no filling modules");
            view.rawKeys.Add("F");
            if (!Append(view, "RCP-DOUGH", 1, 1) || !Append(view, "RCP-PLATE", 1, 1))
                return Missing(view, "Missing dough/plate steps");
            bool bowlInHand = false;
            foreach (var group in groups)
            {
                if (group.repeatCount < 1 || RawName(group.fillingKey) == null)
                    return Missing(view, "Missing raw mapping or invalid count: " + group.fillingKey);
                if (!view.rawKeys.Contains(group.fillingKey)) view.rawKeys.Add(group.fillingKey);
                for (int i = 1; i <= group.repeatCount; i++)
                {
                    if (!Append(view, group.stepId, i, group.repeatCount)) return Missing(view, "Missing step: " + group.stepId);
                    // Pure explanatory transition; never moves any real container.
                    if (bowlInHand && (group.fillingKey == "T" || group.fillingKey == "H" || group.fillingKey == "J" || group.fillingKey == "X"))
                        view.steps[view.steps.Count - 1].body = "放下空白碗，再空手取原料\n" + view.steps[view.steps.Count - 1].body;
                    if (!Append(view, group.afterEach, i, group.repeatCount)) return Missing(view, "Missing add step");
                    bowlInHand = true;
                }
            }
            if (!Append(view, "RCP-SERVE", 1, 1)) return Missing(view, "Missing serve step");
            view.valid = true;
            return view;
        }
        static bool SameTargets(CookbookFillingGroup[] expected, List<CookbookFilling> actual)
        {
            if (expected == null || expected.Length != actual.Count) return false;
            foreach (var e in expected)
                if (!actual.Exists(a => a.key == e.fillingKey && a.count == e.repeatCount)) return false;
            return true;
        }
        bool Append(CookbookPlateView view, string id, int iteration, int total)
        {
            var step = Step(id);
            if (step == null || step.lines == null || step.lines.Length == 0) return false;
            view.steps.Add(new CookbookStepView { id = id, title = step.title,
                body = string.Join("\n", step.lines), keyHint = KeyHint(id), repeatIndex = iteration, repeatTotal = total });
            return true;
        }
        static CookbookPlateView Missing(CookbookPlateView view, string reason)
        { view.valid = false; view.missingReason = reason; view.rawKeys.Clear(); view.steps.Clear(); return view; }
        // Visible concise control hints, distinct from the full implementation notes in source JSON.
        static string KeyHint(string id)
        {
            switch (id)
            {
                case "RCP-DOUGH": return "短按F拿放／倒糊 · 按住F接水2秒、搅拌每份2秒";
                case "RCP-PLATE": return "空手按F取饼／洗盘 · 洗盘等待2秒，已有净盘可直接用";
                case "RCP-T": return "按住F切／炒各2秒 · 收料、拿放短按F";
                case "RCP-H": case "RCP-X": return "空手取原料 · 按住F切2秒 · 空白碗按F收料";
                case "RCP-J": return "短按F放入 · 按住F加工2秒 · 空白碗按F取酱";
                case "RCP-C": return "空白碗取稀奶油 · 放好碗，拿搅拌器按住F打发2秒";
                case "RCP-R": return "端空白碗，对肉松货位短按F取1份";
                case "RCP-ADD": return "短按F加本轮1份 · 加完白碗变空，再做下一种";
                case "RCP-SERVE": return "按E对折 · 放下空碗后按F端盘／交付";
                default: return "";
            }
        }
    }
}
