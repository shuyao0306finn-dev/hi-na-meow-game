using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// M3-A1 交付契约：一张 <c>Resources/M3/selection-assets.json</c> 只做一件事——
    /// 把四个 <see cref="PlayerId"/> 映射到选猫预览图与正式选猫页的资源路径。
    ///
    /// 这里刻意不出现 CAT-P01 / Player01 之类的角色映射：四猫身份的唯一真源仍是
    /// D1 的 <c>asset-manifest.json</c>（CAT-P01..04 ↔ Player01..04 ↔ PlayerId），
    /// A1 只消费 <see cref="PlayerId"/>，不另建第二份角色表。
    ///
    /// 缺件不是加载失败：<see cref="delivered"/> / <see cref="formalPageDelivered"/> 为 false 时
    /// 契约照常装载，由 <see cref="CatSelectionView.PresentationReady"/> 报 false 并给出逐项可读诊断。
    /// </summary>
    [Serializable]
    public class M3SelectionPreview
    {
        /// <summary>PlayerId 的枚举名：Cow / Siamese / Tabby / OrangeWhite。</summary>
        public string player;
        /// <summary>Resources 下的 Sprite 路径，不带扩展名。</summary>
        public string previewResource;
        /// <summary>A1 是否已交付这张预览图。false 时页面显示文字占位，不生成猫图。</summary>
        public bool delivered;
    }

    [Serializable]
    public class M3SelectionAssets
    {
        public const string ResourcePath = "M3/selection-assets";
        public const string RequiredVersion = "1";
        public const string RequiredContract = "A1";

        public string version = RequiredVersion;
        public string contract = RequiredContract;

        /// <summary>正式选猫页 prefab 的 Resources 路径，不带扩展名。</summary>
        public string formalPageResource = "M3/CatSelectionPage";
        /// <summary>A1 正式页面交付就绪标记。false 时禁止正式确认。</summary>
        public bool formalPageDelivered;

        public M3SelectionPreview[] previews;

        /// <summary>
        /// 读取并做结构校验。结构错误（版本/合同/四 PlayerId/重名/空路径/repeats）返回 false；
        /// “未交付”标记本身不算结构错误——缺件必须留到页面上逐项说清楚。
        /// </summary>
        public static bool TryLoad(out M3SelectionAssets assets, out string[] errors)
        {
            assets = null;
            var issues = new List<string>();
            TextAsset text = null;
            try
            {
                text = Resources.Load<TextAsset>(ResourcePath);
            }
            catch (Exception error)
            {
                issues.Add("A1 配置读取异常：" + error.Message);
            }

            if (text == null)
            {
                if (issues.Count == 0)
                    issues.Add("缺少 A1 配置：Resources/" + ResourcePath + ".json（尚未交付）。");
                errors = issues.ToArray();
                return false;
            }

            M3SelectionAssets parsed = null;
            try
            {
                parsed = JsonUtility.FromJson<M3SelectionAssets>(text.text);
            }
            catch (Exception error)
            {
                issues.Add("A1 配置不是有效 JSON：" + error.Message);
            }

            if (parsed == null)
            {
                if (issues.Count == 0) issues.Add("A1 配置为空或格式不正确。");
                errors = issues.ToArray();
                return false;
            }

            parsed.Validate(issues);
            if (issues.Count > 0)
            {
                errors = issues.ToArray();
                return false;
            }

            assets = parsed;
            errors = Array.Empty<string>();
            return true;
        }

        void Validate(List<string> issues)
        {
            if (version != RequiredVersion)
                issues.Add("A1 配置版本应为 " + RequiredVersion + "，实际为 " + (version ?? "<空>") + "。");
            if (contract != RequiredContract)
                issues.Add("A1 配置 contract 应为 " + RequiredContract + "，实际为 " + (contract ?? "<空>") + "。");
            ValidateResourceKey(formalPageResource, "formalPageResource", issues);

            if (previews == null || previews.Length != 4)
            {
                issues.Add("A1 配置必须恰好包含四条 PlayerId 预览映射，实际 "
                    + (previews == null ? 0 : previews.Length) + " 条。");
                return;
            }

            var seen = new HashSet<PlayerId>();
            var seenPaths = new Dictionary<string, PlayerId>();
            for (int i = 0; i < previews.Length; i++)
            {
                M3SelectionPreview entry = previews[i];
                if (entry == null)
                {
                    issues.Add("A1 预览映射第 " + (i + 1) + " 条为空。");
                    continue;
                }

                // 只认枚举名本身。"0"、小写或前后空格即使能被 Enum.TryParse 解析也必须拒绝，
                // 否则交付表可能在无提示的情况下对到别的猫。
                PlayerId id;
                bool known = Enum.TryParse(entry.player, false, out id)
                    && IsValid(id)
                    && entry.player == id.ToString();
                if (!known)
                {
                    issues.Add("A1 预览映射第 " + (i + 1)
                        + " 条 player 必须写枚举名 Cow/Siamese/Tabby/OrangeWhite，实际："
                        + (entry.player ?? "<空>") + "。");
                    continue;
                }

                if (!seen.Add(id))
                    issues.Add("A1 预览映射重复 PlayerId：" + id + "。");

                if (!ValidateResourceKey(entry.previewResource, "预览 " + id, issues))
                    continue;

                PlayerId other;
                if (seenPaths.TryGetValue(entry.previewResource, out other))
                    issues.Add("A1 预览路径重复：" + entry.previewResource + " 同时映射到 "
                        + other + " 与 " + id + "。");
                else
                    seenPaths.Add(entry.previewResource, id);
            }

            foreach (PlayerId id in AllPlayerIds)
                if (!seen.Contains(id))
                    issues.Add("A1 预览映射缺少 PlayerId：" + id + "。");
        }

        /// <summary>
        /// Resources 相对 key 的硬性规则：不得为空/首尾空白，不得用反斜杠、绝对路径、
        /// Assets/ 或 Resources/ 前缀、..、驱动器或协议前缀，也不带扩展名。
        /// 交付人照这些条目就能直接修 JSON，不必先跑 Unity 猜错在哪。
        /// </summary>
        static bool ValidateResourceKey(string value, string label, List<string> issues)
        {
            if (string.IsNullOrEmpty(value))
            {
                issues.Add("A1 配置 " + label + " 不能为空。");
                return false;
            }

            bool ok = true;
            if (value.Trim() != value)
            {
                issues.Add("A1 配置 " + label + " 不能含首尾空白：\"" + value + "\"。");
                ok = false;
            }
            if (value.IndexOf('\\') >= 0)
            {
                issues.Add("A1 配置 " + label + " 必须用 / 分隔，不接受反斜杠路径：" + value + "。");
                ok = false;
            }
            if (value.StartsWith("/") || value.StartsWith("Assets/") ||
                value.StartsWith("Resources/") || Path.IsPathRooted(value))
            {
                issues.Add("A1 配置 " + label
                    + " 必须是 Resources 内的相对 key（不要 /、Assets/ 或 Resources/ 前缀）：" + value + "。");
                ok = false;
            }
            if (value.Contains(".."))
            {
                issues.Add("A1 配置 " + label + " 不得包含 ..：" + value + "。");
                ok = false;
            }
            if (value.IndexOf(':') >= 0)
            {
                issues.Add("A1 配置 " + label + " 不得包含驱动器或协议前缀：" + value + "。");
                ok = false;
            }
            if (Path.GetExtension(value).Length > 0)
            {
                issues.Add("A1 配置 " + label + " 不带扩展名：" + value + "。");
                ok = false;
            }
            return ok;
        }

        public static readonly PlayerId[] AllPlayerIds =
        {
            PlayerId.Cow, PlayerId.Siamese, PlayerId.Tabby, PlayerId.OrangeWhite,
        };

        public M3SelectionPreview FindPreview(PlayerId id)
        {
            if (previews == null) return null;
            for (int i = 0; i < previews.Length; i++)
            {
                M3SelectionPreview entry = previews[i];
                if (entry == null) continue;
                // 与 Validate 同一严格度：只认枚举名本身，"0" / 小写 / 带空格都不算映射，
                // 这样即使有人绕过 TryLoad 直接构造 assets，也不会把预览对到错误的猫。
                if (entry.player == id.ToString())
                    return entry;
            }
            return null;
        }

        /// <summary>
        /// 同一份 PlayerId → previewResource 映射供契约卡与正式页面共同使用。
        /// 返回 null 时 <paramref name="issue"/> 会说清是未交付、缺条目还是标记已交付却读不到 Sprite。
        /// </summary>
        public Sprite LoadPreviewSprite(PlayerId id, out string issue)
        {
            M3SelectionPreview entry = FindPreview(id);
            if (entry == null)
            {
                issue = "A1 预览缺映射：" + id + "（Resources/" + ResourcePath + "）。";
                return null;
            }
            if (!entry.delivered)
            {
                issue = "A1 预览未交付：" + id + "（Resources/" + entry.previewResource + "）。";
                return null;
            }

            Sprite sprite = null;
            try
            {
                sprite = Resources.Load<Sprite>(entry.previewResource);
            }
            catch (Exception error)
            {
                issue = "A1 预览读取异常：" + id + "（" + error.Message + "）。";
                return null;
            }
            if (sprite == null)
            {
                issue = "A1 预览标记已交付但读不到 Sprite：" + id
                    + "（Resources/" + entry.previewResource + "）。";
                return null;
            }

            issue = string.Empty;
            return sprite;
        }

        /// <summary>正式页面未标记交付时返回 null，并用可读文字说明路径与标记状态。</summary>
        public GameObject LoadFormalPage(out string issue)
        {
            if (!formalPageDelivered)
            {
                issue = "A1 正式选猫页未交付：Resources/" + formalPageResource + "（formalPageDelivered=false）。";
                return null;
            }

            GameObject prefab = null;
            try
            {
                prefab = Resources.Load<GameObject>(formalPageResource);
            }
            catch (Exception error)
            {
                issue = "A1 正式选猫页读取异常：" + error.Message;
                return null;
            }
            if (prefab == null)
            {
                issue = "A1 正式选猫页标记已交付但读不到 prefab：Resources/" + formalPageResource + "。";
                return null;
            }

            issue = string.Empty;
            return prefab;
        }

        static bool IsValid(PlayerId id)
        {
            return id == PlayerId.Cow || id == PlayerId.Siamese ||
                   id == PlayerId.Tabby || id == PlayerId.OrangeWhite;
        }
    }
}
