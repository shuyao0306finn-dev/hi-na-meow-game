using System;
using System.Collections.Generic;
using System.Linq;

namespace MeowKitchen
{
    internal sealed class CookbookRecipe
    {
        public readonly string Id, Name;
        public readonly Ingredient[] Fillings;

        public CookbookRecipe(int number, string name, params Ingredient[] fillings)
        {
            Id = $"P{number:00}";
            Name = name;
            Fillings = fillings;
        }
    }

    // Display data from the 2026-11-26 handoff, keyed to the game's existing ingredient enum.
    internal static class CookbookRecipes
    {
        internal const string Empty = "客人还没点单，先歇歇小爪爪喵！";
        internal const string Missing = "这页菜谱还在整理喵！";
        internal const string HeatTip = "10秒熟，15秒焦，熟了及时取喵！\n20秒会起火，拿灭火器按住F2秒灭火喵！";

        internal static readonly CookbookRecipe[] All =
        {
            new CookbookRecipe(1, "土豆丝", Ingredient.Potato),
            new CookbookRecipe(2, "街坊三拼", Ingredient.Potato, Ingredient.Ham, Ingredient.Floss),
            new CookbookRecipe(3, "草莓奶油", Ingredient.Strawberry, Ingredient.Cream),
            new CookbookRecipe(4, "巧克力奶油", Ingredient.Chocolate, Ingredient.Cream),
            new CookbookRecipe(5, "火腿碎", Ingredient.Ham),
            new CookbookRecipe(6, "肉松", Ingredient.Floss),
            new CookbookRecipe(7, "火腿土豆", Ingredient.Ham, Ingredient.Potato),
            new CookbookRecipe(8, "肉松土豆", Ingredient.Floss, Ingredient.Potato),
            new CookbookRecipe(9, "草莓酱", Ingredient.Strawberry),
            new CookbookRecipe(10, "巧克力碎", Ingredient.Chocolate),
            new CookbookRecipe(11, "双份奶油", Ingredient.Cream, Ingredient.Cream),
            new CookbookRecipe(12, "甜口三拼", Ingredient.Strawberry, Ingredient.Chocolate, Ingredient.Cream)
        };

        internal static CookbookRecipe Find(Ingredient[] fillings)
        {
            if (fillings == null) return null;
            var ordered = fillings.OrderBy(ingredient => ingredient).ToArray();
            return Array.Find(All, recipe => HasCompleteRecipe(recipe)&&recipe.Fillings.OrderBy(ingredient => ingredient).SequenceEqual(ordered));
        }

        internal static bool HasCompleteRecipe(CookbookRecipe recipe)=>recipe!=null&&recipe.Fillings!=null&&recipe.Fillings.Length>0&&
            recipe.Fillings.All(i=>Prep.TryGetValue(i,out var step)&&!string.IsNullOrWhiteSpace(step.key)&&!string.IsNullOrWhiteSpace(step.title)&&!string.IsNullOrWhiteSpace(step.instructions));

        static readonly Dictionary<Ingredient, (string key, string title, string instructions)> Prep =
            new Dictionary<Ingredient, (string, string, string)>
        {
            [Ingredient.Potato] = ("T", "做土豆丝", "空手取土豆 → 按住 F 2秒切丝 → 空白碗装生丝 → 短按 F 倒入炒锅 → 放下白碗 → 按住 F 2秒炒熟 → 空白碗取熟丝"),
            [Ingredient.Ham] = ("H", "切火腿碎", "空手取整段火腿 → 菜板上按住 F 2秒切碎 → 持空白碗短按 F 收料"),
            [Ingredient.Floss] = ("R", "装肉松", "持空白碗到肉松货位，短按 F 取1份"),
            [Ingredient.Strawberry] = ("J", "草莓变身", "空手取草莓 → 短按 F 放进神奇冰箱 → 按住 F 2秒加工 → 持空白碗短按 F 取酱"),
            [Ingredient.Cream] = ("C", "打发奶油", "在冷冻柜用空白碗接稀奶油 → 放好碗 → 拿搅拌器按住 F 2秒打发 → 放下工具 → 端起奶油白碗"),
            [Ingredient.Chocolate] = ("X", "切巧克力", "在冷冻柜空手取整块巧克力 → 菜板上按住 F 2秒切碎 → 持空白碗短按 F 收料")
        };

        internal static IEnumerable<string> RawIconKeys(CookbookRecipe recipe)
        {
            if(!HasCompleteRecipe(recipe))yield break;
            yield return "F";
            foreach (var filling in recipe.Fillings.Distinct()) yield return Prep[filling].key;
        }

        internal static IEnumerable<(string title, string instructions)> Steps(CookbookRecipe recipe)
        {
            if(!HasCompleteRecipe(recipe))yield break;
            yield return ("调糊烙饼", "陶土碗取粉 → 按住 F 2秒接水 → 放好碗 → 拿搅拌器，按住 F 搅匀（每份2秒）→ 放下搅拌器 → 端碗倒糊 → 放好碗。取粉、拿放和倒糊均短按 F。");
            yield return ("熟饼装盘", "空手取出熟饼 → 暂放台面 → 展开饼装进干净圆盘 → 放稳。需要洗盘时，空手对水槽短按 F，等2秒。");
            var seen = new Dictionary<Ingredient, int>();
            foreach (var filling in recipe.Fillings)
            {
                int total = Array.FindAll(recipe.Fillings, item => item == filling).Length;
                var prep = Prep[filling];
                seen.TryGetValue(filling, out int count);
                seen[filling] = ++count;
                string round = total > 1 ? $"（第{count}/{total}轮，每轮加完再取下一份）" : "";
                yield return (prep.title + round, prep.instructions);
                yield return ("加入盘内", "持白碗对准盘内展开的饼，短按 F 加入本轮小料。");
            }
            yield return ("对折交餐", "核对配料 → 对准盘内饼按 E 对折 → 放好空碗 → 短按 F 端盘，去出餐口短按 F 交付。双份交齐才结账。");
        }
    }
}
