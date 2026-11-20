using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M3-D2 CONTRACT_FIXTURE：不加载 D1 manifest，也不创建 A1 JSON。
/// 仅用临时 Resources prefab 和 synthetic_prerequisites 隔离确认开局合同，
/// 证明 ConfirmPlayer 的重复确认、visual 替换、运动根/CC 保留与模型不重置。
/// </summary>
public static class M3D2ConfirmChecks
{
    const string FixtureFolderName = "M3D2ConfirmFixture";
    const string FixtureAssetDir = "Assets/Resources/" + FixtureFolderName;
    const string FixtureResourcePrefix = FixtureFolderName;

    [Serializable]
    public sealed class CaseRow
    {
        public string caseId;
        public string playerId;
        public bool selectAccepted;
        public int confirmTrueCount;
        public int startsAccepted;
        public bool started;
        public string selectedAfter;
        public string confirmedAfter;
        public string visualName;
        public string visualResource;
        public string visualMarker;
        public int activeSelfVisuals;
        public bool rootSame;
        public bool controllerSame;
        public bool modelSame;
        public bool roundIdsSame;
        public bool initialModelValid;
        public bool modelFingerprintSame;
        public bool selectionViewOwned;
        public bool presentationReady;
        public string economyBefore;
        public string economyAfter;
        public string verdict;
        public string detail;
    }

    [Serializable]
    public sealed class FixtureResult
    {
        public string status;
        public string checkType = "CONTRACT_FIXTURE";
        public bool synthetic_prerequisites = true;
        public bool contractFixture = true;
        public string fixtureIdentity = "synthetic prefabs carry a scriptless FixtureIdentity_<role with .->_> child marker; the runtime visual and the Resources prefab named by prefabOrTexture must both contain it";
        public string d1_83 = "synthetic_not_delivery";
        public string a1 = "synthetic_prerequisites_only; no A1 JSON or real sprite/page";
        public string scope = "D1 assets, A1 art and formal delivery package are NOT proven.";
        public string v3 = "NOT_EXECUTED";
        public string v7 = "NOT_EXECUTED";
        public string unity;
        public string startedAt;
        public string finishedAt;
        public string fixtureDirectory;
        public bool fixtureCreated;
        public bool fixtureRemoved;
        public string evidenceDirectory;
        public List<CaseRow> cases = new List<CaseRow>();
        public List<string> issues = new List<string>();
    }

    [MenuItem("Meow Kitchen/M3-D2/Run Confirm Contract Fixture")]
    static void RunMenu() { RunCore(false); }

    public static void Run() { RunCore(true); }

    static void RunCore(bool allowProcessExit)
    {
        var result = new FixtureResult
        {
            status = "FAIL",
            unity = Application.unityVersion,
            startedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            fixtureDirectory = FixtureAssetDir,
            evidenceDirectory = EvidenceDirectory()
        };

        bool passed = false;
        bool ownsFixture = false;
        try
        {
            if (Application.isPlaying)
                throw new InvalidOperationException("CONTRACT_FIXTURE is EditMode-only; exit Play Mode first.");

            string fullFixturePath = FullProjectPath(FixtureAssetDir);
            if (AssetDatabase.IsValidFolder(FixtureAssetDir) || Directory.Exists(fullFixturePath))
                throw new InvalidOperationException("Refusing pre-existing fixture directory: " + FixtureAssetDir);

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                throw new InvalidOperationException("Assets/Resources is required but missing.");

            string folderGuid = AssetDatabase.CreateFolder("Assets/Resources", FixtureFolderName);
            if (string.IsNullOrEmpty(folderGuid) || !AssetDatabase.IsValidFolder(FixtureAssetDir))
                throw new InvalidOperationException("Could not create " + FixtureAssetDir);
            ownsFixture = true;
            result.fixtureCreated = true;

            Dictionary<string, string> paths = CreateNinePrefabs();
            M3AssetManifest manifest = BuildNineRecordManifest(paths);
            foreach (PlayerId id in M3SelectionAssets.AllPlayerIds)
                result.cases.Add(RunOnePlayer(id, manifest, result));

            passed = result.cases.Count == 4;
            foreach (CaseRow row in result.cases) if (row.verdict != "PASS") passed = false;
            if (result.issues.Count > 0) passed = false;
        }
        catch (Exception error)
        {
            result.issues.Add("fixture_exception: " + error.GetType().Name + ": " + error.Message);
            passed = false;
        }
        finally
        {
            if (ownsFixture)
            {
                if (AssetDatabase.IsValidFolder(FixtureAssetDir)) AssetDatabase.DeleteAsset(FixtureAssetDir);
                AssetDatabase.Refresh();
            }
            string remaining = FullProjectPath(FixtureAssetDir);
            result.fixtureRemoved = !AssetDatabase.IsValidFolder(FixtureAssetDir) && !Directory.Exists(remaining);
            if (ownsFixture && !result.fixtureRemoved)
            {
                result.issues.Add("fixture_cleanup_failed: " + FixtureAssetDir);
                passed = false;
            }

            result.finishedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            result.status = passed ? "PASS" : "FAIL";
            try { WriteEvidence(result); }
            catch (Exception error)
            {
                result.issues.Add("evidence_write_failed: " + error.Message);
                result.status = "FAIL";
                passed = false;
            }
        }

        string headline = "synthetic_prerequisites=true; CONTRACT_FIXTURE; D1_83=synthetic_not_delivery; "
            + result.status + "; evidence=" + result.evidenceDirectory;
        if (passed) Debug.Log("M3_D2_CONFIRM_CHECK_PASS " + headline);
        else Debug.LogError("M3_D2_CONFIRM_CHECK_FAIL " + headline);
        if (allowProcessExit) EditorApplication.Exit(passed ? 0 : 1);
    }

    static Dictionary<string, string> CreateNinePrefabs()
    {
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (PlayerId id in M3SelectionAssets.AllPlayerIds)
        {
            string role = "player." + id;
            paths[role] = SavePrefab(role, true);
        }
        string[] itemRoles = { "item.Bowl", "item.Mixer", "item.Plate", "item.Extinguisher" };
        foreach (string role in itemRoles) paths[role] = SavePrefab(role, false);
        paths["customer.Customer01"] = SavePrefab("customer.Customer01", false);
        if (paths.Count != 9) throw new InvalidOperationException("Expected 9 fixture prefabs, got " + paths.Count);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return paths;
    }

    static string SavePrefab(string role, bool withHand)
    {
        var root = new GameObject(role);
        try
        {
            var identity = new GameObject(MarkerName(role));
            identity.transform.SetParent(root.transform, false);
            if (withHand)
            {
                var hand = new GameObject("Hand");
                hand.transform.SetParent(root.transform, false);
            }
            string path = FixtureAssetDir + "/" + FileBase(role) + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return path;
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static string FileBase(string role) { return role.Replace('.', '_'); }

    static string MarkerName(string role) { return "FixtureIdentity_" + FileBase(role); }

    static M3AssetManifest BuildNineRecordManifest(Dictionary<string, string> paths)
    {
        var records = new List<M3AssetRecord>(9);
        foreach (PlayerId id in M3SelectionAssets.AllPlayerIds)
            records.Add(Record("player." + id, paths["player." + id], "Hand"));
        string[] itemRoles = { "item.Bowl", "item.Mixer", "item.Plate", "item.Extinguisher" };
        foreach (string role in itemRoles) records.Add(Record(role, paths[role], ""));
        records.Add(Record("customer.Customer01", paths["customer.Customer01"], ""));
        return new M3AssetManifest
        {
            version = M3AssetManifest.RequiredVersion,
            units = M3AssetManifest.RequiredUnits,
            upAxis = M3AssetManifest.RequiredUpAxis,
            assets = records.ToArray(),
            stations = Array.Empty<M3StationBinding>()
        };
    }

    static M3AssetRecord Record(string role, string assetPath, string handBone)
    {
        return new M3AssetRecord
        {
            assetId = role,
            roleOrState = role,
            sourcePath = assetPath,
            guid = AssetDatabase.AssetPathToGUID(assetPath),
            prefabOrTexture = ResourceKey(assetPath),
            pivot = "synthetic contract fixture; not delivery art",
            colliderNotes = "synthetic prefab; colliders disabled by formal player/item visual path",
            handBonePath = handBone,
            localPosition = Vector3.zero,
            localEulerAngles = Vector3.zero,
            localScale = Vector3.one
        };
    }

    static CaseRow RunOnePlayer(PlayerId id, M3AssetManifest manifest, FixtureResult result)
    {
        var row = new CaseRow { caseId = "CONFIRM-" + id, playerId = id.ToString(), verdict = "FAIL" };
        GameObject host = null;
        try
        {
            host = new GameObject("M3D2 confirm fixture " + id);
            host.SetActive(false); // 全程保持 inactive：只证明 activeSelf 合同，不冒称 activeInHierarchy 运行。
            KitchenGame game = host.AddComponent<KitchenGame>();
            KitchenWorld world = host.AddComponent<KitchenWorld>();
            game.formalWorld = true;
            game.economyMode = true;
            game.automated = true;
            game.settings = new PrototypeConfig();
            game.model = new KitchenModel(game.settings, null, true);
            game.pref = new LocalSettings();
            game.world = world;
            game.started = false;

            BuildSyntheticFormalHost(game, world, manifest);
            SetProperty(game, "FormalReady", true);
            SetProperty(game, "FormalIssues", Array.Empty<string>());
            InstallSyntheticSelectionView(game);

            KitchenModel model = game.model;
            string reviewsRound = model.reviews.RoundId;
            string commerceRound = model.commerce.RoundId;
            string baselineFingerprint = Fingerprint(model);
            row.initialModelValid = InitialEconomyValid(model, out row.economyBefore);
            if (!row.initialModelValid) result.issues.Add(row.caseId + ": synthetic initial economy is not 200/8/4/0/locks=5");

            row.selectAccepted = game.SelectPlayer(id);
            if (!row.selectAccepted) result.issues.Add(row.caseId + ": SelectPlayer rejected");

            GameObject movementRoot = world.formalPlayerRoot;
            CharacterController controller = world.formalController;
            object reflectedController = PrivateField(game, "controller");
            int trueCount = 0;
            for (int i = 0; i < 10; i++) if (game.ConfirmPlayer(id)) trueCount++;

            row.confirmTrueCount = trueCount;
            row.startsAccepted = game.PlayerStartsAccepted;
            row.started = game.started;
            row.selectedAfter = game.SelectedPlayerId.ToString();
            row.confirmedAfter = game.ConfirmedPlayerId.HasValue ? game.ConfirmedPlayerId.Value.ToString() : "";
            row.visualName = world.formalPlayerVisual == null ? "" : world.formalPlayerVisual.name;
            row.visualMarker = MarkerName("player." + id);
            row.visualResource = VisualMatchesRecord(world.formalPlayerVisual, manifest.FindByRole("player." + id), row.visualMarker);
            row.activeSelfVisuals = CountPlayerVisuals(movementRoot);
            row.rootSame = ReferenceEquals(movementRoot, world.formalPlayerRoot);
            object reflectedControllerAfter = PrivateField(game, "controller");
            row.controllerSame = ReferenceEquals(controller, world.formalController) &&
                                 ReferenceEquals(controller, reflectedController) &&
                                 ReferenceEquals(controller, reflectedControllerAfter);
            row.modelSame = ReferenceEquals(model, game.model);
            row.roundIdsSame = model.reviews.RoundId == reviewsRound && model.commerce.RoundId == commerceRound;
            row.modelFingerprintSame = baselineFingerprint == Fingerprint(model);
            row.selectionViewOwned = game.catSelectionView != null && game.catSelectionView.Owner == game;
            row.presentationReady = game.catSelectionView != null && game.catSelectionView.PresentationReady;
            row.economyAfter = EconomyText(game.model);

            bool visualIdMatches = row.visualName == "Formal player visual " + id;
            bool visualResourceMatches = row.visualResource.StartsWith("marker-match", StringComparison.Ordinal);
            bool ok = row.selectAccepted && row.confirmTrueCount == 1 && row.startsAccepted == 1 && row.started &&
                row.selectedAfter == id.ToString() && row.confirmedAfter == id.ToString() &&
                visualIdMatches && visualResourceMatches && row.activeSelfVisuals == 1 &&
                row.rootSame && row.controllerSame && row.modelSame && row.roundIdsSame &&
                row.initialModelValid && row.modelFingerprintSame && row.selectionViewOwned &&
                row.presentationReady && game.FormalReady && !game.FormalBlocked;
            row.verdict = ok ? "PASS" : "FAIL";
            row.detail = "visualId=" + visualIdMatches + "; visualMarker=" + row.visualMarker + "; visualResource=" + row.visualResource
                + "; formalReady=" + game.FormalReady + "; formalBlocked=" + game.FormalBlocked;
            if (!ok) result.issues.Add(row.caseId + ": " + row.detail);
        }
        catch (Exception error)
        {
            row.verdict = "FAIL";
            row.detail = error.GetType().Name + ": " + error.Message;
            result.issues.Add(row.caseId + ": " + row.detail);
        }
        finally
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
        }
        return row;
    }

    static void BuildSyntheticFormalHost(KitchenGame game, KitchenWorld world, M3AssetManifest manifest)
    {
        world.formalAssets = manifest;
        world.formalReady = true;
        Transform formalRoot = Child(world.transform, "Synthetic formal world");
        world.formalWorldRoot = formalRoot.gameObject;

        Transform player = Child(formalRoot, "Synthetic formal player movement root");
        world.formalPlayerRoot = player.gameObject;
        world.cat = player;
        CharacterController controller = player.gameObject.AddComponent<CharacterController>();
        controller.height = 1.55f;
        controller.center = Vector3.up * .8f;
        controller.radius = .28f;
        controller.stepOffset = .22f;
        world.formalController = controller;
        SetField(game, "controller", controller);

        world.formalCustomerRoot = Child(formalRoot, "Synthetic formal customer entity").gameObject;
        world.viewRoot = Child(formalRoot, "Synthetic runtime items");
        world.foodRoot = Child(formalRoot, "Synthetic runtime pan content");
        world.washRoot = Child(formalRoot, "Synthetic runtime wash");
        world.formalEffectRoot = Child(formalRoot, "Synthetic runtime effects");
        world.formalSupplyRoot = Child(formalRoot, "Synthetic runtime supply");
        world.formalPaymentRoot = Child(formalRoot, "Synthetic runtime payment");

        int stationIndex = 0;
        foreach (KeyValuePair<Spot, Item> pair in game.model.slots)
        {
            if (pair.Value == null) continue; // 只给初始 4 件建容器；不改 slots / 库存 / 钱。
            Transform station = Child(formalRoot, "Synthetic station " + pair.Key);
            station.localPosition = new Vector3(stationIndex++ * 2f, 0f, 0f);
            StationTarget target = station.gameObject.AddComponent<StationTarget>();
            target.spot = pair.Key;
            target.title = pair.Key.ToString();
            target.formalBinding = true;
            target.approachPosition = station.position - station.forward * M3StationCatalog.ApproachDistance;
            target.stationForward = station.forward;
            target.counterHeight = M3StationCatalog.CounterHeight;
            target.counterDepth = M3StationCatalog.CounterDepth;
            target.approachDistance = M3StationCatalog.ApproachDistance;
            world.stations[pair.Key] = target;
        }

        // 先建立 D1 实际默认外观（橘白），让每只猫的 Confirm 都是从“已有 1 个视觉”替换，
        // 从而真正覆盖旧视觉删除与最终只留 1 个激活视觉；只走 world 绑定，不经 game.Refresh、不动 model。
        string defaultVisualIssue;
        if (!world.TryReplaceFormalPlayer(PlayerId.OrangeWhite, out defaultVisualIssue))
            throw new InvalidOperationException("synthetic default OrangeWhite visual failed: " + (defaultVisualIssue ?? "unknown"));
    }

    static void InstallSyntheticSelectionView(KitchenGame game)
    {
        var go = new GameObject("Synthetic selection view", typeof(RectTransform));
        go.transform.SetParent(game.transform, false);
        CatSelectionView view = go.AddComponent<CatSelectionView>();
        SetProperty(view, "Owner", game);
        SetProperty(view, "PresentationReady", true);
        game.catSelectionView = view;
    }

    static bool InitialEconomyValid(KitchenModel model, out string summary)
    {
        bool ok = model != null && model.balance == 200 && model.flourStock == 8 && model.potatoStock == 4;
        foreach (IngredientDef def in Ingredients.All)
        {
            int count;
            model.shelfStock.TryGetValue(def.id, out count);
            if (def.id != Ingredient.Potato && count != 0) ok = false;
        }
        ok &= model.commerce != null && model.commerce.UnlockedCount == 1 &&
              model.commerce.LockedCount == 5 && model.reviews.RoundId == "R1" &&
              model.commerce.RoundId == "R1";
        ok &= OccupiedSlots(model) == 4;
        ok &= model.slots[Spot.BowlShelf] != null && model.slots[Spot.BowlShelf].kind == Kind.Bowl;
        ok &= model.slots[Spot.ToolShelf] != null && model.slots[Spot.ToolShelf].kind == Kind.Mixer;
        ok &= model.slots[Spot.PlateShelf] != null && model.slots[Spot.PlateShelf].kind == Kind.Plate;
        ok &= model.slots[Spot.ExtinguisherShelf] != null && model.slots[Spot.ExtinguisherShelf].kind == Kind.Extinguisher;
        summary = EconomyText(model);
        return ok;
    }

    static string Fingerprint(KitchenModel model)
    {
        if (model == null) return "MODEL_NULL";
        var sb = new StringBuilder(512);
        sb.Append("balance=").Append(model.balance).Append(";flour=").Append(model.flourStock);
        sb.Append(";moneyOnTable=").Append(model.moneyOnTable).Append(";stars=").Append(model.stars);
        sb.Append(";held=").Append(ItemText(model.held)).Append(";pan=").Append(ItemText(model.pan));
        sb.Append(";wait=").Append(model.waitingTime.ToString("0.0000", CultureInfo.InvariantCulture));
        sb.Append(";bake=").Append(model.bakeTime.ToString("0.0000", CultureInfo.InvariantCulture));
        sb.Append(";served=").Append(model.served).Append(";settled=").Append(model.settled);
        sb.Append(";book=").Append(model.book == null ? -1 : model.book.index);
        foreach (Spot spot in Enum.GetValues(typeof(Spot)))
        {
            Item item;
            model.slots.TryGetValue(spot, out item);
            sb.Append(";slot.").Append(spot).Append('=').Append(ItemText(item));
        }
        foreach (IngredientDef def in Ingredients.All)
        {
            int count;
            model.shelfStock.TryGetValue(def.id, out count);
            sb.Append(";stock.").Append(def.id).Append('=').Append(count);
        }
        sb.Append(";reviewRound=").Append(model.reviews.RoundId).Append(";reviews=").Append(model.reviews.Count);
        if (model.commerce == null) sb.Append(";commerce=null");
        else
        {
            sb.Append(";unlocked=").Append(model.commerce.UnlockedCount).Append(";locked=").Append(model.commerce.LockedCount);
            sb.Append(";commerceRound=").Append(model.commerce.RoundId).Append(";box=").Append(model.commerce.BoxWaiting);
            sb.Append(";events=").Append(model.commerce.events == null ? -1 : model.commerce.events.Count);
        }
        sb.Append(";wash=").Append(model.wash == null ? "null" : model.wash.Running + ":" + model.wash.Elapsed.ToString("0.0000", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    static string EconomyText(KitchenModel model)
    {
        if (model == null) return "MODEL_NULL";
        var sb = new StringBuilder();
        sb.Append("balance=").Append(model.balance).Append(";flour=").Append(model.flourStock);
        sb.Append(";potato=").Append(model.potatoStock);
        foreach (IngredientDef def in Ingredients.All) if (def.id != Ingredient.Potato)
        {
            int count;
            model.shelfStock.TryGetValue(def.id, out count);
            sb.Append(';').Append(def.id).Append('=').Append(count);
        }
        sb.Append(";locked=").Append(model.commerce == null ? -1 : model.commerce.LockedCount);
        sb.Append(";unlocked=").Append(model.commerce == null ? -1 : model.commerce.UnlockedCount);
        sb.Append(";rounds=").Append(model.reviews.RoundId).Append('/').Append(model.commerce == null ? "" : model.commerce.RoundId);
        return sb.ToString();
    }

    static int OccupiedSlots(KitchenModel model)
    {
        int count = 0;
        foreach (Item item in model.slots.Values) if (item != null) count++;
        return count;
    }

    static string ItemText(Item item) { return item == null ? "-" : item.kind.ToString(); }

    /// <summary>
    /// 合成来源检查：runtime visual 与 record.prefabOrTexture 指向的 Resources prefab 必须都带同一个
    /// 无脚本 marker。EditMode 下 Object.Instantiate 的 clone 可能没有 prefab-link，因此 link 只作附带记录。
    /// </summary>
    static string VisualMatchesRecord(GameObject visual, M3AssetRecord record, string marker)
    {
        if (visual == null || record == null) return "missing";
        GameObject expected = Resources.Load<GameObject>(record.prefabOrTexture);
        if (expected == null) return "expected-resource-missing(" + record.prefabOrTexture + ")";
        if (!HasMarker(expected, marker)) return "expected-marker-missing(" + marker + ")";
        if (!HasMarker(visual, marker)) return "visual-marker-missing(" + marker + ")";
        bool linked = PrefabUtility.GetCorrespondingObjectFromSource<GameObject>(visual) == expected;
        return linked ? "marker-match+prefab-link" : "marker-match";
    }

    static bool HasMarker(GameObject root, string marker)
    {
        if (root == null || string.IsNullOrEmpty(marker)) return false;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == marker) return true;
        return false;
    }

    static int CountPlayerVisuals(GameObject root)
    {
        if (root == null) return -1;
        int count = 0;
        foreach (Transform child in root.transform)
            if (child.gameObject.activeSelf && child.name.StartsWith("Formal player visual ", StringComparison.Ordinal)) count++;
        return count;
    }

    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static object PrivateField(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new MissingFieldException(target.GetType().FullName, name);
        return field.GetValue(target);
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new MissingFieldException(target.GetType().FullName, name);
        field.SetValue(target, value);
    }

    static void SetProperty(object target, string name, object value)
    {
        PropertyInfo property = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        MethodInfo setter = property == null ? null : property.GetSetMethod(true);
        if (setter == null) throw new MissingMethodException(target.GetType().FullName, "set_" + name);
        setter.Invoke(target, new[] { value });
    }

    static string ResourceKey(string assetPath)
    {
        const string prefix = "Assets/Resources/";
        if (!assetPath.StartsWith(prefix, StringComparison.Ordinal) || !assetPath.EndsWith(".prefab", StringComparison.Ordinal))
            throw new InvalidOperationException("Fixture prefab must be under Assets/Resources: " + assetPath);
        return assetPath.Substring(prefix.Length, assetPath.Length - prefix.Length - ".prefab".Length);
    }

    static string FullProjectPath(string assetPath)
    {
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath.Replace('/', Path.DirectorySeparatorChar)));
    }

    static string EvidenceDirectory()
    {
        string custom = ArgValue("-evidence-dir");
        if (!string.IsNullOrEmpty(custom)) return Path.GetFullPath(custom);
        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        return Path.GetFullPath(Path.Combine(projectRoot, "..", "outputs", "M3-D2", "confirm-fixture"));
    }

    static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static void WriteEvidence(FixtureResult result)
    {
        Directory.CreateDirectory(result.evidenceDirectory);
        File.WriteAllText(Path.Combine(result.evidenceDirectory, "m3-d2-confirm-fixture.json"),
            JsonUtility.ToJson(result, true), new UTF8Encoding(false));
        var csv = new StringBuilder();
        csv.AppendLine("caseId,playerId,selectAccepted,confirmTrueCount,startsAccepted,started,selected,confirmed,visual,visualMarker,visualResource,activeSelfVisuals,rootSame,controllerSame,modelSame,roundIdsSame,fingerprintSame,verdict");
        foreach (CaseRow row in result.cases)
            csv.AppendLine(Csv(row.caseId) + "," + Csv(row.playerId) + "," + row.selectAccepted + "," +
                row.confirmTrueCount + "," + row.startsAccepted + "," + row.started + "," +
                Csv(row.selectedAfter) + "," + Csv(row.confirmedAfter) + "," + Csv(row.visualName) + "," +
                Csv(row.visualMarker) + "," + Csv(row.visualResource) + "," +
                row.activeSelfVisuals + "," + row.rootSame + "," + row.controllerSame + "," +
                row.modelSame + "," + row.roundIdsSame + "," + row.modelFingerprintSame + "," + Csv(row.verdict));
        File.WriteAllText(Path.Combine(result.evidenceDirectory, "m3-d2-confirm-fixture.csv"),
            csv.ToString(), new UTF8Encoding(false));
    }

    static string Csv(string value) { return "\"" + (value ?? "").Replace("\"", "\"\"") + "\""; }
}