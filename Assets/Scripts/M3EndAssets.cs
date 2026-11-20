using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// M3-A2 交付契约：一张 <c>Resources/M3/end-assets.json</c> 只描述正式结束页 prefab 的位置
    /// 与交付标记。A2 正式页未交付时，契约照常装载，<see cref="EndShiftView.PresentationReady"/>
    /// 保持 false 并给出逐项诊断；程序侧仍保留可操作的合同壳，不把壳当正式美术。
    /// </summary>
    [Serializable]
    public class M3EndAssets
    {
        public const string ResourcePath = "M3/end-assets";
        public const string RequiredVersion = "1";
        public const string RequiredContract = "A2";

        public string version = RequiredVersion;
        public string contract = RequiredContract;

        /// <summary>正式结束页 prefab 的 Resources 路径，不带扩展名。</summary>
        public string formalPageResource = "M3/EndShiftPage";
        /// <summary>A2 正式页面交付标记。当前接口文件固定为 false，缺件不能冒充就绪。</summary>
        public bool formalPageDelivered;

        /// <summary>
        /// 读取并严格校验 A2 配置。结构错误（版本/合同/资源 key/交付标记缺失）返回 false；
        /// <c>formalPageDelivered=false</c> 是合法的未交付状态，不算加载失败。
        /// </summary>
        public static bool TryLoad(out M3EndAssets assets, out string[] issues)
        {
            assets = null;
            var problems = new List<string>();
            TextAsset text = null;
            try
            {
                text = Resources.Load<TextAsset>(ResourcePath);
            }
            catch (Exception error)
            {
                problems.Add("A2 配置读取异常：" + error.Message);
            }

            if (text == null)
            {
                if (problems.Count == 0)
                    problems.Add("缺少 A2 配置：Resources/" + ResourcePath + ".json（尚未交付）。");
                issues = problems.ToArray();
                return false;
            }

            M3EndAssets parsed = null;
            try
            {
                parsed = JsonUtility.FromJson<M3EndAssets>(text.text);
            }
            catch (Exception error)
            {
                problems.Add("A2 配置不是有效 JSON：" + error.Message);
            }

            if (parsed == null)
            {
                if (problems.Count == 0) problems.Add("A2 配置为空或格式不正确。");
                issues = problems.ToArray();
                return false;
            }

            parsed.Validate(text.text, problems);
            if (problems.Count > 0)
            {
                issues = problems.ToArray();
                return false;
            }

            assets = parsed;
            issues = Array.Empty<string>();
            return true;
        }

        void Validate(string rawJson, List<string> issues)
        {
            if (version != RequiredVersion)
                issues.Add("A2 配置版本应为 " + RequiredVersion + "，实际为 " + (version ?? "<空>") + "。");
            if (contract != RequiredContract)
                issues.Add("A2 配置 contract 应为 " + RequiredContract + "，实际为 " + (contract ?? "<空>") + "。");

            if (!HasJsonField(rawJson, "version"))
                issues.Add("A2 配置缺少显式 version 字段。");
            if (!HasJsonField(rawJson, "contract"))
                issues.Add("A2 配置缺少显式 contract 字段。");
            if (!HasJsonField(rawJson, "formalPageResource"))
                issues.Add("A2 配置缺少 formalPageResource 字段。");
            if (!HasJsonField(rawJson, "formalPageDelivered"))
                issues.Add("A2 配置缺少 formalPageDelivered 交付标记；该标记必须显式写出。");

            ValidateResourceKey(formalPageResource, issues);
        }

        static bool HasJsonField(string rawJson, string field)
        {
            return !string.IsNullOrEmpty(rawJson) &&
                   rawJson.IndexOf("\"" + field + "\"", StringComparison.Ordinal) >= 0;
        }

        /// <summary>正式页面未标记交付时返回 null，并用可读文字说明路径与标记状态。</summary>
        public GameObject LoadFormalPage(out string issue)
        {
            if (!formalPageDelivered)
            {
                issue = "A2 正式结束页未交付：Resources/" + formalPageResource + "（formalPageDelivered=false）。";
                return null;
            }

            GameObject prefab = null;
            try
            {
                prefab = Resources.Load<GameObject>(formalPageResource);
            }
            catch (Exception error)
            {
                issue = "A2 正式结束页读取异常：" + error.Message;
                return null;
            }
            if (prefab == null)
            {
                issue = "A2 正式结束页标记已交付但读不到 prefab：Resources/" + formalPageResource + "。";
                return null;
            }

            issue = string.Empty;
            return prefab;
        }

        /// <summary>
        /// A2 正式结束页的结构合同。D3 的结束页与将来的 M3D3Build 正式门共用这一份校验，
        /// 避免 Editor 与运行时各写一套节点名。校验只读 prefab/实例，不修改节点。
        ///
        /// 两个结束态都由同一张正式页承接，必需且全页唯一：
        ///   AwaitPanel（RectTransform）→ AwaitMessage / AwaitRank（Text）；
        ///   EndOptionsPanel（RectTransform）→ DayMessage / ShopName / RankMessage（Text），
        ///   ReviewsButton / RankingButton / ReplayButton / QuitButton（各为不同 Button）。
        /// 各必需节点还必须位于对应面板下；两个面板本身不得互为祖先/后代，必须分居两棵
        /// 互不嵌套的子树（建议同一父节点下的兄弟），否则一态切显时父级隐藏会连带吞掉另一态。
        /// Status 为可选 Text；存在时也必须唯一。
        /// 整棵子树不得含 Collider、Collider2D、Canvas 或 CanvasScaler。四个按钮必须是
        /// UI/Button 同款结构：同节点 Image + Button，targetGraphic 指向该 Image，
        /// 并带非空 Animator controller。
        /// </summary>
        public static bool ValidateFormalPage(GameObject page, out string[] issues)
        {
            var problems = new List<string>();
            if (page == null)
            {
                issues = new[] { "A2 正式结束页为空。" };
                return false;
            }

            if (!(page.transform is RectTransform))
                problems.Add("A2 正式结束页根节点缺少 RectTransform，不能作为 uGUI 页面使用。");

            int colliders = page.GetComponentsInChildren<Collider>(true).Length
                + page.GetComponentsInChildren<Collider2D>(true).Length;
            if (colliders > 0)
                problems.Add("A2 正式结束页含 " + colliders + " 个 Collider；整棵子树不得带 Collider。");

            int canvases = page.GetComponentsInChildren<Canvas>(true).Length;
            if (canvases > 0)
                problems.Add("A2 正式结束页自带 Canvas×" + canvases + "；必须装进现有唯一 Canvas。");

            int scalers = page.GetComponentsInChildren<CanvasScaler>(true).Length;
            if (scalers > 0)
                problems.Add("A2 正式结束页自带 CanvasScaler×" + scalers + "；缩放沿用现有 1440×900 + Expand。");

            Transform root = page.transform;
            Transform awaitPanel = RequirePanel(root, "AwaitPanel", problems);
            Transform endOptionsPanel = RequirePanel(root, "EndOptionsPanel", problems);
            if (awaitPanel != null && endOptionsPanel != null &&
                (awaitPanel.IsChildOf(endOptionsPanel) || endOptionsPanel.IsChildOf(awaitPanel)))
            {
                problems.Add("A2 正式结束页 AwaitPanel 与 EndOptionsPanel 不得互为祖先/后代；两个面板必须分居两棵互不嵌套的子树（建议同一父节点下的兄弟），否则切态时父级隐藏会连带吞掉另一态整页。");
            }

            if (awaitPanel != null)
            {
                RequireTextIn(root, awaitPanel, "AwaitPanel", "AwaitMessage", problems);
                RequireTextIn(root, awaitPanel, "AwaitPanel", "AwaitRank", problems);
            }

            if (endOptionsPanel != null)
            {
                RequireTextIn(root, endOptionsPanel, "EndOptionsPanel", "DayMessage", problems);
                RequireTextIn(root, endOptionsPanel, "EndOptionsPanel", "ShopName", problems);
                RequireTextIn(root, endOptionsPanel, "EndOptionsPanel", "RankMessage", problems);

                Button reviews = RequireButtonIn(root, endOptionsPanel, "EndOptionsPanel", "ReviewsButton", problems);
                Button ranking = RequireButtonIn(root, endOptionsPanel, "EndOptionsPanel", "RankingButton", problems);
                Button replay = RequireButtonIn(root, endOptionsPanel, "EndOptionsPanel", "ReplayButton", problems);
                Button quit = RequireButtonIn(root, endOptionsPanel, "EndOptionsPanel", "QuitButton", problems);
                ValidateDistinctButtons(problems, reviews, ranking, replay, quit);
            }

            ValidateOptionalStatus(root, problems);

            issues = problems.ToArray();
            return problems.Count == 0;
        }

        static Transform RequirePanel(Transform root, string name, List<string> problems)
        {
            Transform node = FindUnique(root, name, problems);
            if (node == null) return null;
            if (!(node is RectTransform))
                problems.Add("A2 正式结束页面板 " + name + " 必须是 RectTransform。");
            return node;
        }

        static Text RequireTextIn(Transform page, Transform panel, string panelName, string name,
            List<string> problems)
        {
            Transform node = FindUnique(page, name, problems);
            if (node == null) return null;
            if (!node.IsChildOf(panel))
            {
                problems.Add("A2 正式结束页节点 " + name + " 必须位于 " + panelName + " 下。");
                return null;
            }
            Text text = node.GetComponent<Text>();
            if (text == null)
            {
                problems.Add("A2 正式结束页节点 " + name + " 缺 Text。");
                return null;
            }
            return text;
        }

        static void ValidateOptionalStatus(Transform root, List<string> problems)
        {
            var found = new List<Transform>();
            CollectDeep(root, "Status", found);
            if (found.Count > 1)
                problems.Add("A2 正式结束页节点 Status 重名×" + found.Count + "；存在时必须全页唯一。");
            else if (found.Count == 1 && found[0].GetComponent<Text>() == null)
                problems.Add("A2 正式结束页可选节点 Status 缺 Text。");
        }

        static Button RequireButtonIn(Transform page, Transform panel, string panelName, string name,
            List<string> problems)
        {
            Transform node = FindUnique(page, name, problems);
            if (node == null) return null;
            if (!node.IsChildOf(panel))
            {
                problems.Add("A2 正式结束页按钮 " + name + " 必须位于 " + panelName + " 下。");
                return null;
            }

            Button button = node.GetComponent<Button>();
            if (button == null)
            {
                problems.Add("A2 正式结束页节点 " + name + " 缺 Button。");
                return null;
            }

            Image image = node.GetComponent<Image>();
            if (image == null)
                problems.Add("A2 正式结束页按钮 " + name + " 缺同节点 Image（应沿用 UI/Button）。");
            else if (button.targetGraphic != image)
                problems.Add("A2 正式结束页按钮 " + name + " 的 targetGraphic 必须指向同节点 Image。");

            Animator animator = node.GetComponent<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null)
                problems.Add("A2 正式结束页按钮 " + name + " 缺 Animator controller（应沿用 UI/Button 的 ButtonAnim）。");

            // prefab 序列化的 persistent listener 不会被运行时 RemoveAllListeners 清掉，
            // 交件若预绑 OnClick，点击会同时执行交件回调和本程序的唯一绑定。这里直接拒收。
            if (button.onClick.GetPersistentEventCount() != 0)
                problems.Add("A2 正式结束页按钮 " + name + " 预绑了持久 OnClick 回调（×"
                    + button.onClick.GetPersistentEventCount()
                    + "）；四个按钮必须由运行时唯一绑定，交件 prefab 不得带持久监听。");

            return button;
        }

        static void ValidateDistinctButtons(List<string> problems, params Button[] buttons)
        {
            string[] names = { "ReviewsButton", "RankingButton", "ReplayButton", "QuitButton" };
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                for (int j = i + 1; j < buttons.Length; j++)
                {
                    if (buttons[j] == null || buttons[i] != buttons[j]) continue;
                    problems.Add("A2 正式结束页按钮共用同一 Button：" + names[i] + " / " + names[j] + "。");
                }
            }
        }

        static Transform FindUnique(Transform root, string name, List<string> problems)
        {
            var found = new List<Transform>();
            CollectDeep(root, name, found);
            if (found.Count == 0)
            {
                problems.Add("A2 正式结束页缺少唯一节点 " + name + "。");
                return null;
            }
            if (found.Count > 1)
            {
                problems.Add("A2 正式结束页节点 " + name + " 重名×" + found.Count + "，必须全页唯一。");
                return null;
            }
            return found[0];
        }

        static void CollectDeep(Transform root, string name, List<Transform> found)
        {
            if (root == null) return;
            if (root.name == name) found.Add(root);
            for (int i = 0; i < root.childCount; i++)
                CollectDeep(root.GetChild(i), name, found);
        }

        static void ValidateResourceKey(string value, List<string> issues)
        {
            if (string.IsNullOrEmpty(value))
            {
                issues.Add("A2 配置 formalPageResource 不能为空。");
                return;
            }
            if (value.Trim() != value)
                issues.Add("A2 配置 formalPageResource 不能含首尾空白：\"" + value + "\"。");
            if (value.IndexOf('\\') >= 0)
                issues.Add("A2 配置 formalPageResource 必须用 / 分隔：" + value + "。");
            if (value.StartsWith("/") || value.StartsWith("Assets/") ||
                value.StartsWith("Resources/") || Path.IsPathRooted(value))
                issues.Add("A2 配置 formalPageResource 必须是 Resources 内的相对 key（不要 /、Assets/ 或 Resources/ 前缀）：" + value + "。");
            if (value.Contains(".."))
                issues.Add("A2 配置 formalPageResource 不得包含 ..：" + value + "。");
            if (value.IndexOf(':') >= 0)
                issues.Add("A2 配置 formalPageResource 不得包含驱动器或协议前缀：" + value + "。");
            if (Path.GetExtension(value).Length > 0)
                issues.Add("A2 配置 formalPageResource 不带扩展名：" + value + "。");
        }
    }
}
