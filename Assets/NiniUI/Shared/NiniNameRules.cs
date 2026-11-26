using System.Globalization;

namespace NiniUI.Shared
{
    public static class NiniNameRules
    {
        public const int MaximumVisibleCharacters = 10;
        public static int Count(string value) => StringInfo.ParseCombiningCharacters(value ?? "").Length;
        public static bool TryValidate(string value, out string normalized)
        {
            normalized = (value ?? "").Trim();
            if (normalized.Length == 0 || Count(normalized) > MaximumVisibleCharacters) return false;
            foreach (char c in value ?? "")
                if (char.IsControl(c) || c == '\u2028' || c == '\u2029' || char.GetUnicodeCategory(c) == UnicodeCategory.Format) return false;
            return true;
        }
    }

    // Session handoff only. The game's per-profile save system owns persistence.
    public static class NiniNameSession
    {
        public static string Boss { get; private set; } = "";
        public static string Shop { get; private set; } = "";
        public static bool Seed(string boss, string shop)
        {
            if (!NiniNameRules.TryValidate(boss, out var b) || !NiniNameRules.TryValidate(shop, out var s)) return false;
            Boss = b; Shop = s; return true;
        }
    }
}
