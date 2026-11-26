using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    public enum FormalCakeState
    {
        None,
        Wet,
        Spread,
        Bubble,
        Cooked,
        Burnt,
        Folded,
    }

    /// <summary>
    /// D1 准备期：正式资源清单到既有 KitchenWorld 语义的适配层。
    /// 只消费 M3AssetManifest/PlayerId；不定义另一套 schema，也不生成占位世界。
    /// </summary>
    public partial class KitchenWorld
    {
        public const string FormalHandAnchorName = "FormalHandAnchor";

        public bool formalReady;
        public M3AssetManifest formalAssets;
        public GameObject formalWorldRoot;
        public GameObject formalRoom;
        public Transform formalSelectionOutline;
        public GameObject formalPlayerRoot;
        public GameObject formalPlayerVisual;
        public GameObject formalCustomerRoot;
        public GameObject formalCustomerVisual;
        public Transform formalHandBone;
        public Transform formalSupplyRoot;
        public Transform formalPaymentRoot;
        public Transform formalEffectRoot;
        public CharacterController formalController;
        public string[] formalBindingIssues = Array.Empty<string>();

        public void BuildDiagnosticHost()
        {
            chineseFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 30);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.7f, .74f, .72f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.88f, .88f, .79f);
            RenderSettings.fogDensity = .013f;

            if (sunLight == null)
            {
                GameObject sunGo = new GameObject("Formal host light");
                sunGo.transform.SetParent(transform, false);
                sunLight = sunGo.AddComponent<Light>();
                sunLight.type = LightType.Directional;
                sunLight.transform.rotation = Quaternion.Euler(48, -30, 0);
                sunLight.intensity = SunIntensityOn;
                sunLight.shadows = LightShadows.Soft;
                sunLight.color = new Color(1, .94f, .83f);
            }

            if (cameraView == null)
            {
                GameObject cameraGo = new GameObject("Formal host camera");
                cameraGo.transform.SetParent(transform, false);
                cameraView = cameraGo.AddComponent<Camera>();
                cameraView.tag = "MainCamera";
                cameraView.fieldOfView = 58;
                cameraView.nearClipPlane = .1f;
                cameraView.farClipPlane = 70;
                cameraView.backgroundColor = new Color(.79f, .84f, .79f);
                cameraView.clearFlags = CameraClearFlags.SolidColor;
                cameraGo.AddComponent<AudioListener>();
            }
        }

        public bool TryBindFormalWorld(M3AssetManifest assets, out string[] missing)
        {
            var issues = new List<string>();
            ResetFormalBinding();

            if (assets == null)
            {
                issues.Add("manifest:null");
                return FailBinding(issues, out missing);
            }

            formalAssets = assets;
            ValidateManifest(assets, issues);
            if (issues.Count > 0) return FailBinding(issues, out missing);

            GameObject root = new GameObject("Formal world");
            root.transform.SetParent(transform, false);
            formalWorldRoot = root;

            try
            {
                BuildFormalWorldObjects(assets, issues);
            }
            catch (Exception error)
            {
                issues.Add("bind_exception:" + error.Message);
            }

            if (issues.Count > 0) return FailBinding(issues, out missing);

            formalBindingIssues = Array.Empty<string>();
            formalReady = true;
            missing = Array.Empty<string>();
            return true;
        }

        public bool TryReplaceFormalPlayer(PlayerId id, out string issue)
        {
            issue = null;
            if (formalPlayerRoot == null || formalAssets == null)
            {
                issue = "formal_player:not_bound";
                return false;
            }

            string role = "player." + id;
            M3AssetRecord record = formalAssets.FindByRole(role);
            GameObject prefab;
            if (!TryLoadRecordPrefab(formalAssets, record, role, out prefab, out issue)) return false;

            GameObject replacement = Instantiate(prefab, formalPlayerRoot.transform, false);
            replacement.name = "Formal player visual " + id;
            ApplyRecordTransform(replacement.transform, record);
            DisableColliders(replacement);

            Transform bone = FindHandBone(replacement.transform, record.handBonePath);
            if (bone == null)
            {
                DestroyNow(replacement);
                issue = role + ":handBonePath_not_found(" + (record.handBonePath ?? "") + ")";
                return false;
            }

            Transform anchor = new GameObject(FormalHandAnchorName).transform;
            anchor.SetParent(bone, false);
            anchor.localPosition = Vector3.zero;
            anchor.localRotation = Quaternion.identity;
            anchor.localScale = Vector3.one;

            GameObject previous = formalPlayerVisual;
            Transform previousAnchor = heldAnchor;
            formalPlayerVisual = replacement;
            catVisual = replacement;
            formalHandBone = bone;
            heldAnchor = anchor;
            if (previousAnchor != null)
            {
                for (int i = previousAnchor.childCount - 1; i >= 0; i--)
                    previousAnchor.GetChild(i).SetParent(anchor, true);
            }
            if (previous != null) DestroyNow(previous);
            SetLayerRecursive(formalPlayerRoot, 2);
            return true;
        }

        /// <summary>M4-D1：只切换顾客实体根的显隐；PreOpen 不创建订单顾客 visual。</summary>
        public bool SetFormalCustomerVisible(bool visible)
        {
            if (formalCustomerRoot == null) return false;
            if (formalCustomerRoot.activeSelf != visible) formalCustomerRoot.SetActive(visible);
            return true;
        }

        /// <summary>实体根固定；三张订单只替换当前顾客的 visual 子节点。</summary>
        public bool TrySetFormalCustomer(OrderDef order, out string issue)
        {
            issue = null;
            if (formalCustomerRoot == null || formalAssets == null)
            {
                issue = "formal_customer:not_bound";
                return false;
            }
            if (order == null) return true;

            int orderIndex = IndexOfOrder(order);
            if (orderIndex < 0 || orderIndex > 2)
            {
                issue = "customer:unknown_order(" + order.id + ")";
                return false;
            }

            string role = "customer.Customer" + (orderIndex + 1).ToString("00");
            M3AssetRecord record = formalAssets.FindByRole(role);
            GameObject prefab;
            if (!TryLoadRecordPrefab(formalAssets, record, role, out prefab, out issue)) return false;

            GameObject replacement = Instantiate(prefab, formalCustomerRoot.transform, false);
            replacement.name = "Formal customer visual " + (orderIndex + 1).ToString("00");
            replacement.transform.localPosition = Vector3.zero;
            replacement.transform.localRotation = Quaternion.identity;
            replacement.transform.localScale = record.localScale;
            DisableColliders(replacement);

            GameObject previous = formalCustomerVisual;
            formalCustomerVisual = replacement;
            customerRoot = formalCustomerRoot.transform;
            if (previous != null) DestroyNow(previous);
            return true;
        }

        public GameObject TryCreateFormalItemVisual(Item item, Transform parent, Vector3 localPosition,
            FormalCakeState cakeState, out string issue)
        {
            issue = null;
            if (item == null)
            {
                issue = "item:null";
                return null;
            }

            string role = FormalItemRole(item, cakeState);
            M3AssetRecord record = formalAssets.FindByRole(role);
            GameObject prefab;
            if (!TryLoadRecordPrefab(formalAssets, record, role, out prefab, out issue)) return null;

            GameObject root = new GameObject(item.Name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            GameObject visual = Instantiate(prefab, root.transform, false);
            visual.name = role;
            ApplyRecordTransform(visual.transform, record);
            DisableColliders(visual);

            if (item.kind == Kind.FoldedCake && item.burnt)
            {
                M3AssetRecord burntRecord = formalAssets.FindByRole("cake.burnt");
                GameObject burntPrefab;
                string burntIssue;
                if (!TryLoadRecordPrefab(formalAssets, burntRecord, "cake.burnt", out burntPrefab, out burntIssue))
                {
                    DestroyNow(root);
                    issue = burntIssue;
                    return null;
                }
                GameObject burntVisual = Instantiate(burntPrefab, root.transform, false);
                burntVisual.name = "cake.burnt overlay for folded cake";
                ApplyRecordTransform(burntVisual.transform, burntRecord);
                DisableColliders(burntVisual);
            }

            if (item.kind == Kind.Plate)
            {
                for (int i = 0; i < item.cakes.Count; i++)
                {
                    Item cake = item.cakes[i];
                    Vector3 cakePosition = item.cakes.Count == 1
                        ? Vector3.zero
                        : new Vector3((i - .5f) * .52f, .05f, 0);
                    FormalCakeState state = cake != null && cake.kind == Kind.FoldedCake
                        ? FormalCakeState.Folded
                        : cake != null && cake.burnt ? FormalCakeState.Burnt : FormalCakeState.Cooked;
                    string cakeIssue;
                    GameObject cakeVisual = TryCreateFormalItemVisual(cake, root.transform, cakePosition, state, out cakeIssue);
                    if (cakeVisual == null)
                    {
                        DestroyNow(root);
                        issue = cakeIssue;
                        return null;
                    }
                    if (item.cakes.Count > 1) cakeVisual.transform.localScale = Vector3.one * .72f;
                }
            }

            for (int i = 0; i < item.contents.Count; i++)
            {
                string fillingRole = "filling." + item.contents[i];
                string fillingIssue;
                GameObject filling = CreateFormalVisual(fillingRole, visual.transform,
                    Vector3.zero, Quaternion.identity, true, out fillingIssue);
                if (filling == null)
                {
                    DestroyNow(root);
                    issue = fillingIssue;
                    return null;
                }
            }

            return root;
        }

        public GameObject CreateFormalVisual(string role, Transform parent, Vector3 localPosition,
            Quaternion localRotation, bool disableColliders, out string issue)
        {
            issue = null;
            M3AssetRecord record = formalAssets.FindByRole(role);
            GameObject prefab;
            if (!TryLoadRecordPrefab(formalAssets, record, role, out prefab, out issue)) return null;

            GameObject container = new GameObject("Formal " + role);
            container.transform.SetParent(parent, false);
            container.transform.localPosition = localPosition;
            container.transform.localRotation = localRotation;
            container.transform.localScale = Vector3.one;

            GameObject visual = Instantiate(prefab, container.transform, false);
            visual.name = role;
            ApplyRecordTransform(visual.transform, record);
            if (disableColliders) DisableColliders(visual);
            return container;
        }

        public void ResetFormalBinding()
        {
            formalReady = false;
            formalAssets = null;
            stations.Clear();
            cat = null;
            catVisual = null;
            heldAnchor = null;
            viewRoot = null;
            foodRoot = null;
            washRoot = null;
            customerRoot = null;
            formalHandBone = null;
            formalController = null;
            formalPlayerRoot = null;
            formalPlayerVisual = null;
            formalCustomerRoot = null;
            formalCustomerVisual = null;
            door = null;
            formalSupplyRoot = null;
            formalPaymentRoot = null;
            formalEffectRoot = null;
            formalRoom = null;
            if (formalSelectionOutline != null)
            {
                DestroyNow(formalSelectionOutline.gameObject);
                formalSelectionOutline = null;
            }
            if (formalWorldRoot != null)
            {
                DestroyNow(formalWorldRoot);
                formalWorldRoot = null;
            }
        }

        void BuildFormalWorldObjects(M3AssetManifest assets, List<string> issues)
        {
            M3AssetRecord roomRecord = assets.FindByRole("world.room");
            GameObject roomPrefab;
            string roomIssue;
            if (!TryLoadRecordPrefab(assets, roomRecord, "world.room", out roomPrefab, out roomIssue))
            {
                issues.Add(roomIssue);
                return;
            }
            if (!NearlyIdentity(roomRecord.localPosition, roomRecord.localEulerAngles, roomRecord.localScale))
            {
                issues.Add("world.room:non_identity_transform_rejected");
                return;
            }
            formalRoom = Instantiate(roomPrefab, formalWorldRoot.transform, false);
            formalRoom.name = "Formal room";
            ApplyRecordTransform(formalRoom.transform, roomRecord);

            for (int i = 0; i < assets.stations.Length; i++)
            {
                M3StationBinding binding = assets.stations[i];
                if (binding == null) continue;
                Spot spot;
                if (!TryParseSpot(binding.spot, out spot)) continue;
                BuildFormalStation(assets, binding, spot, issues);
            }

            BuildFormalDirtyPlates(assets, issues);
            BuildFormalPlayer(assets, issues);
            BuildFormalCustomerEntity(assets, issues);
            if (issues.Count > 0) return;

            viewRoot = new GameObject("Formal runtime items").transform;
            viewRoot.SetParent(formalWorldRoot.transform, false);
            foodRoot = new GameObject("Formal runtime pan content").transform;
            foodRoot.SetParent(formalWorldRoot.transform, false);
            washRoot = new GameObject("Formal runtime wash effect").transform;
            washRoot.SetParent(formalWorldRoot.transform, false);
            formalEffectRoot = new GameObject("Formal runtime effects").transform;
            formalEffectRoot.SetParent(formalWorldRoot.transform, false);
            formalSupplyRoot = new GameObject("Formal runtime supply box").transform;
            formalSupplyRoot.SetParent(formalWorldRoot.transform, false);
            formalPaymentRoot = new GameObject("Formal runtime payment").transform;
            formalPaymentRoot.SetParent(formalWorldRoot.transform, false);
            BuildFormalSelectionOutline();
            BuildDoorInteractable(formalWorldRoot.transform);
        }

        void BuildFormalStation(M3AssetManifest assets, M3StationBinding binding, Spot spot, List<string> issues)
        {
            string expectedRole = "station." + spot;
            M3AssetRecord record = assets.FindByRole(expectedRole);
            if (record == null)
            {
                issues.Add(expectedRole + ":asset_missing(" + (binding.assetId ?? "") + ")");
                return;
            }
            if (record.assetId != binding.assetId)
            {
                issues.Add(expectedRole + ":asset_binding_mismatch(" + record.assetId + ")");
                return;
            }

            GameObject prefab;
            string issue;
            if (!TryLoadRecordPrefab(assets, record, expectedRole, out prefab, out issue))
            {
                issues.Add(issue);
                return;
            }

            GameObject entity = new GameObject("Formal station " + spot);
            entity.transform.SetParent(formalWorldRoot.transform, false);
            entity.transform.localPosition = binding.localPosition;
            entity.transform.localRotation = Quaternion.Euler(binding.localEulerAngles);
            entity.transform.localScale = Vector3.one;

            GameObject visual = Instantiate(prefab, entity.transform, false);
            visual.name = expectedRole;
            ApplyRecordTransform(visual.transform, record);

            Collider[] colliders = visual.GetComponentsInChildren<Collider>(false);
            bool hasUsableCollider = false;
            for (int i = 0; i < colliders.Length; i++)
            {
                if (!colliders[i].enabled) continue;
                hasUsableCollider = true;
                if (colliders[i].gameObject.layer == 2)
                {
                    issues.Add(expectedRole + ":collider_on_ignore_raycast_layer");
                    break;
                }
            }
            if (!hasUsableCollider) issues.Add(expectedRole + ":prefab_collider_missing");

            StationTarget target = entity.AddComponent<StationTarget>();
            target.spot = spot;
            target.title = spot.ToString();
            target.formalBinding = true;
            target.approachPosition = formalWorldRoot.transform.TransformPoint(
                binding.localPosition - binding.stationForward * binding.approachDistance);
            target.stationForward = formalWorldRoot.transform.TransformDirection(binding.stationForward);
            target.counterHeight = binding.counterHeight;
            target.counterDepth = binding.counterDepth;
            target.approachDistance = binding.approachDistance;
            stations[spot] = target;
        }

        void BuildFormalDirtyPlates(M3AssetManifest assets, List<string> issues)
        {
            StationTarget sink;
            if (!stations.TryGetValue(Spot.DishSink, out sink))
            {
                issues.Add("world.dirtyPlate:sink_binding_missing");
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                string role = "world.dirtyPlate." + (i + 1).ToString("00");
                Vector3 local = new Vector3(
                    -.15f + (i % 2) * .26f,
                    sink.counterHeight + .12f + (i / 2) * .03f,
                    -.1f + (i / 2) * .16f);
                string issue;
                GameObject plate = CreateFormalVisual(role, sink.transform, local, Quaternion.identity, false, out issue);
                if (plate == null)
                {
                    issues.Add(issue);
                    return;
                }
                plate.name = "Dirty plate " + (i + 1);
            }
        }

        void BuildFormalPlayer(M3AssetManifest assets, List<string> issues)
        {
            formalPlayerRoot = new GameObject("Formal player movement root");
            formalPlayerRoot.transform.SetParent(formalWorldRoot.transform, false);
            formalPlayerRoot.transform.position = StartPosition;
            formalPlayerRoot.transform.rotation = Quaternion.identity;

            string issue;
            if (!TryReplaceFormalPlayer(PlayerId.OrangeWhite, out issue))
            {
                issues.Add(issue);
                return;
            }

            formalController = formalPlayerRoot.AddComponent<CharacterController>();
            formalController.height = 1.55f;
            formalController.center = Vector3.up * .8f;
            formalController.radius = .28f;
            formalController.stepOffset = .22f;
            cat = formalPlayerRoot.transform;
            SetLayerRecursive(formalPlayerRoot, 2);
        }

        void BuildFormalCustomerEntity(M3AssetManifest assets, List<string> issues)
        {
            M3AssetRecord first = assets.FindByRole("customer.Customer01");
            formalCustomerRoot = new GameObject("Formal customer entity");
            formalCustomerRoot.transform.SetParent(formalWorldRoot.transform, false);
            formalCustomerRoot.transform.localPosition = first == null ? Vector3.zero : first.localPosition;
            formalCustomerRoot.transform.localRotation = first == null ? Quaternion.identity : Quaternion.Euler(first.localEulerAngles);
            customerRoot = formalCustomerRoot.transform;
            // M4-D1：顾客 visual 延迟到 TryOpenDoor 后的 RefreshFormalVisuals 才创建。
            formalCustomerRoot.SetActive(false);
        }

        void ValidateManifest(M3AssetManifest assets, List<string> issues)
        {
            try
            {
                M3AssetIssue[] validation = assets.Validate(null);
                if (validation != null)
                {
                    for (int i = 0; i < validation.Length; i++)
                        if (validation[i] != null) issues.Add(validation[i].ToString());
                }
            }
            catch (Exception error)
            {
                issues.Add("manifest_validate_exception:" + error.Message);
            }

            for (int i = 0; i < M3AssetRequirements.All.Length; i++)
            {
                string role = M3AssetRequirements.All[i].roleOrState;
                if (assets.FindByRole(role) == null) issues.Add(role + ":missing");
            }
        }

        static bool TryLoadRecordPrefab(M3AssetManifest assets, M3AssetRecord record, string role,
            out GameObject prefab, out string issue)
        {
            prefab = null;
            issue = null;
            if (record == null)
            {
                issue = role + ":record_missing";
                return false;
            }
            try
            {
                prefab = assets.LoadPrefab(record.assetId);
            }
            catch (Exception error)
            {
                issue = role + ":prefab_load_exception(" + error.Message + ")";
                return false;
            }
            if (prefab == null)
            {
                issue = role + ":prefab_load_failed(" + (record.assetId ?? "") + ")";
                return false;
            }
            return true;
        }

        static Transform FindHandBone(Transform visual, string path)
        {
            if (visual == null || string.IsNullOrEmpty(path)) return null;
            return visual.Find(path);
        }

        static void ApplyRecordTransform(Transform target, M3AssetRecord record)
        {
            if (target == null || record == null) return;
            target.localPosition = record.localPosition;
            target.localRotation = Quaternion.Euler(record.localEulerAngles);
            target.localScale = record.localScale;
        }

        static void DisableColliders(GameObject root)
        {
            if (root == null) return;
            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
        }

        static void SetLayerRecursive(GameObject root, int layer)
        {
            if (root == null) return;
            root.layer = layer;
            foreach (Transform child in root.transform) SetLayerRecursive(child.gameObject, layer);
        }

        static bool TryParseSpot(string value, out Spot spot)
        {
            spot = default(Spot);
            if (string.IsNullOrEmpty(value)) return false;
            return Enum.TryParse(value, true, out spot) && Enum.IsDefined(typeof(Spot), spot);
        }

        static int IndexOfOrder(OrderDef order)
        {
            if (order == null || Orders.All == null) return -1;
            for (int i = 0; i < Orders.All.Length; i++)
                if (Orders.All[i] == order || Orders.All[i].id == order.id) return i;
            return -1;
        }

        static string FormalItemRole(Item item, FormalCakeState state)
        {
            if (item.kind == Kind.FoldedCake) return "cake.folded";
            if (item.kind != Kind.OpenCake) return "item." + item.kind;
            if (item.burnt) return "cake.burnt";
            switch (state)
            {
                case FormalCakeState.Wet: return "cake.wet";
                case FormalCakeState.Spread: return "cake.spread";
                case FormalCakeState.Bubble: return "cake.bubble";
                case FormalCakeState.Burnt: return "cake.burnt";
                default: return "cake.cooked";
            }
        }

        static bool NearlyIdentity(Vector3 position, Vector3 euler, Vector3 scale)
        {
            return position.sqrMagnitude < .000001f && euler.sqrMagnitude < .000001f &&
                   (scale - Vector3.one).sqrMagnitude < .000001f;
        }

        /// <summary>
        /// 登记例外：选中反馈是功能组件，不是资产，也不参与 Requirements/Manifest 校验。
        /// 独立于 formalWorldRoot/room，只有成功绑定后才存在，并由 playing 状态控制显隐。
        /// </summary>
        void BuildFormalSelectionOutline()
        {
            GameObject root = new GameObject("Formal selection outline");
            root.transform.SetParent(transform, false);
            formalSelectionOutline = root.transform;
            Material material = Mat(new Color(.92f, .7f, .25f));
            for (int i = 0; i < 4; i++)
            {
                GameObject edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                edge.name = "Formal selection edge " + (i + 1);
                edge.transform.SetParent(root.transform, false);
                edge.transform.localPosition = new Vector3(
                    i < 2 ? 0 : (i == 2 ? -.88f : .88f), 0,
                    i < 2 ? (i == 0 ? -.57f : .57f) : 0);
                edge.transform.localScale = new Vector3(
                    i < 2 ? 1.8f : .035f, .024f, i < 2 ? .035f : 1.16f);
                edge.GetComponent<Renderer>().sharedMaterial = material;
                Collider collider = edge.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
                if (collider != null) DestroyNow(collider);
            }
            root.SetActive(false);
        }

        bool FailBinding(List<string> issues, out string[] missing)
        {
            formalReady = false;
            formalBindingIssues = issues.ToArray();
            missing = formalBindingIssues;
            ResetFormalBinding();
            return false;
        }

        static void DestroyNow(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
