using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// Q1（判据 V13 的运行侧）：M2 全量烟测。<c>MeowKitchen.exe -m2-smoke -evidence-dir &lt;目录&gt;</c>
    /// 或 <c>Milestone2Build.StartM2Smoke</c> 触发，与旧的 <c>-prototype-smoke</c> 完全并列、互不覆盖：
    /// 旧烟测只证"M1 的 25 组还在"，这里把 16 组 M2 判据 + 两条工位 route 一起跑，
    /// 逐样写成可判的文本，退出码 0 / 1 由真实结果决定。
    ///
    /// 三条边界（Q1 明写）：
    /// ① 原 25 与新增分开写两个文件，不合并成一份"全绿"；
    /// ② 子样本全列（每组的逐例 CSV 由 M2Checks.Run 产出，本文件只做搬运）；
    /// ③ 旧 18 与新 23 两条 route 分开记——拿 23 的结果给 18 背书是最容易发生的偷懒。
    ///
    /// 明确不做：不用它冒充真人输入。这里没有键鼠事件，F / Tab / Esc 的真实操作仍归人工项。
    /// </summary>
    public partial class KitchenGame
    {
        /// <summary>是否有 M2 全量烟测在跑。</summary>
        public bool m2Smoke;

        IEnumerator RunM2Smoke()
        {
            yield return null;
            bool headless = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (!headless)
            {
                while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
                yield return new WaitForSecondsRealtime(.4f);
            }
            string dir = EvidenceDirectory;
            Directory.CreateDirectory(dir);
            string failure = null;

            // ── 1) 旧 25 组：原样跑，文件名与旧烟测的"规则检查.txt"区分开，避免被当成同一份证据 ──
            try
            {
                string[] labels = KitchenChecks.Run();
                File.WriteAllText(Path.Combine(dir, "m1-legacy-rules.txt"), "PASS\n" + string.Join("\n", labels));
                KitchenChecks.Require(labels.Length == M2Contract.LegacyLabels.Length,
                    "legacy rule count changed: " + labels.Length + " != " + M2Contract.LegacyLabels.Length);
                for (int i = 0; i < labels.Length; i++)
                    KitchenChecks.Require(labels[i] == M2Contract.LegacyLabels[i],
                        "legacy rule " + (i + 1) + " drifted: " + labels[i]);
            }
            catch (Exception e) { failure = "legacy 25: " + e; }
            if (failure != null) { FinishM2Smoke(false, failure); yield break; }

            // ── 2) 场景契约：23 个工位、2 秒加工、8 秒烘饼 ──
            try
            {
                KitchenChecks.Require(controller != null, "controller exists");
                KitchenChecks.Require(world.stations.Count == 25,
                    "station count: " + world.stations.Count + " != " + 25);
                KitchenChecks.Require(settings.processingSeconds == 2f && settings.bakingStageSeconds == 8f,
                    "processing 2s / baking 8s unchanged");
            }
            catch (Exception e) { failure = "scene contract: " + e; }
            if (failure != null) { FinishM2Smoke(false, failure); yield break; }

            // ── 3) 两条 route 分开取点 ──
            // 旧 18 = 冻结的 M0/M1 工位（Spot 前 18 个），新 23 = 加上五张正式模式台面。
            // 两条都要求"站在 1.8 米接近位、相机朝台面中心"能选中本工位。
            try
            {
                model.Reset();
                // M4-D1：M2 烟测是直接进入营业的诊断路径，不经过选猫/店门；重置后显式开门。
                model.SetBusinessOpen(true);
                var rows = new List<string> { "route,station,order,approachX,approachZ,hit,distance,verdict" };
                failure = RouteRows(rows, "legacy18", LegacyRoute(), dir);
                if (failure == null) failure = RouteRows(rows, "current23", AllRoute(), dir);
                File.WriteAllText(Path.Combine(dir, "camera-route.csv"), string.Join("\n", rows.ToArray()) + "\n");
            }
            catch (Exception e) { failure = "camera route: " + e; }
            if (failure != null) { FinishM2Smoke(false, failure); yield break; }

            // ── 4) 16 组 M2 判据全跑（自动项得 PASS，未实现得 NOT_IMPLEMENTED） ──
            try
            {
                List<M2GroupResult> results = M2Checks.Run();
                var sb = new StringBuilder();
                sb.AppendLine("M2 全量分组（-m2-smoke）");
                sb.AppendLine("统计: " + M2Checks.Summary(results));
                sb.AppendLine();
                sb.AppendLine("id\tstatus\towner\t判据\t标题\tdetail");
                foreach (M2GroupResult r in results)
                    sb.AppendLine(r.id + "\t" + r.status + "\t" + r.owner + "\t" + r.judgment + "\t" + r.title + "\t" + r.detail);
                File.WriteAllText(Path.Combine(dir, "m2-groups.txt"), sb.ToString());

                // 每组逐例 CSV 也留一份：失败时能直接看到是哪一条、期望什么、实际什么。
                foreach (string line in M2Checks.GroupCsv)
                {
                    int tab = line.IndexOf('\t');
                    if (tab < 0) continue;
                    File.WriteAllText(Path.Combine(dir, "V-" + line.Substring(0, tab) + "-cases.csv"),
                        line.Substring(tab + 1));
                }
                int fail = M2Checks.FailureCount(results);
                KitchenChecks.Require(fail == 0, "M2 groups failed: " + fail + "（见 m2-groups.txt）");
            }
            catch (Exception e) { failure = "m2 groups: " + e; }
            if (failure != null) { FinishM2Smoke(false, failure); yield break; }

            // ── 5) 72 组台账与缺件点名 ──
            try
            {
                File.WriteAllText(Path.Combine(dir, "replay-ledger.csv"), M2Ledger.BuildCsv());
                var missing = M2Ledger.MissingIds();
                File.WriteAllText(Path.Combine(dir, "missing.txt"),
                    "缺件 " + missing.Count + " 组（不得记为已通过）：\n" + string.Join("\n", missing.ToArray()) + "\n");
            }
            catch (Exception e) { failure = "ledger: " + e; }
            if (failure != null) { FinishM2Smoke(false, failure); yield break; }

            // ── 6) 正式模式在真引擎里走一遍：开局 → 免费解锁 → 订货箱 → 对箱补货 → 三单排名 ──
            try
            {
                var stages = new List<string>();
                var eco = new KitchenModel(new PrototypeConfig(), null, true);
                KitchenChecks.Require(eco.EconomyEnabled, "economy model enabled");
                KitchenChecks.Require(eco.balance == M2Contract.FormalBalance, "formal balance " + eco.balance);
                KitchenChecks.Require(eco.flourStock == M2Contract.FormalFlour, "formal flour " + eco.flourStock);
                KitchenChecks.Require(eco.potatoStock == M2Contract.FormalPotato, "formal potato " + eco.potatoStock);
                stages.Add("formal opening: balance=" + eco.balance + " flour=" + eco.flourStock + " potato=" + eco.potatoStock);

                string why;
                int unlocked = 0;
                foreach (IngredientDef def in Ingredients.All)
                {
                    if (def.id == Ingredient.Potato) continue;
                    if (eco.commerce.TryUnlock(def.id, out why)) unlocked++;
                }
                KitchenChecks.Require(unlocked == 5, "five free unlocks: " + unlocked);
                KitchenChecks.Require(eco.balance == M2Contract.FormalBalance, "unlock must not charge");
                stages.Add("five unlocks free: balance=" + eco.balance);

                bool ordered = eco.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Ham), out why);
                KitchenChecks.Require(ordered && eco.commerce.BoxWaiting, "order creates a box: " + why);
                KitchenChecks.Require(eco.commerce.StockOf(SupplySku.Ham) == 0, "order must not stock the shelf");
                int afterOrder = eco.balance;
                stages.Add("order box waiting: balance=" + afterOrder + " box=" + eco.commerce.Box.boxId);

                KitchenChecks.Require(eco.commerce.TryReceiveBox(out why), "receive box: " + why);
                KitchenChecks.Require(eco.commerce.StockOf(SupplySku.Ham) == CommerceState.OtherUnitsPerPack,
                    "receive stocks ham: " + eco.commerce.StockOf(SupplySku.Ham));
                KitchenChecks.Require(!eco.commerce.TryReceiveBox(out why), "second receive is rejected");
                stages.Add("receive once: ham=" + eco.commerce.StockOf(SupplySku.Ham) + " box gone");

                // 禁止负余额：余额 19 时一包 20 必须整条失败、四字段零修改。
                var poor = new KitchenModel(new PrototypeConfig(), null, true);
                poor.balance = 19;
                int beforeBalance = poor.balance, beforeFlour = poor.flourStock, beforeStock = poor.commerce.StockOf(SupplySku.Ham);
                bool rejected = !poor.commerce.TrySubmitOrder(M2Fixture.Cart(SupplySku.Ham), out why);
                KitchenChecks.Require(rejected, "insufficient balance must be rejected");
                KitchenChecks.Require(poor.balance == beforeBalance && poor.flourStock == beforeFlour
                    && poor.commerce.StockOf(SupplySku.Ham) == beforeStock, "rejected order must change nothing");
                stages.Add("insufficient balance rejected with zero mutation: balance=" + poor.balance);

                // 第三单交付瞬间固定 999（不等末款），重开清零。
                var rank = new KitchenModel(new PrototypeConfig(), null, true);
                rank.SetBusinessOpen(true);
                for (int i = 0; i < Orders.All.Length; i++)
                {
                    OrderDef order = rank.book.Current;
                    Item plate = M2Fixture.PlateOf(order);
                    KitchenChecks.Deliver(rank, plate);
                    if (i < Orders.All.Length - 1) KitchenChecks.Cash(rank);
                }
                KitchenChecks.Require(rank.ranking == KitchenModel.TopRankingPosition,
                    "ranking on third delivery: " + rank.ranking);
                KitchenChecks.Require(!rank.AllOrdersDone, "last cash not collected yet");
                KitchenChecks.Cash(rank);
                KitchenChecks.Require(rank.ranking == KitchenModel.TopRankingPosition, "ranking survives the last cash");
                stages.Add("ranking fixed at delivery: " + rank.ranking + " (all done=" + rank.AllOrdersDone + ")");
                rank.Reset();
                KitchenChecks.Require(rank.ranking == 0 && rank.balance == M2Contract.FormalBalance,
                    "reset clears ranking and restores balance");
                stages.Add("reset: ranking=" + rank.ranking + " balance=" + rank.balance);

                File.WriteAllText(Path.Combine(dir, "m2-economy-player.txt"), "PASS\n" + string.Join("\n", stages.ToArray()));
            }
            catch (Exception e) { failure = "economy in player: " + e; }
            if (failure != null) { FinishM2Smoke(false, failure); yield break; }

            // 原世界全景在 S6 临时 fixture 之前重拍；失败与 UI 段一样阻断 PASS。
            if (!headless)
            {
                yield return new WaitForSecondsRealtime(.3f);
                yield return CaptureM2PanoramaScreenshot(Path.Combine(dir, "ui-m2-01_厨房全景.png"));
                if (!m2UiPanoramaCapturePassed)
                {
                    FinishM2Smoke(false, m2UiPanoramaCaptureMessage);
                    yield break;
                }
            }

            // ADR-001 S6：原模型烟测全部通过后，才进入 UI 证据段。
            // 图形不可用时只写 SKIPPED 清单并继续原模型结论；图形可用但截图语义失败时整条烟测 FAIL。
            yield return RunM2UiCapture(dir, headless);
            if (!m2UiCapturePassed)
            {
                FinishM2Smoke(false, m2UiCaptureMessage);
                yield break;
            }
            FinishM2Smoke(true, "m2 smoke: " + world.stations.Count + " stations, 16 groups, 72-case ledger, economy in player; "
                + m2UiCaptureMessage);
        }

        /// <summary>取两条 route 并逐点验相机可达，返回失败描述或 null。</summary>
        string RouteRows(List<string> rows, string routeName, Spot[] route, string dir)
        {
            float worst = -1f;
            string worstStation = "";
            for (int i = 0; i < route.Length; i++)
            {
                Spot stop = route[i];
                StationTarget station;
                if (!world.stations.TryGetValue(stop, out station) || station == null)
                    return routeName + " missing station: " + stop;
                Vector3 approach = station.ApproachPosition;
                Teleport(approach);
                AimAt(station.AimPosition);
                Physics.SyncTransforms();
                FindFocus();
                string hit = focus != null ? focus.spot.ToString() : "none";
                float dist = FlatDistance(approach, station.position);
                bool ok = focus != null && focus.spot == stop;
                rows.Add(routeName + "," + stop + "," + i + "," +
                         approach.x.ToString("0.000") + "," + approach.z.ToString("0.000") + "," +
                         hit + "," + dist.ToString("0.000") + "," + (ok ? "PASS" : "FAIL"));
                if (dist > worst) { worst = dist; worstStation = stop.ToString(); }
                if (!ok)
                {
                    Teleport(world.SpawnPosition);
                    return routeName + " camera cannot select " + stop + "（实际命中 " + hit + "）";
                }
            }
            Teleport(world.SpawnPosition);
            File.AppendAllText(Path.Combine(dir, "camera-route-summary.txt"),
                routeName + ": " + route.Length + " stations, worst approach distance " +
                worst.ToString("0.000") + "m at " + worstStation + "\n");
            return null;
        }

        /// <summary>旧 18 工位：冻结顺序，任何新工位都不许插进来。</summary>
        static Spot[] LegacyRoute()
        {
            return new[]
            {
                Spot.Flour, Spot.BowlShelf, Spot.Water, Spot.Mixing, Spot.PotatoShelf, Spot.HamShelf,
                Spot.ChocolateShelf, Spot.Board, Spot.Stove, Spot.Pan, Spot.PlateShelf, Spot.Delivery,
                Spot.ToolShelf, Spot.ExtinguisherShelf, Spot.Trash, Spot.Filling, Spot.Filling2, Spot.Spare
            };
        }

        /// <summary>新 23 工位：旧 18 原样 + 追加的五张正式模式台面（顺序来自枚举，不写死）。</summary>
        static Spot[] AllRoute() { return (Spot[])Enum.GetValues(typeof(Spot)); }

        void FinishM2Smoke(bool success, string message)
        {
            string dir = EvidenceDirectory;
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "结果.txt"), (success ? "PASS" : "FAIL") + "\n" + message);
            if (success) Debug.Log("M2_SMOKE_PASS " + message);
            else Debug.LogError("M2_SMOKE_FAIL " + message);
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("MeowKitchen.M2Smoke", false))
            {
                UnityEditor.SessionState.SetBool("MeowKitchen.M2SmokePassed", success);
                UnityEditor.SessionState.SetBool("MeowKitchen.M2SmokeFinished", true);
                UnityEditor.EditorApplication.isPlaying = false;
                return;
            }
#endif
            Application.Quit(success ? 0 : 1);
        }
    }
}



