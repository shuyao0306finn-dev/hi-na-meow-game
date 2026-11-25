using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// D1 接口/防线：formalWorld 的启动门、清单绑定、运行态表现刷新与动态缺件止损。
    /// 选择、收尾、提示与音频仍归 D2-D5；这里不扩命令集，也不实现 T1 动作/动画。
    /// </summary>
    public partial class KitchenGame
    {
        public bool FormalReady { get; private set; }
        public string[] FormalIssues { get; private set; } = Array.Empty<string>();

        /// <summary>
        /// C 单元检查的统一事实。formalWorld 已开但 Awake/绑定尚未完成时也必须为 true；
        /// 不依赖 missing 数组、资源计数或 Update 是否已经运行。
        /// </summary>
        public bool FormalBlocked
        {
            get
            {
                if (!formalWorld) return false;
                return !FormalReady || world == null || FormalIssues == null || FormalIssues.Length > 0;
            }
        }

        public bool FormalGateBlocks(M3UiCommand command)
        {
            if (!FormalBlocked) return false;
            return command == M3UiCommand.StartShift ||
                   command == M3UiCommand.ResumeShift ||
                   command == M3UiCommand.ConfirmRestart;
        }

        void InitializeFormalWorld()
        {
            M3AssetManifest assets;
            string[] errors;
            bool loaded;
            try
            {
                loaded = M3AssetManifest.TryLoad(out assets, out errors);
            }
            catch (Exception error)
            {
                loaded = false;
                assets = null;
                errors = new[] { "manifest_load_exception:" + error.Message };
            }

            if (!loaded)
            {
                BlockFormal("formal manifest 加载失败", errors);
                return;
            }

            string[] missing;
            TryBindFormalWorld(assets, out missing);
        }

        /// <summary>
        /// 正式资源的唯一绑定入口。失败时 KitchenWorld 已清掉 partial objects；
        /// 这里只保留 camera/light/font 宿主和现有 UI，started 继续为 false。
        /// </summary>
        public bool TryBindFormalWorld(M3AssetManifest assets, out string[] missing)
        {
            FormalReady = false;
            highlight = null;
            if (world == null) world = gameObject.AddComponent<KitchenWorld>();
            world.BuildDiagnosticHost();

            bool ok;
            try
            {
                ok = world.TryBindFormalWorld(assets, out missing);
            }
            catch (Exception error)
            {
                missing = new[] { "formal_bind_exception:" + error.Message };
                world.ResetFormalBinding();
                ok = false;
            }

            controller = ok ? world.formalController : null;
            if (!ok)
            {
                FormalReady = false;
                if (missing == null || missing.Length == 0)
                    missing = new[] { "formal_bind_failed:no_detail" };
                BlockFormal("formal world 绑定失败", missing);
                return false;
            }

            FormalReady = true;
            FormalIssues = Array.Empty<string>();
            visualKey = "";
            highlight = world.formalSelectionOutline;
            if (highlight != null) highlight.gameObject.SetActive(false);
            if (model != null) RefreshVisuals(true);
            if (FormalBlocked)
            {
                missing = FormalIssues;
                controller = null;
                highlight = null;
                FormalReady = false;
                world.ResetFormalBinding();
                return false;
            }
            missing = Array.Empty<string>();
            return true;
        }

        /// <summary>换猫只换 playerRoot 下的 visual；运动根、CharacterController 与输入不动。</summary>
        public void ReplacePlayerVisual(PlayerId id)
        {
            if (!formalWorld) return;
            if (!FormalReady || world == null)
            {
                AddFormalRuntimeIssues(new[] { "player." + id + ":replace_before_formal_ready" });
                return;
            }

            string issue;
            if (!world.TryReplaceFormalPlayer(id, out issue))
            {
                AddFormalRuntimeIssues(new[] { issue });
                return;
            }
            visualKey = "";
            RefreshVisuals(true);
        }

        void DropToFloorFormal()
        {
            if (!FormalReady || world == null || model == null || model.held == null) return;
            Vector3 p = world.cat.position + world.cat.forward * .85f;
            p.y = .03f;
            if (Physics.CheckSphere(p + Vector3.up * .4f, .28f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                model.message = "脚前没有安全空位，请换一处放下。";
                return;
            }
            foreach (var other in floorItems)
                if (other != null && FlatDistance(other.transform.position, p) < .65f)
                {
                    model.message = "这里已有物件，换个空位。";
                    return;
                }

            Item dropped = model.held;
            GameObject visual = null;
            try
            {
                string issue;
                visual = world.TryCreateFormalItemVisual(dropped, null, p, FormalCakeState.None, out issue);
                if (visual == null)
                {
                    AddFormalRuntimeIssues(new[] { issue });
                    return;
                }

                FloorTarget floor = visual.AddComponent<FloorTarget>();
                BoxCollider box = visual.AddComponent<BoxCollider>();
                if (floor == null || box == null)
                {
                    Destroy(visual);
                    AddFormalRuntimeIssues(new[] { "floor_target:component_create_failed" });
                    return;
                }
                floor.item = dropped;
                box.center = Vector3.up * .3f;
                box.size = new Vector3(.65f, .7f, .65f);
                box.isTrigger = true;
            }
            catch (Exception error)
            {
                if (visual != null) Destroy(visual);
                AddFormalRuntimeIssues(new[] { "floor_target_create_exception:" + error.Message });
                return;
            }

            FloorTarget created = visual.GetComponent<FloorTarget>();
            floorItems.Add(created);
            model.onFloor.Add(dropped);
            model.held = null;
            visual.name = dropped.Name;
            model.message = "已放到脚前地面，低头对准后按 F 可拿回；散饼要先装盘才能加料和对折。";
            ObserveAudioNow();
        }

        void RefreshFormalVisuals(bool force)
        {
            if (!FormalReady || world == null || model == null) return;

            FormalCakeState panState = FormalPanCakeState();
            string key = ItemKey(model.held) + "|" + model.PanStage + "|" + model.moneyOnTable + "|order:" + model.book.index + ":" + model.served + ":" + model.settled;
            key += "|bake:" + panState;
            key += "|wash:" + (model.wash.Running ? model.wash.Elapsed.ToString("0.00") : "-");
            key += "|box:" + model.commerce.BoxWaiting;
            key += "|fire:" + model.IsFire;
            key += "|dayOpen:" + model.DayOpen;
            foreach (var s in model.slots) key += "|" + s.Key + ":" + ItemKey(s.Value);
            foreach (var f in floorItems) key += "|floor:" + ItemKey(f.item);
            if (!force && key == visualKey) return;
            visualKey = key;

            var failures = new List<string>();
            if (model.DayOpen)
            {
                string customerIssue;
                if (!world.TrySetFormalCustomer(model.book.Current, out customerIssue)) failures.Add(customerIssue);
                world.SetFormalCustomerVisible(true);
            }
            else
            {
                // 开店前不创建订单顾客 visual，只保留隐藏的实体根。
                world.SetFormalCustomerVisible(false);
            }

            ClearFormalRoot(world.viewRoot);
            ClearFormalRoot(world.heldAnchor);
            ClearFormalRoot(world.foodRoot);
            ClearFormalRoot(world.washRoot);
            ClearFormalRoot(world.formalEffectRoot);
            ClearFormalRoot(world.formalSupplyRoot);
            ClearFormalRoot(world.formalPaymentRoot);

            foreach (var pair in model.slots)
            {
                if (pair.Value == null) continue;
                StationTarget station;
                if (!world.stations.TryGetValue(pair.Key, out station) || station == null)
                {
                    failures.Add("station." + pair.Key + ":runtime_binding_missing");
                    continue;
                }
                string issue;
                GameObject visual = world.TryCreateFormalItemVisual(pair.Value, world.viewRoot,
                    station.position + Vector3.up * (station.counterHeight + .09f), FormalCakeState.None, out issue);
                if (visual == null) failures.Add(issue);
            }

            foreach (var floor in floorItems)
            {
                if (floor == null) continue;
                ClearFormalRoot(floor.transform);
                string issue;
                GameObject visual = world.TryCreateFormalItemVisual(floor.item, floor.transform,
                    Vector3.zero, FormalCakeState.None, out issue);
                if (visual == null) failures.Add(issue);
                else floor.name = floor.item.Name;
            }

            if (model.held != null)
            {
                string issue;
                GameObject visual = world.TryCreateFormalItemVisual(model.held, world.heldAnchor,
                    Vector3.zero, FormalCakeState.None, out issue);
                if (visual == null) failures.Add(issue);
                else visual.transform.localScale = Vector3.one * .8f;
            }

            if (model.pan != null)
            {
                StationTarget panStation;
                Vector3 panPosition = world.stations.TryGetValue(Spot.Pan, out panStation) && panStation != null
                    ? panStation.position + Vector3.up * (panStation.counterHeight + .31f)
                    : Vector3.zero;
                string issue;
                GameObject panVisual = world.TryCreateFormalItemVisual(model.pan, world.foodRoot,
                    panPosition, panState, out issue);
                if (panVisual == null) failures.Add(issue);

                if (model.IsFire)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 p = panPosition + new Vector3(Mathf.Sin(i * 2) * .2f, .2f + i * .05f, Mathf.Cos(i * 2) * .2f);
                        AddFormalVisualFailure(failures, "effect.fire", world.formalEffectRoot, p, Quaternion.identity);
                    }
                }
                else if (panState == FormalCakeState.Burnt)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 p = panPosition + new Vector3((i - 1) * .12f, .25f + i * .08f, 0);
                        AddFormalVisualFailure(failures, "effect.burntSmoke", world.formalEffectRoot, p, Quaternion.identity);
                    }
                }

                if (model.IsFire && model.held != null && model.held.kind == Kind.Extinguisher)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 p = panPosition + new Vector3(.35f + i * .12f, .18f + i * .04f, 0);
                        AddFormalVisualFailure(failures, "effect.spray", world.formalEffectRoot, p, Quaternion.identity);
                    }
                }
            }

            if (model.wash.Running)
            {
                StationTarget sink;
                Vector3 sinkPosition = world.stations.TryGetValue(Spot.DishSink, out sink) && sink != null
                    ? sink.position + Vector3.up * (sink.counterHeight + .16f)
                    : Vector3.zero;
                for (int i = 0; i < 6; i++)
                {
                    float rise = model.wash.Progress * (.55f + i * .06f);
                    float sway = Mathf.Sin(model.wash.Elapsed * 3.2f + i * 1.7f) * .06f;
                    Vector3 p = sinkPosition + new Vector3(sway, rise, .02f * i);
                    AddFormalVisualFailure(failures, "effect.smoke", world.washRoot, p, Quaternion.identity);
                }
            }

            if (model.moneyOnTable > 0)
            {
                StationTarget delivery;
                Vector3 center = world.stations.TryGetValue(Spot.Delivery, out delivery) && delivery != null
                    ? delivery.position + Vector3.up * (delivery.counterHeight + .14f)
                    : Vector3.zero;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 p = center + new Vector3((i % 3 - 1) * .23f, (i / 3) * .1f, 0);
                    AddFormalVisualFailure(failures, "world.payment", world.formalPaymentRoot, p, Quaternion.identity);
                }
            }

            if (model.commerce.BoxWaiting && world.formalSupplyRoot != null)
            {
                StationTarget supply;
                Vector3 p = world.stations.TryGetValue(Spot.SupplyWindow, out supply) && supply != null
                    ? supply.position + Vector3.up * (supply.counterHeight + .10f)
                    : Vector3.zero;
                AddFormalVisualFailure(failures, "world.supplyBox", world.formalSupplyRoot, p, Quaternion.identity);
            }

            if (failures.Count > 0) AddFormalRuntimeIssues(failures);
        }

        FormalCakeState FormalPanCakeState()
        {
            if (model == null || model.pan == null) return FormalCakeState.None;
            if (model.IsFire || model.bakeTime >= settings.bakingStageSeconds * 3f) return FormalCakeState.Burnt;
            float stage = model.bakeTime / settings.bakingStageSeconds;
            if (stage < .5f) return FormalCakeState.Wet;
            if (stage < 1f) return FormalCakeState.Spread;
            if (stage < 2f) return FormalCakeState.Bubble;
            return FormalCakeState.Cooked;
        }

        void AddFormalVisualFailure(List<string> failures, string role, Transform parent, Vector3 position, Quaternion rotation)
        {
            if (parent == null)
            {
                failures.Add(role + ":runtime_parent_missing");
                return;
            }
            string issue;
            GameObject visual = world.CreateFormalVisual(role, parent, position, rotation, true, out issue);
            if (visual == null) failures.Add(issue);
        }

        static void ClearFormalRoot(Transform root)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        void BlockFormal(string headline, IEnumerable<string> issues)
        {
            FormalReady = false;
            FormalIssues = DistinctIssues(issues);
            controller = null;
            started = false;
            menuOpen = false;
            confirmRestart = false;
            tablet.Close();
            highlight = null;
            if (world != null) world.formalReady = false;
            // Expected delivery blockers stay visible in the log without opening the
            // development console over the blocked intro page.
            Debug.LogWarning("[MeowKitchen][M3 formal] " + headline + " (" + FormalIssues.Length + " issues)");
            for (int i = 0; i < FormalIssues.Length; i++)
                Debug.LogWarning("[MeowKitchen][M3 formal] " + FormalIssues[i]);
        }

        void AddFormalRuntimeIssues(IEnumerable<string> issues)
        {
            if (issues == null) return;
            var combined = new List<string>(FormalIssues ?? Array.Empty<string>());
            combined.AddRange(issues);
            FormalIssues = DistinctIssues(combined);
            FormalReady = false;
            if (world != null) world.formalReady = false;
            controller = null;
            started = false;
            menuOpen = false;
            confirmRestart = false;
            tablet.Close();
            if (highlight != null) highlight.gameObject.SetActive(false);
            Debug.LogError("[MeowKitchen][M3 formal] runtime 资源缺件，营业已停止 (" + FormalIssues.Length + " issues)");
            for (int i = 0; i < FormalIssues.Length; i++)
                Debug.LogError("[MeowKitchen][M3 formal] " + FormalIssues[i]);
        }

        static string[] DistinctIssues(IEnumerable<string> issues)
        {
            var seen = new HashSet<string>();
            var result = new List<string>();
            if (issues != null)
            {
                foreach (string issue in issues)
                {
                    if (string.IsNullOrEmpty(issue) || !seen.Add(issue)) continue;
                    result.Add(issue);
                }
            }
            return result.ToArray();
        }
    }
}
