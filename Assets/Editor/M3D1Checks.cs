using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// M3-D1 的唯一自动检查入口。只判资源/空间/场景合同以及正式启动拒绝；
/// V1/V2/V4 和人工验收始终 NOT_EXECUTED，缺件被正确阻断是自动检查通过。
/// </summary>
public static class M3D1Checks
{
    public const string M3MainScenePath = "Assets/Scenes/M3Main.unity";
    public const string FirstOrderScenePath = "Assets/Scenes/FirstOrder.unity";
    const float VectorEpsilon = M3AssetManifest.VectorEpsilon;

    public sealed class CheckIssue
    {
        public string code;
        public string assetId;
        public string message;
    }

    public sealed class AssetRow
    {
        public string assetId;
        public string roleOrState;
        public string sourcePath;
        public string guid;
        public string prefabOrTexture;
        public string load;
        public string dependencies;
        public string geometry;
        public string code;
        public string verdict;
    }

    public sealed class StationRow
    {
        public string spot;
        public string baselineCenter;
        public string worldCenter;
        public string baselineForward;
        public string worldForward;
        public string baselineApproach;
        public string counterHeight;
        public string counterDepth;
        public string manifestAssetId;
        public string manifestCenter;
        public string manifestForward;
        public string manifestApproach;
        public string manifestHeight;
        public string manifestDepth;
        public string verdict;
        public string codes;
    }

    public sealed class SceneRow
    {
        public string kind;
        public string path;
        public string detail;
        public string value;
        public string verdict;
    }

    public sealed class CaseRow
    {
        public string caseId;
        public string input;
        public string expect;
        public string actual;
        public string verdict;
    }

    public sealed class GateResult
    {
        public bool Blocked = true;
        public bool InternalFailure;
        public string status = "BLOCKED";
        public string manifestStatus = "MISSING";
        public string startedAt;
        public string evidenceDirectory;
        public readonly List<CheckIssue> issues = new List<CheckIssue>();
        public readonly List<AssetRow> assets = new List<AssetRow>();
        public readonly List<StationRow> stations = new List<StationRow>();
        public readonly List<SceneRow> scene = new List<SceneRow>();
        public readonly List<CaseRow> cases = new List<CaseRow>();
    }

    sealed class WorldFact
    {
        public Vector3 center;
        public Vector3 forward;
    }

    public static void Run()
    {
        string dir = CheckEvidenceDirectory;
        Directory.CreateDirectory(dir);
        GateResult gate;
        int exitCode;
        try
        {
            gate = EvaluateGate(dir, true);
            exitCode = gate.InternalFailure ? 1 : 0;
        }
        catch (Exception error)
        {
            gate = NewGate(dir);
            AddIssue(gate, "SELF_CHECK_EXCEPTION", "", error.GetType().Name + ": " + error.Message);
            gate.InternalFailure = true;
            gate.Blocked = true;
            gate.status = "BLOCKED";
            TryWriteAll(gate);
            exitCode = 1;
        }

        Debug.Log("M3_D1_CHECK_" + (exitCode == 0 ? "PASS" : "FAIL")
            + " gate=" + gate.status
            + " issues=" + gate.issues.Count
            + " formal_assets=" + (gate.Blocked ? "BLOCKED" : "READY")
            + " V1=NOT_EXECUTED V2=NOT_EXECUTED V4=NOT_EXECUTED"
            + " -> " + dir);
        if (Application.isBatchMode) EditorApplication.Exit(exitCode);
    }

    [MenuItem("Meow Kitchen/M3-D1/Run Gate Checks")]
    static void RunMenu() { Run(); }

    internal static GateResult EvaluateBuildGate(string evidenceDirectory)
    {
        return EvaluateGate(evidenceDirectory, false);
    }

    static GateResult EvaluateGate(string evidenceDirectory, bool runSelfChecks)
    {
        GateResult gate = NewGate(string.IsNullOrEmpty(evidenceDirectory)
            ? BuildOutputRoot()
            : Path.GetFullPath(evidenceDirectory));
        Directory.CreateDirectory(gate.evidenceDirectory);

        M3AssetManifest manifest;
        LoadManifest(gate, out manifest);
        string oldScenePath = SceneManager.GetActiveScene().path;
        try
        {
            Dictionary<Spot, WorldFact> worldFacts = CaptureWorldFacts(gate);
            AuditAssets(gate, manifest);
            AuditStations(gate, manifest, worldFacts);

            if (runSelfChecks)
            {
                RunRequirementsContractCases(gate);
                RunManifestFixtureCases(gate);
                RunPrepareChecks(gate, oldScenePath);
            }

            InspectM3Main(gate);
            if (runSelfChecks) RunFormalStartCases(gate);
        }
        finally
        {
            RestoreScene(oldScenePath);
        }

        gate.Blocked = gate.issues.Count > 0;
        gate.status = gate.Blocked ? "BLOCKED" : "READY";
        WriteAll(gate);
        return gate;
    }

    static GateResult NewGate(string directory)
    {
        return new GateResult
        {
            startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            evidenceDirectory = Path.GetFullPath(directory),
            Blocked = true,
            status = "BLOCKED"
        };
    }

    static string BuildOutputRoot()
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-D1"));
    }

    static string CheckEvidenceDirectory
    {
        get
        {
            string custom = ArgValue("-evidence-dir");
            if (!string.IsNullOrEmpty(custom)) return Path.GetFullPath(custom);
            return Path.Combine(BuildOutputRoot(), "checks");
        }
    }

    static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static void AddIssue(GateResult gate, string code, string assetId, string message)
    {
        string id = assetId ?? "";
        string detail = message ?? "";
        foreach (CheckIssue existing in gate.issues)
            if (existing.code == code && existing.assetId == id && existing.message == detail) return;
        gate.issues.Add(new CheckIssue { code = code, assetId = id, message = detail });
    }

    static void LoadManifest(GateResult gate, out M3AssetManifest manifest)
    {
        manifest = null;
        string[] errors;
        bool loaded = M3AssetManifest.TryLoad(out manifest, out errors);
        if (manifest == null)
        {
            gate.manifestStatus = loaded ? "MISSING" : "INVALID_OR_MISSING";
            if (errors == null || errors.Length == 0)
                AddIssue(gate, "MANIFEST_NOT_READY", "", "M3AssetManifest.TryLoad did not return a manifest.");
            else
                foreach (string error in errors)
                    AddIssue(gate, "MANIFEST_LOAD_ERROR", "", error);
            gate.assets.Add(BlockedAsset("(manifest)", "MANIFEST_NOT_READY", "required rows are BLOCKED; no local Requirements copy is allowed."));
            return;
        }

        M3AssetIssue[] validated = manifest.Validate(null);
        if (validated != null)
            foreach (M3AssetIssue issue in validated)
                if (issue != null) AddIssue(gate, issue.code, issue.assetId, issue.message);

        if (!loaded)
        {
            int count = errors == null ? 0 : errors.Length;
            AddIssue(gate, "MANIFEST_NOT_READY", "", "TryLoad returned false with " + count + " error(s); structured Validate issues are recorded.");
            gate.manifestStatus = "NOT_READY";
        }
        else gate.manifestStatus = "READY";
    }

    static AssetRow BlockedAsset(string id, string code, string message)
    {
        return new AssetRow
        {
            assetId = id,
            sourcePath = "",
            guid = "",
            prefabOrTexture = "",
            load = message,
            dependencies = "NOT_EVALUATED",
            geometry = "NOT_EVALUATED",
            code = code,
            verdict = "BLOCKED"
        };
    }

    static void AuditAssets(GateResult gate, M3AssetManifest manifest)
    {
        if (manifest == null) return;

        Dictionary<string, M3AssetRecord> byId = new Dictionary<string, M3AssetRecord>(StringComparer.Ordinal);
        if (manifest.assets != null)
            foreach (M3AssetRecord record in manifest.assets)
                if (record != null && !string.IsNullOrEmpty(record.assetId) && !byId.ContainsKey(record.assetId))
                    byId.Add(record.assetId, record);

        Dictionary<string, List<string>> validationCodes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        M3AssetIssue[] validation = manifest.Validate(null);
        if (validation != null)
        {
            foreach (M3AssetIssue issue in validation)
            {
                if (issue == null || string.IsNullOrEmpty(issue.assetId) || string.IsNullOrEmpty(issue.code)) continue;
                List<string> codes;
                if (!validationCodes.TryGetValue(issue.assetId, out codes))
                {
                    codes = new List<string>();
                    validationCodes.Add(issue.assetId, codes);
                }
                if (!codes.Contains(issue.code)) codes.Add(issue.code);
            }
        }

        HashSet<string> requiredIds = new HashSet<string>(StringComparer.Ordinal);
        Dictionary<string, string> guidByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (M3Requirement requirement in M3AssetRequirements.All)
        {
            requiredIds.Add(requirement.assetId);
            M3AssetRecord record = manifest.Find(requirement.assetId);
            if (record == null)
            {
                AddIssue(gate, "REQUIRED_ASSET_MISSING", requirement.assetId, "Required row is not delivered.");
                AssetRow missing = BlockedAsset(requirement.assetId, "REQUIRED_ASSET_MISSING", "record missing");
                missing.roleOrState = requirement.roleOrState;
                gate.assets.Add(missing);
                continue;
            }

            List<string> codes = new List<string>();
            if (validationCodes.TryGetValue(requirement.assetId, out List<string> manifestCodes))
                foreach (string manifestCode in manifestCodes)
                    if (!codes.Contains(manifestCode)) codes.Add(manifestCode);
            if (!string.Equals(record.roleOrState, requirement.roleOrState, StringComparison.Ordinal))
            {
                AddIssue(gate, "ROLE_BINDING_MISMATCH", requirement.assetId,
                    "expected roleOrState=" + requirement.roleOrState + " actual=" + (record.roleOrState ?? ""));
                AddCode(codes, "ROLE_BINDING_MISMATCH");
            }

            bool allLocatorsEmpty = string.IsNullOrWhiteSpace(record.sourcePath)
                && string.IsNullOrWhiteSpace(record.guid)
                && string.IsNullOrWhiteSpace(record.prefabOrTexture);
            string load;
            string dependencies;
            string geometry;
            string actualGuid = "";
            GameObject loaded = null;

            if (allLocatorsEmpty)
            {
                load = "NOT_DELIVERED";
                dependencies = "NOT_EVALUATED";
                geometry = "NOT_EVALUATED";
                AddCode(codes, M3AssetManifest.NotDeliveredCode);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(record.sourcePath) || !record.sourcePath.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    AddIssue(gate, "SOURCE_PATH_INVALID", requirement.assetId, record.sourcePath ?? "");
                    AddCode(codes, "SOURCE_PATH_INVALID");
                }
                else
                {
                    actualGuid = AssetDatabase.AssetPathToGUID(record.sourcePath);
                    if (string.IsNullOrEmpty(actualGuid))
                    {
                        AddIssue(gate, "SOURCE_PATH_MISSING", requirement.assetId, record.sourcePath);
                        AddCode(codes, "SOURCE_PATH_MISSING");
                    }
                    if (!string.IsNullOrWhiteSpace(record.guid)
                        && !string.Equals(record.guid, actualGuid, StringComparison.OrdinalIgnoreCase))
                    {
                        AddIssue(gate, "ASSET_GUID_MISMATCH", requirement.assetId,
                            "manifest=" + record.guid + " actual=" + actualGuid);
                        AddCode(codes, "ASSET_GUID_MISMATCH");
                    }
                    string priorGuid;
                    if (guidByPath.TryGetValue(record.sourcePath, out priorGuid) && priorGuid != actualGuid)
                    {
                        AddIssue(gate, "SOURCE_GUID_NOT_ONE_TO_ONE", requirement.assetId, record.sourcePath);
                        AddCode(codes, "SOURCE_GUID_NOT_ONE_TO_ONE");
                    }
                    else guidByPath[record.sourcePath] = actualGuid;
                }

                if (string.IsNullOrWhiteSpace(record.prefabOrTexture))
                {
                    AddIssue(gate, "PREFAB_OR_TEXTURE_PATH_MISSING", requirement.assetId, "");
                    AddCode(codes, "PREFAB_OR_TEXTURE_PATH_MISSING");
                    load = "MISSING_RESOURCE_KEY";
                }
                else
                {
                    loaded = Resources.Load<GameObject>(record.prefabOrTexture);
                    load = loaded == null ? "LOAD_FAILED" : "LOADED";
                    if (loaded == null)
                    {
                        AddIssue(gate, "PREFAB_LOAD_FAILED", requirement.assetId, record.prefabOrTexture);
                        AddCode(codes, "PREFAB_LOAD_FAILED");
                    }
                    else if (!string.IsNullOrWhiteSpace(record.sourcePath))
                    {
                        GameObject sourceObject = AssetDatabase.LoadAssetAtPath<GameObject>(record.sourcePath);
                        if (sourceObject == null)
                        {
                            AddIssue(gate, "SOURCE_NOT_GAMEOBJECT", requirement.assetId, record.sourcePath);
                            AddCode(codes, "SOURCE_NOT_GAMEOBJECT");
                        }
                        else if (sourceObject != loaded)
                        {
                            AddIssue(gate, "RESOURCE_PREFAB_NOT_SAME_OBJECT", requirement.assetId,
                                record.prefabOrTexture + " != " + record.sourcePath);
                            AddCode(codes, "RESOURCE_PREFAB_NOT_SAME_OBJECT");
                        }
                    }
                }

                dependencies = AuditDependencies(gate, requirement.assetId, record.sourcePath, codes);
                geometry = AuditGeometry(gate, requirement, loaded, record, codes);
            }

            if (record.localScale == Vector3.zero)
                AddCode(codes, "LOCAL_SCALE_NOT_POSITIVE");

            gate.assets.Add(new AssetRow
            {
                assetId = requirement.assetId,
                roleOrState = record.roleOrState ?? "",
                sourcePath = record.sourcePath ?? "",
                guid = string.IsNullOrEmpty(record.guid) ? actualGuid : record.guid,
                prefabOrTexture = record.prefabOrTexture ?? "",
                load = load,
                dependencies = dependencies,
                geometry = geometry,
                code = string.Join("|", codes.ToArray()),
                verdict = allLocatorsEmpty ? "BLOCKED" : codes.Count == 0 ? "PASS" : "FAIL"
            });
        }

        if (manifest.assets != null)
        {
            foreach (M3AssetRecord record in manifest.assets)
            {
                if (record == null || string.IsNullOrEmpty(record.assetId) || requiredIds.Contains(record.assetId)) continue;
                AddIssue(gate, "ASSET_NOT_IN_REQUIREMENTS", record.assetId, record.roleOrState ?? "");
                gate.assets.Add(new AssetRow
                {
                    assetId = record.assetId,
                    roleOrState = record.roleOrState ?? "",
                    sourcePath = record.sourcePath ?? "",
                    guid = record.guid ?? "",
                    prefabOrTexture = record.prefabOrTexture ?? "",
                    load = "NOT_EVALUATED",
                    dependencies = "NOT_EVALUATED",
                    geometry = "NOT_EVALUATED",
                    code = "ASSET_NOT_IN_REQUIREMENTS",
                    verdict = "FAIL"
                });
            }
        }
    }

    static string AuditDependencies(GateResult gate, string assetId, string sourcePath, List<string> codes)
    {
        if (string.IsNullOrEmpty(sourcePath) || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(sourcePath)))
            return "NOT_EVALUATED";
        string[] dependencies = AssetDatabase.GetDependencies(sourcePath, true);
        List<string> missing = new List<string>();
        foreach (string dependency in dependencies)
        {
            if (string.Equals(dependency, sourcePath, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(dependency))) missing.Add(dependency);
        }
        if (missing.Count > 0)
        {
            AddIssue(gate, "ASSET_DEPENDENCY_MISSING", assetId, string.Join("|", missing.ToArray()));
            AddCode(codes, "ASSET_DEPENDENCY_MISSING");
            return "MISSING:" + string.Join("|", missing.ToArray());
        }
        return "OK:" + dependencies.Length;
    }

    static string AuditGeometry(GateResult gate, M3Requirement requirement, GameObject prefab, M3AssetRecord record, List<string> codes)
    {
        if (prefab == null) return "NOT_LOADED";
        Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
        SkinnedMeshRenderer[] skinned = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Collider[] colliders = prefab.GetComponentsInChildren<Collider>(true);
        MeshFilter[] meshes = prefab.GetComponentsInChildren<MeshFilter>(true);
        string value = "renderers=" + renderers.Length + "|skinned=" + skinned.Length
            + "|colliders=" + colliders.Length + "|meshFilters=" + meshes.Length
            + "|pivot=" + (string.IsNullOrWhiteSpace(record.pivot) ? "MISSING" : "SET")
            + "|colliderNotes=" + (string.IsNullOrWhiteSpace(record.colliderNotes) ? "MISSING" : "SET");
        if (renderers.Length == 0)
        {
            AddIssue(gate, "ASSET_NO_RENDERER", requirement.assetId, value);
            AddCode(codes, "ASSET_NO_RENDERER");
        }
        return value;
    }

    static void AuditStations(GateResult gate, M3AssetManifest manifest, Dictionary<Spot, WorldFact> worldFacts)
    {
        M3StationBinding[] expected = M3StationCatalog.All;
        if (expected == null || expected.Length != M3AssetRequirements.ExpectedStationCount)
        {
            AddIssue(gate, "STATION_CATALOG_COUNT_MISMATCH", "",
                "expected=" + M3AssetRequirements.ExpectedStationCount + " catalog=" + (expected == null ? 0 : expected.Length));
            gate.InternalFailure = true;
        }

        Dictionary<string, M3StationBinding> actualBySpot = new Dictionary<string, M3StationBinding>(StringComparer.Ordinal);
        if (manifest != null && manifest.stations != null)
        {
            if (manifest.stations.Length != M3AssetRequirements.ExpectedStationCount)
                AddIssue(gate, "STATION_COUNT_MISMATCH", "", "manifest=" + manifest.stations.Length);
            foreach (M3StationBinding actual in manifest.stations)
            {
                if (actual == null) { AddIssue(gate, "STATION_RECORD_NULL", "", ""); continue; }
                if (M3StationCatalog.Find(actual.spot) == null)
                {
                    AddIssue(gate, "UNKNOWN_STATION", actual.assetId, actual.spot ?? "");
                    continue;
                }
                if (actualBySpot.ContainsKey(actual.spot))
                {
                    AddIssue(gate, "STATION_DUPLICATE", actual.assetId, actual.spot);
                    continue;
                }
                actualBySpot.Add(actual.spot, actual);
            }
        }

        foreach (M3StationBinding binding in expected)
        {
            List<string> codes = new List<string>();
            WorldFact world;
            bool hasWorld = worldFacts.TryGetValue(ParseSpot(binding.spot), out world);
            if (!hasWorld) AddCode(codes, "WORLD_FACT_MISSING");
            else
            {
                if (!VectorsClose(world.center, binding.localPosition))
                {
                    AddIssue(gate, "STATION_BASELINE_CENTER_DRIFT", binding.assetId, Vec(world.center) + " vs " + Vec(binding.localPosition));
                    AddCode(codes, "STATION_BASELINE_CENTER_DRIFT");
                }
                if (!VectorsClose(world.forward, binding.stationForward))
                {
                    AddIssue(gate, "STATION_BASELINE_FORWARD_DRIFT", binding.assetId, Vec(world.forward) + " vs " + Vec(binding.stationForward));
                    AddCode(codes, "STATION_BASELINE_FORWARD_DRIFT");
                }
            }

            Vector3 catalogApproach = binding.localPosition - binding.stationForward.normalized * binding.approachDistance;
            if (!VectorsClose(binding.approachPosition, catalogApproach))
            {
                AddIssue(gate, "STATION_CATALOG_APPROACH_ROUTE_MISMATCH", binding.assetId,
                    "catalog=" + Vec(binding.approachPosition) + " route=" + Vec(catalogApproach));
                AddCode(codes, "STATION_CATALOG_APPROACH_ROUTE_MISMATCH");
                gate.InternalFailure = true;
            }

            if (!InRange(binding.counterHeight, M3StationCatalog.CounterHeight, M3StationCatalog.CounterHeightTolerance))
                AddCode(codes, "STATION_CATALOG_HEIGHT_OUT_OF_RANGE");
            if (!InRange(binding.counterDepth, M3StationCatalog.CounterDepth, M3StationCatalog.CounterDepthTolerance))
                AddCode(codes, "STATION_CATALOG_DEPTH_OUT_OF_RANGE");
            if (!InRange(binding.approachDistance, M3StationCatalog.ApproachDistance, M3StationCatalog.ApproachDistanceTolerance))
                AddCode(codes, "STATION_CATALOG_APPROACH_DISTANCE_OUT_OF_RANGE");

            M3StationBinding actual;
            bool hasBinding = actualBySpot.TryGetValue(binding.spot, out actual);
            if (manifest == null) AddCode(codes, "MANIFEST_MISSING");
            else if (!hasBinding)
            {
                AddIssue(gate, "STATION_MISSING", binding.assetId, binding.spot);
                AddCode(codes, "STATION_MISSING");
            }
            else
            {
                if (!string.Equals(actual.assetId, binding.assetId, StringComparison.Ordinal))
                {
                    AddIssue(gate, "STATION_ASSET_BINDING_MISMATCH", binding.assetId, actual.assetId ?? "");
                    AddCode(codes, "STATION_ASSET_BINDING_MISMATCH");
                }
                if (!VectorsClose(actual.localPosition, binding.localPosition))
                {
                    AddIssue(gate, "STATION_CENTER_MISMATCH", binding.assetId, Vec(actual.localPosition));
                    AddCode(codes, "STATION_CENTER_MISMATCH");
                }
                if (!VectorsClose(actual.localEulerAngles, binding.localEulerAngles))
                {
                    AddIssue(gate, "STATION_ROTATION_MISMATCH", binding.assetId, Vec(actual.localEulerAngles));
                    AddCode(codes, "STATION_ROTATION_MISMATCH");
                }
                if (!VectorsClose(actual.stationForward, binding.stationForward))
                {
                    AddIssue(gate, "STATION_FORWARD_MISMATCH", binding.assetId, Vec(actual.stationForward));
                    AddCode(codes, "STATION_FORWARD_MISMATCH");
                }
                if (!InRange(actual.counterHeight, M3StationCatalog.CounterHeight, M3StationCatalog.CounterHeightTolerance))
                    AddCode(codes, "STATION_COUNTER_HEIGHT_OUT_OF_RANGE");
                if (!InRange(actual.counterDepth, M3StationCatalog.CounterDepth, M3StationCatalog.CounterDepthTolerance))
                    AddCode(codes, "STATION_COUNTER_DEPTH_OUT_OF_RANGE");
                if (!InRange(actual.approachDistance, M3StationCatalog.ApproachDistance, M3StationCatalog.ApproachDistanceTolerance))
                    AddCode(codes, "STATION_APPROACH_DISTANCE_OUT_OF_RANGE");
                if (IsFinite(actual.approachDistance))
                {
                    Vector3 routeApproach = actual.localPosition - actual.stationForward * actual.approachDistance;
                    if (!VectorsClose(actual.approachPosition, routeApproach))
                    {
                        AddIssue(gate, "STATION_APPROACH_POSITION_MISMATCH", binding.assetId, Vec(actual.approachPosition));
                        AddCode(codes, "STATION_APPROACH_POSITION_MISMATCH");
                    }
                }
            }

            gate.stations.Add(new StationRow
            {
                spot = binding.spot,
                baselineCenter = Vec(binding.localPosition),
                worldCenter = hasWorld ? Vec(world.center) : "",
                baselineForward = Vec(binding.stationForward),
                worldForward = hasWorld ? Vec(world.forward) : "",
                baselineApproach = Vec(binding.approachPosition),
                counterHeight = Float(binding.counterHeight),
                counterDepth = Float(binding.counterDepth),
                manifestAssetId = actual == null ? "" : actual.assetId,
                manifestCenter = actual == null ? "" : Vec(actual.localPosition),
                manifestForward = actual == null ? "" : Vec(actual.stationForward),
                manifestApproach = actual == null ? "" : Vec(actual.approachPosition),
                manifestHeight = actual == null ? "" : Float(actual.counterHeight),
                manifestDepth = actual == null ? "" : Float(actual.counterDepth),
                verdict = manifest == null ? "BLOCKED" : codes.Count == 0 ? "PASS" : "FAIL",
                codes = string.Join("|", codes.ToArray())
            });
        }
    }

    static Dictionary<Spot, WorldFact> CaptureWorldFacts(GateResult gate)
    {
        Dictionary<Spot, WorldFact> result = new Dictionary<Spot, WorldFact>();
        string oldPath = SceneManager.GetActiveScene().path;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("M3D1 baseline world");
            KitchenWorld world = root.AddComponent<KitchenWorld>();
            world.Build();
            foreach (KeyValuePair<Spot, StationTarget> pair in world.stations)
                if (pair.Value != null)
                    result[pair.Key] = new WorldFact { center = pair.Value.position, forward = pair.Value.transform.forward };
            if (result.Count != M3AssetRequirements.ExpectedStationCount)
                AddIssue(gate, "WORLD_STATION_COUNT_MISMATCH", "", "world=" + result.Count);
        }
        catch (Exception error)
        {
            AddIssue(gate, "WORLD_BASELINE_CAPTURE_EXCEPTION", "", error.GetType().Name + ": " + error.Message);
            gate.InternalFailure = true;
        }
        finally
        {
            RestoreScene(oldPath);
        }
        return result;
    }

    static void RunRequirementsContractCases(GateResult gate)
    {
        int fillingCount = M3AssetRequirements.CountOf(M3RequirementCategory.Filling);
        int ingredientCount = M3AssetRequirements.CountOf(M3RequirementCategory.Ingredient);
        int stationCount = M3AssetRequirements.CountOf(M3RequirementCategory.Station);
        int dirtyPlateCount = M3AssetRequirements.CountOf(M3RequirementCategory.DirtyPlate);
        int playerCount = M3AssetRequirements.CountOf(M3RequirementCategory.Player);
        int customerCount = M3AssetRequirements.CountOf(M3RequirementCategory.Customer);
        int npcCount = M3AssetRequirements.CountOf(M3RequirementCategory.Npc);

        ContractCase(gate, "REQ-FILLING", "M3RequirementCategory.Filling", 6, fillingCount);
        ContractCase(gate, "REQ-INGREDIENT", "M3RequirementCategory.Ingredient", 7, ingredientCount);
        ContractCase(gate, "REQ-STATION", "M3RequirementCategory.Station", M3AssetRequirements.ExpectedStationCount, stationCount);
        ContractCase(gate, "REQ-DIRTY-PLATE", "M3RequirementCategory.DirtyPlate", 4, dirtyPlateCount);
        ContractCase(gate, "REQ-PLAYER", "M3RequirementCategory.Player", 4, playerCount);
        ContractCase(gate, "REQ-CUSTOMER", "M3RequirementCategory.Customer", 3, customerCount);
        ContractCase(gate, "REQ-NPC", "M3RequirementCategory.Npc", 1, npcCount);
        gate.cases.Add(Case("REQ-TOTAL", "M3AssetRequirements.All.Length", "> 0", M3AssetRequirements.All.Length.ToString(CultureInfo.InvariantCulture),
            M3AssetRequirements.All.Length > 0 ? "PASS" : "FAIL"));
        if (M3AssetRequirements.All.Length <= 0)
        {
            AddIssue(gate, "REQUIREMENTS_EMPTY", "", "");
            gate.InternalFailure = true;
        }
    }

    static void ContractCase(GateResult gate, string id, string input, int expected, int actual)
    {
        bool ok = expected == actual;
        gate.cases.Add(Case(id, input, expected.ToString(CultureInfo.InvariantCulture), actual.ToString(CultureInfo.InvariantCulture), ok ? "PASS" : "FAIL"));
        if (!ok)
        {
            AddIssue(gate, "REQUIREMENTS_CATEGORY_COUNT_MISMATCH", id, "expected=" + expected + " actual=" + actual);
            gate.InternalFailure = true;
        }
    }

    static void RunManifestFixtureCases(GateResult gate)
    {
        M3AssetManifest units = FixtureManifest();
        units.units = "cm";
        gate.cases.Add(IssueCase("FIXTURE-UNITS", "units=cm", "UNITS_INVALID", units));

        M3AssetManifest axis = FixtureManifest();
        axis.upAxis = "Z";
        gate.cases.Add(IssueCase("FIXTURE-AXIS", "upAxis=Z", "UP_AXIS_INVALID", axis));

        M3AssetManifest empty = FixtureManifest();
        empty.assets = new M3AssetRecord[0];
        gate.cases.Add(IssueCase("FIXTURE-MISSING-REQUIRED", "assets empty", "REQUIRED_ASSET_MISSING", empty));

        M3AssetManifest duplicates = FixtureManifest();
        M3AssetRecord duplicate = CloneRecord(duplicates.assets[1]);
        duplicate.assetId = duplicates.assets[0].assetId;
        duplicates.assets[1] = duplicate;
        gate.cases.Add(IssueCase("FIXTURE-DUPLICATE-ASSET", "duplicate assetId", "ASSET_ID_DUPLICATE", duplicates));

        M3AssetManifest duplicateRole = FixtureManifest();
        M3AssetRecord duplicateRoleRecord = CloneRecord(duplicateRole.assets[1]);
        duplicateRoleRecord.roleOrState = duplicateRole.assets[0].roleOrState;
        duplicateRole.assets[1] = duplicateRoleRecord;
        gate.cases.Add(IssueCase("FIXTURE-DUPLICATE-ROLE", "duplicate roleOrState", "ROLE_STATE_DUPLICATE", duplicateRole));

        M3AssetManifest nonfinite = FixtureManifest();
        M3AssetRecord finiteRecord = nonfinite.assets[0];
        finiteRecord.sourcePath = "Assets/Test.prefab";
        finiteRecord.guid = "0123456789abcdef0123456789abcdef";
        finiteRecord.prefabOrTexture = "M3Fixture";
        finiteRecord.pivot = "origin";
        finiteRecord.colliderNotes = "none";
        finiteRecord.localPosition = new Vector3(float.NaN, 0f, 0f);
        GameObject fixtureObject = new GameObject("M3 fixture");
        try
        {
            Func<string, GameObject> loader = delegate { return fixtureObject; };
            gate.cases.Add(IssueCase("FIXTURE-NONFINITE", "localPosition=NaN", "TRANSFORM_NON_FINITE", nonfinite, loader));
        }
        finally { UnityEngine.Object.DestroyImmediate(fixtureObject); }

        M3AssetManifest unknownStation = FixtureManifest();
        unknownStation.stations = CloneStations(M3StationCatalog.All);
        unknownStation.stations[0].spot = "NoSuchStation";
        gate.cases.Add(IssueCase("FIXTURE-UNKNOWN-STATION", "spot=NoSuchStation", "UNKNOWN_STATION", unknownStation));

        M3AssetManifest centerDrift = FixtureManifest();
        centerDrift.stations = CloneStations(M3StationCatalog.All);
        centerDrift.stations[0].localPosition += new Vector3(.01f, 0f, 0f);
        gate.cases.Add(IssueCase("FIXTURE-CENTER-DRIFT", "center+0.01m", "STATION_CENTER_MISMATCH", centerDrift));

        M3AssetManifest approachDrift = FixtureManifest();
        approachDrift.stations = CloneStations(M3StationCatalog.All);
        approachDrift.stations[0].approachPosition += new Vector3(.5f, 0f, 0f);
        gate.cases.Add(IssueCase("FIXTURE-APPROACH-DRIFT", "approach+0.5m", "STATION_APPROACH_POSITION_MISMATCH", approachDrift));

        bool malformedRejected = false;
        try
        {
            M3AssetManifest malformed = JsonUtility.FromJson<M3AssetManifest>("{");
            malformedRejected = malformed == null;
        }
        catch { malformedRejected = true; }
        gate.cases.Add(Case("FIXTURE-MALFORMED-JSON", "JsonUtility.FromJson(\"{\")", "reject",
            malformedRejected ? "reject" : "accept", malformedRejected ? "PASS" : "FAIL"));
        if (!malformedRejected)
        {
            AddIssue(gate, "MALFORMED_MANIFEST_ACCEPTED", "", "Malformed JSON was accepted.");
            gate.InternalFailure = true;
        }

        RunPositiveFixtureCases(gate);

        foreach (CaseRow row in gate.cases)
        {
            if (row.verdict == "FAIL")
            {
                AddIssue(gate, "CONTRACT_FIXTURE_FAILED", row.caseId, row.input + " -> " + row.actual);
                gate.InternalFailure = true;
            }
        }
    }

    static void RunPositiveFixtureCases(GateResult gate)
    {
        // Contract mocks only. They never claim that a real prefab, GUID or formal asset exists.
        M3AssetManifest positive = PositiveFixtureManifest();
        GameObject positiveObject = new GameObject("M3 contract-mock positive fixture");
        try
        {
            Func<string, GameObject> loader = delegate { return positiveObject; };
            M3AssetIssue[] positiveIssues = positive.Validate(loader);
            int positiveCount = positiveIssues == null ? 0 : positiveIssues.Length;
            string positiveDetail = positiveCount == 0 ? "0 issues" : positiveCount + " issues: " + FirstIssueCodes(positiveIssues, 5);
            gate.cases.Add(Case("FIXTURE-VALID-POSITIVE",
                "MOCK_ONLY_CONTRACT_NOT_ASSET_EVIDENCE: all " + M3AssetRequirements.All.Length
                    + " required records filled synthetically", "0 issues", positiveDetail,
                positiveCount == 0 ? "PASS" : "FAIL"));
            if (positiveCount != 0)
            {
                AddIssue(gate, "VALID_FIXTURE_REJECTED", "", positiveDetail);
                gate.InternalFailure = true;
            }

            M3AssetManifest tolerance = PositiveFixtureManifest();
            ApplyLegalStationEdges(tolerance.stations);
            M3AssetIssue[] toleranceIssues = tolerance.Validate(loader);
            int toleranceCount = toleranceIssues == null ? 0 : toleranceIssues.Length;
            string toleranceDetail = toleranceCount == 0 ? "0 issues" : toleranceCount + " issues: " + FirstIssueCodes(toleranceIssues, 5);
            gate.cases.Add(Case("FIXTURE-RANGE-AND-APPROACH",
                "MOCK_ONLY_CONTRACT_NOT_ASSET_EVIDENCE: legal height/depth/distance edges; approach=center-forward*distance",
                "0 issues", toleranceDetail, toleranceCount == 0 ? "PASS" : "FAIL"));
            if (toleranceCount != 0)
            {
                AddIssue(gate, "LEGAL_STATION_RANGE_FIXTURE_REJECTED", "", toleranceDetail);
                gate.InternalFailure = true;
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(positiveObject); }
    }

    static M3AssetManifest PositiveFixtureManifest()
    {
        M3AssetRecord[] records = new M3AssetRecord[M3AssetRequirements.All.Length];
        const string guid = "0123456789abcdef0123456789abcdef";
        for (int i = 0; i < records.Length; i++)
        {
            M3Requirement requirement = M3AssetRequirements.All[i];
            string safe = requirement.assetId.Replace('.', '_');
            records[i] = new M3AssetRecord
            {
                assetId = requirement.assetId,
                roleOrState = requirement.roleOrState,
                sourcePath = "Assets/M3D1Fixture/" + safe + ".prefab",
                guid = guid,
                prefabOrTexture = "M3D1Fixture/" + safe,
                pivot = "fixture-authored-origin",
                colliderNotes = requirement.requiresColliderNotes ? "fixture collider is separate from selection" : "",
                handBonePath = requirement.requiresHandBone ? "Armature/Hips/Hand" : "",
                localPosition = Vector3.zero,
                localEulerAngles = Vector3.zero,
                localScale = Vector3.one
            };
        }
        return new M3AssetManifest
        {
            version = M3AssetManifest.RequiredVersion,
            units = M3AssetManifest.RequiredUnits,
            upAxis = M3AssetManifest.RequiredUpAxis,
            assets = records,
            stations = CloneStations(M3StationCatalog.All)
        };
    }

    static void ApplyLegalStationEdges(M3StationBinding[] stations)
    {
        foreach (M3StationBinding station in stations)
        {
            station.counterHeight = M3StationCatalog.CounterHeight + M3StationCatalog.CounterHeightTolerance - .001f;
            station.counterDepth = M3StationCatalog.CounterDepth + M3StationCatalog.CounterDepthTolerance - .001f;
            station.approachDistance = M3StationCatalog.ApproachDistance + M3StationCatalog.ApproachDistanceTolerance - .001f;
            station.approachPosition = station.localPosition - station.stationForward * station.approachDistance;
        }
    }

    static string FirstIssueCodes(M3AssetIssue[] issues, int limit)
    {
        if (issues == null) return "";
        StringBuilder sb = new StringBuilder();
        int shown = 0;
        foreach (M3AssetIssue issue in issues)
        {
            if (shown >= limit) break;
            if (shown > 0) sb.Append('|');
            sb.Append(issue == null ? "NULL" : issue.code);
            shown++;
        }
        return sb.ToString();
    }

    static M3AssetManifest FixtureManifest()
    {
        return new M3AssetManifest
        {
            version = M3AssetManifest.RequiredVersion,
            units = M3AssetManifest.RequiredUnits,
            upAxis = M3AssetManifest.RequiredUpAxis,
            assets = M3AssetRequirements.CreateTemplateRecords(),
            stations = CloneStations(M3StationCatalog.All)
        };
    }

    static M3AssetRecord CloneRecord(M3AssetRecord source)
    {
        return new M3AssetRecord
        {
            assetId = source.assetId,
            roleOrState = source.roleOrState,
            sourcePath = source.sourcePath,
            guid = source.guid,
            prefabOrTexture = source.prefabOrTexture,
            pivot = source.pivot,
            colliderNotes = source.colliderNotes,
            handBonePath = source.handBonePath,
            localPosition = source.localPosition,
            localEulerAngles = source.localEulerAngles,
            localScale = source.localScale
        };
    }

    static M3StationBinding[] CloneStations(M3StationBinding[] source)
    {
        M3StationBinding[] result = new M3StationBinding[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            M3StationBinding item = source[i];
            result[i] = new M3StationBinding
            {
                spot = item.spot,
                assetId = item.assetId,
                localPosition = item.localPosition,
                localEulerAngles = item.localEulerAngles,
                stationForward = item.stationForward,
                approachPosition = item.approachPosition,
                counterHeight = item.counterHeight,
                counterDepth = item.counterDepth,
                approachDistance = item.approachDistance
            };
        }
        return result;
    }

    static CaseRow IssueCase(string id, string input, string expectedCode, M3AssetManifest manifest)
    {
        return IssueCase(id, input, expectedCode, manifest, null);
    }

    static CaseRow IssueCase(string id, string input, string expectedCode, M3AssetManifest manifest, Func<string, GameObject> loader)
    {
        M3AssetIssue[] issues = manifest.Validate(loader);
        bool found = false;
        if (issues != null)
            foreach (M3AssetIssue issue in issues)
                if (issue != null && issue.code == expectedCode) { found = true; break; }
        return Case(id, input, expectedCode, found ? "reject" : "accept", found ? "PASS" : "FAIL");
    }

    static void RunPrepareChecks(GateResult gate, string oldScenePath)
    {
        bool firstCreation = !File.Exists(ToAbsolute(M3MainScenePath));
        string ebsBefore = EditorBuildSettingsSignature();
        string firstOrderBefore = FileHash(FirstOrderScenePath);
        string m3GuidBefore = AssetDatabase.AssetPathToGUID(M3MainScenePath);
        try
        {
            M3D1Build.PrepareScene();
            bool exists = File.Exists(ToAbsolute(M3MainScenePath));
            gate.cases.Add(Case("PREPARE-FIRST", firstCreation ? "scene absent" : "scene existed",
                firstCreation ? "created" : "preserved", exists ? "exists" : "missing", exists ? "PASS" : "FAIL"));
            bool flags = SceneFlagsOk(M3MainScenePath);
            gate.cases.Add(Case("PREPARE-FLAGS", "formalWorld/economyMode", "true/true", flags ? "true/true" : "mismatch", flags ? "PASS" : "FAIL"));
            string ebsAfter = EditorBuildSettingsSignature();
            string firstOrderAfter = FileHash(FirstOrderScenePath);
            gate.cases.Add(Case("PREPARE-EBS-UNCHANGED", "EditorBuildSettings", "unchanged",
                ebsBefore == ebsAfter ? "unchanged" : "changed", ebsBefore == ebsAfter ? "PASS" : "FAIL"));
            gate.cases.Add(Case("PREPARE-FIRSTORDER-UNCHANGED", "FirstOrder SHA256", "unchanged",
                firstOrderBefore == firstOrderAfter ? "unchanged" : "changed", firstOrderBefore == firstOrderAfter ? "PASS" : "FAIL"));
            if (ebsBefore != ebsAfter)
            {
                AddIssue(gate, "PREPARE_CHANGED_EDITOR_BUILD_SETTINGS", "", "");
                gate.InternalFailure = true;
            }
            if (firstOrderBefore != firstOrderAfter)
            {
                AddIssue(gate, "PREPARE_CHANGED_FIRST_ORDER", "", "");
                gate.InternalFailure = true;
            }
            if (!flags)
            {
                AddIssue(gate, "PREPARE_FLAGS_NOT_SET", "", "");
                gate.InternalFailure = true;
            }

            Scene scene = EditorSceneManager.OpenScene(M3MainScenePath, OpenSceneMode.Single);
            KitchenGame[] games = FindGames(scene);
            if (games.Length != 1)
            {
                AddIssue(gate, "PREPARE_KITCHENGAME_COUNT", "", games.Length.ToString(CultureInfo.InvariantCulture));
                gate.InternalFailure = true;
            }
            else
            {
                string before = HierarchySignature(games[0].gameObject);
                games[0].formalWorld = false;
                games[0].economyMode = false;
                EditorUtility.SetDirty(games[0]);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);

                M3D1Build.PrepareScene();
                Scene again = EditorSceneManager.OpenScene(M3MainScenePath, OpenSceneMode.Single);
                KitchenGame[] gamesAgain = FindGames(again);
                // OpenScene can replace the previous object graph. Read every fact from the
                // new scene before any helper is allowed to open the scene again.
                bool oneGameAgain = gamesAgain.Length == 1;
                string after = oneGameAgain ? HierarchySignature(gamesAgain[0].gameObject) : "KitchenGame!=1";
                bool flagsAgain = oneGameAgain && gamesAgain[0].formalWorld && gamesAgain[0].economyMode;
                bool sameRoot = oneGameAgain && before == after;
                gate.cases.Add(Case("PREPARE-SECOND", "existing scene root", before + "|flags=true",
                    after + "|flags=" + flagsAgain, sameRoot && flagsAgain ? "PASS" : "FAIL"));
                if (!sameRoot)
                {
                    AddIssue(gate, "PREPARE_REBUILT_ROOT_OR_ART", "", "");
                    gate.InternalFailure = true;
                }
                if (!flagsAgain)
                {
                    AddIssue(gate, "PREPARE_SECOND_FLAGS_FAILED", "", "");
                    gate.InternalFailure = true;
                }
            }

            string m3GuidAfter = AssetDatabase.AssetPathToGUID(M3MainScenePath);
            bool guidOk = string.IsNullOrEmpty(m3GuidBefore) ? !string.IsNullOrEmpty(m3GuidAfter) : m3GuidBefore == m3GuidAfter;
            gate.cases.Add(Case("PREPARE-GUID", "M3Main GUID", string.IsNullOrEmpty(m3GuidBefore) ? "new" : m3GuidBefore,
                m3GuidAfter, guidOk ? "PASS" : "FAIL"));
            if (!guidOk)
            {
                AddIssue(gate, "PREPARE_GUID_CHANGED", "", "");
                gate.InternalFailure = true;
            }
        }
        catch (Exception error)
        {
            AddIssue(gate, "PREPARE_SELF_CHECK_EXCEPTION", "", error.GetType().Name + ": " + error.Message);
            gate.InternalFailure = true;
            gate.cases.Add(Case("PREPARE-EXCEPTION", "PrepareScene", "no exception", error.GetType().Name + ": " + error.Message, "FAIL"));
        }
        finally
        {
            RestoreScene(oldScenePath);
        }
    }

    static void InspectM3Main(GateResult gate)
    {
        if (!File.Exists(ToAbsolute(M3MainScenePath)))
        {
            gate.scene.Add(new SceneRow
            {
                kind = "scene",
                path = M3MainScenePath,
                detail = "SCENE_MISSING",
                value = "M3Main absent; FirstOrder is not a formal fallback.",
                verdict = "BLOCKED"
            });
            AddIssue(gate, "M3MAIN_MISSING", "", M3MainScenePath);
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(M3MainScenePath, OpenSceneMode.Single);
        KitchenGame[] games = FindGames(scene);
        int placeholderCount = 0;
        GameObject[] roots = scene.GetRootGameObjects();
        foreach (GameObject root in roots)
        {
            gate.scene.Add(new SceneRow
            {
                kind = "root",
                path = root.name,
                detail = "children=" + root.transform.childCount + "|components=" + ComponentSignature(root),
                value = root.activeInHierarchy ? "active" : "inactive",
                verdict = "INFO"
            });
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                string lower = item.name.ToLowerInvariant();
                if (lower.Contains("placeholder") || item.name.Contains("占位") || lower.Contains("temporary"))
                    placeholderCount++;
            }
        }

        if (games.Length != 1)
            AddIssue(gate, "M3MAIN_KITCHENGAME_COUNT", "", games.Length.ToString(CultureInfo.InvariantCulture));
        bool formalWorld = games.Length == 1 && games[0].formalWorld;
        bool economyMode = games.Length == 1 && games[0].economyMode;
        if (!formalWorld) AddIssue(gate, "M3MAIN_FORMAL_WORLD_FALSE", "", "");
        if (!economyMode) AddIssue(gate, "M3MAIN_ECONOMY_MODE_FALSE", "", "");
        if (placeholderCount > 0) AddIssue(gate, "M3MAIN_PLACEHOLDER_PRESENT", "", placeholderCount.ToString(CultureInfo.InvariantCulture));

        gate.scene.Add(new SceneRow
        {
            kind = "kitchen-game-flags",
            path = M3MainScenePath,
            detail = "formalWorld=" + formalWorld + "|economyMode=" + economyMode,
            value = "KitchenGame=" + games.Length,
            verdict = games.Length == 1 && formalWorld && economyMode ? "PASS" : "FAIL"
        });
        gate.scene.Add(new SceneRow
        {
            kind = "formal-placeholder-count",
            path = M3MainScenePath,
            detail = "placeholder-name-count",
            value = placeholderCount.ToString(CultureInfo.InvariantCulture),
            verdict = placeholderCount == 0 ? "PASS" : "FAIL"
        });
        if (games.Length == 1)
        {
            gate.scene.Add(new SceneRow
            {
                kind = "runtime-binding",
                path = M3MainScenePath,
                detail = "world=" + (games[0].world == null ? "runtime-created" : "serialized")
                    + "|model=" + (games[0].model == null ? "runtime-created" : "serialized"),
                value = "KitchenGame.Awake creates KitchenWorld/KitchenModel; scene inventory remains authoritative.",
                verdict = "INFO"
            });
        }
    }

    static void RunFormalStartCases(GateResult gate)
    {
        GameObject go = new GameObject("M3D1 inactive formal-start check");
        go.SetActive(false);
        try
        {
            KitchenGame game = go.AddComponent<KitchenGame>();
            game.started = false;
            game.menuOpen = false;
            game.automated = false;
            game.formalWorld = true;
            game.economyMode = true;
            bool derivedBlocked = game.FormalBlocked;
            int commandsBefore = game.UiCommandsAccepted;
            bool blockedAccepted = game.CanDispatch(M3UiCommand.StartShift);
            bool blockedDispatched = game.DispatchUiCommand(M3UiCommand.StartShift);
            gate.cases.Add(Case("START-FORMAL-BLOCKED",
                "formalWorld=true, world unbound / StartShift", "Blocked=true; CanDispatch=false; Dispatch=false; started=false; accepted=0",
                "Blocked=" + derivedBlocked + "; CanDispatch=" + blockedAccepted + "; Dispatch=" + blockedDispatched
                    + "; started=" + game.started + "; accepted=" + (game.UiCommandsAccepted - commandsBefore),
                derivedBlocked && !blockedAccepted && !blockedDispatched && !game.started && game.UiCommandsAccepted == commandsBefore
                    ? "PASS" : "FAIL"));
            if (!derivedBlocked || blockedAccepted || blockedDispatched || game.started || game.UiCommandsAccepted != commandsBefore)
            {
                AddIssue(gate, "FORMAL_START_NOT_REFUSED", "", "");
                gate.InternalFailure = true;
            }

            game.formalWorld = false;
            game.economyMode = false;
            bool normalAccepted = game.CanDispatch(M3UiCommand.StartShift);
            gate.cases.Add(Case("START-OLD-NORMAL", "formalWorld=false / StartShift", "true",
                normalAccepted ? "true" : "false", normalAccepted ? "PASS" : "FAIL"));
            if (!normalAccepted)
            {
                AddIssue(gate, "OLD_START_REJECTED", "", "");
                gate.InternalFailure = true;
            }
        }
        catch (Exception error)
        {
            AddIssue(gate, "FORMAL_START_PROBE_EXCEPTION", "", error.GetType().Name + ": " + error.Message);
            gate.InternalFailure = true;
            gate.cases.Add(Case("START-FORMAL-BLOCKED", "inactive KitchenGame", "no exception", error.GetType().Name + ": " + error.Message, "FAIL"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static KitchenGame[] FindGames(Scene scene)
    {
        KitchenGame[] all = UnityEngine.Object.FindObjectsOfType<KitchenGame>();
        List<KitchenGame> result = new List<KitchenGame>();
        foreach (KitchenGame game in all)
            if (game != null && game.gameObject.scene == scene) result.Add(game);
        return result.ToArray();
    }

    static bool SceneFlagsOk(string scenePath)
    {
        if (!File.Exists(ToAbsolute(scenePath))) return false;
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        KitchenGame[] games = FindGames(scene);
        return games.Length == 1 && games[0].formalWorld && games[0].economyMode;
    }

    static string HierarchySignature(GameObject root)
    {
        if (root == null) return "root=missing";
        StringBuilder sb = new StringBuilder();
        sb.Append(root.name).Append("|position=").Append(Vec(root.transform.localPosition));
        sb.Append("|children=");
        for (int i = 0; i < root.transform.childCount; i++)
            sb.Append(root.transform.GetChild(i).name).Append(',');
        sb.Append("|components=").Append(ComponentSignature(root));
        return sb.ToString();
    }

    static string ComponentSignature(GameObject root)
    {
        Component[] components = root.GetComponents<Component>();
        List<string> names = new List<string>();
        foreach (Component component in components)
            if (component != null) names.Add(component.GetType().Name);
        names.Sort(StringComparer.Ordinal);
        return string.Join("+", names.ToArray());
    }

    static void RestoreScene(string assetPath)
    {
        if (!string.IsNullOrEmpty(assetPath) && File.Exists(ToAbsolute(assetPath)))
            EditorSceneManager.OpenScene(assetPath, OpenSceneMode.Single);
        else
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    static string ToAbsolute(string assetPath)
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath.Replace('/', Path.DirectorySeparatorChar)));
    }

    static string EditorBuildSettingsSignature()
    {
        StringBuilder sb = new StringBuilder();
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            sb.Append(scene.path).Append('|').Append(scene.guid).Append('|').Append(scene.enabled ? '1' : '0').Append('\n');
        return sb.ToString();
    }

    static string FileHash(string assetPath)
    {
        string absolute = ToAbsolute(assetPath);
        if (!File.Exists(absolute)) return "MISSING";
        using (SHA256 sha = SHA256.Create())
        using (FileStream stream = File.OpenRead(absolute))
        {
            byte[] hash = sha.ComputeHash(stream);
            StringBuilder sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }

    static Spot ParseSpot(string spot)
    {
        Spot parsed;
        if (Enum.TryParse(spot, false, out parsed) && Enum.IsDefined(typeof(Spot), parsed)) return parsed;
        return Spot.Flour;
    }

    static bool VectorsClose(Vector3 a, Vector3 b)
    {
        return Mathf.Abs(a.x - b.x) <= VectorEpsilon
            && Mathf.Abs(a.y - b.y) <= VectorEpsilon
            && Mathf.Abs(a.z - b.z) <= VectorEpsilon;
    }

    static bool InRange(float value, float center, float tolerance)
    {
        return IsFinite(value) && value >= center - tolerance && value <= center + tolerance;
    }

    static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    static void AddCode(List<string> codes, string code)
    {
        if (!codes.Contains(code)) codes.Add(code);
    }

    static CaseRow Case(string id, string input, string expect, string actual, string verdict)
    {
        return new CaseRow { caseId = id, input = input, expect = expect, actual = actual, verdict = verdict };
    }

    static string Vec(Vector3 value)
    {
        return Float(value.x) + "," + Float(value.y) + "," + Float(value.z);
    }

    static string Float(float value)
    {
        if (float.IsNaN(value)) return "NaN";
        if (float.IsInfinity(value)) return value > 0f ? "+Inf" : "-Inf";
        return value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    static void WriteAll(GateResult gate)
    {
        Directory.CreateDirectory(gate.evidenceDirectory);
        gate.Blocked = gate.issues.Count > 0;
        gate.status = gate.Blocked ? "BLOCKED" : "READY";
        File.WriteAllText(Path.Combine(gate.evidenceDirectory, "asset-audit.csv"), AssetCsv(gate), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(gate.evidenceDirectory, "station-baseline.csv"), StationCsv(gate), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(gate.evidenceDirectory, "scene-inventory.csv"), SceneCsv(gate), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(gate.evidenceDirectory, "gate-cases.csv"), CaseCsv(gate), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(gate.evidenceDirectory, "m3-d1-checks.txt"), TextReport(gate), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(gate.evidenceDirectory, "m3-d1-checks.json"), JsonReport(gate), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(gate.evidenceDirectory, "formal-assets.json"), FormalAssetsJson(gate), new UTF8Encoding(false));
    }

    static void TryWriteAll(GateResult gate)
    {
        try { WriteAll(gate); }
        catch (Exception error) { Debug.LogError("M3_D1_WRITE_FAILED " + error); }
    }

    static string AssetCsv(GateResult gate)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("assetId,roleOrState,sourcePath,guid,prefabOrTexture,load,dependencies,geometry,code,verdict");
        foreach (AssetRow row in gate.assets)
            sb.AppendLine(Csv(row.assetId) + "," + Csv(row.roleOrState) + "," + Csv(row.sourcePath) + ","
                + Csv(row.guid) + "," + Csv(row.prefabOrTexture) + "," + Csv(row.load) + ","
                + Csv(row.dependencies) + "," + Csv(row.geometry) + "," + Csv(row.code) + "," + Csv(row.verdict));
        return sb.ToString();
    }

    static string StationCsv(GateResult gate)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("spot,baselineCenter_m,worldCenter_m,baselineForward,worldForward,baselineApproach_m,counterHeight_m,counterDepth_m,manifestAssetId,manifestCenter_m,manifestForward,manifestApproach_m,manifestHeight_m,manifestDepth_m,verdict,codes");
        foreach (StationRow row in gate.stations)
            sb.AppendLine(Csv(row.spot) + "," + Csv(row.baselineCenter) + "," + Csv(row.worldCenter) + ","
                + Csv(row.baselineForward) + "," + Csv(row.worldForward) + "," + Csv(row.baselineApproach) + ","
                + Csv(row.counterHeight) + "," + Csv(row.counterDepth) + "," + Csv(row.manifestAssetId) + ","
                + Csv(row.manifestCenter) + "," + Csv(row.manifestForward) + "," + Csv(row.manifestApproach) + ","
                + Csv(row.manifestHeight) + "," + Csv(row.manifestDepth) + "," + Csv(row.verdict) + "," + Csv(row.codes));
        return sb.ToString();
    }

    static string SceneCsv(GateResult gate)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("kind,path,detail,value,verdict");
        foreach (SceneRow row in gate.scene)
            sb.AppendLine(Csv(row.kind) + "," + Csv(row.path) + "," + Csv(row.detail) + "," + Csv(row.value) + "," + Csv(row.verdict));
        return sb.ToString();
    }

    static string CaseCsv(GateResult gate)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("caseId,input,expect,actual,verdict");
        foreach (CaseRow row in gate.cases)
            sb.AppendLine(Csv(row.caseId) + "," + Csv(row.input) + "," + Csv(row.expect) + "," + Csv(row.actual) + "," + Csv(row.verdict));
        return sb.ToString();
    }

    static string TextReport(GateResult gate)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("M3-D1 automatic gate checks");
        sb.AppendLine("scope: manifest / 23 stations / M3Main inventory / formal start refusal");
        sb.AppendLine("conclusion: " + gate.status);
        sb.AppendLine("formal_assets status=" + (gate.Blocked ? "BLOCKED" : "READY"));
        sb.AppendLine("V1=NOT_EXECUTED");
        sb.AppendLine("V2=NOT_EXECUTED");
        sb.AppendLine("V4=NOT_EXECUTED");
        sb.AppendLine("internal_check_failure=" + gate.InternalFailure);
        sb.AppendLine("manifest=" + gate.manifestStatus);
        sb.AppendLine("requirements_rows=" + M3AssetRequirements.All.Length);
        sb.AppendLine("only_formal_cat=Assets/Resources/Cat/BiscuitCat.prefab (non-skeletal; not V1/V2 evidence)");
        sb.AppendLine("started_at=" + gate.startedAt);
        sb.AppendLine("unity=" + Application.unityVersion);
        sb.AppendLine("issue_count=" + gate.issues.Count);
        sb.AppendLine();
        sb.AppendLine("issues:");
        foreach (CheckIssue issue in gate.issues)
            sb.AppendLine(issue.code + "\t" + issue.assetId + "\t" + issue.message);
        sb.AppendLine();
        sb.AppendLine("cases:");

        foreach (CaseRow row in gate.cases)
            sb.AppendLine(row.caseId + "\t" + row.verdict + "\t" + row.actual);
        sb.AppendLine();
        sb.AppendLine("exit 0 = gate/contract checks ran and missing formal assets were correctly blocked.");
        sb.AppendLine("exit 1 = own contract checks failed or formal start could be incorrectly accepted.");
        return sb.ToString();
    }

    static string JsonReport(GateResult gate)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"status\": " + Json(gate.status) + ",");
        sb.AppendLine("  \"formalAssets\": " + Json(gate.Blocked ? "BLOCKED" : "READY") + ",");
        sb.AppendLine("  \"manifest\": " + Json(gate.manifestStatus) + ",");
        sb.AppendLine("  \"internalFailure\": " + (gate.InternalFailure ? "true" : "false") + ",");
        sb.AppendLine("  \"requirementsRows\": " + M3AssetRequirements.All.Length + ",");
        sb.AppendLine("  \"v1\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v2\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v4\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"caseCount\": " + gate.cases.Count + ",");
        sb.AppendLine("  \"onlyFormalCat\": { \"path\": \"Assets/Resources/Cat/BiscuitCat.prefab\", \"skeletal\": false, \"formalEvidence\": false },");
        sb.AppendLine("  \"cases\": [");
        for (int i = 0; i < gate.cases.Count; i++)
        {
            CaseRow row = gate.cases[i];
            sb.Append("    { \"caseId\": " + Json(row.caseId) + ", \"input\": " + Json(row.input)
                + ", \"expect\": " + Json(row.expect) + ", \"actual\": " + Json(row.actual)
                + ", \"verdict\": " + Json(row.verdict) + " }");
            sb.AppendLine(i + 1 == gate.cases.Count ? "" : ",");
        }
        sb.AppendLine("  ],");
        sb.AppendLine("  \"issues\": [");
        for (int i = 0; i < gate.issues.Count; i++)
        {
            CheckIssue issue = gate.issues[i];
            sb.Append("    { \"code\": " + Json(issue.code) + ", \"assetId\": " + Json(issue.assetId) + ", \"message\": " + Json(issue.message) + " }");
            sb.AppendLine(i + 1 == gate.issues.Count ? "" : ",");
        }
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        return sb.ToString();
    }

    static string FormalAssetsJson(GateResult gate)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"status\": " + Json(gate.Blocked ? "BLOCKED" : "READY") + ",");
        sb.AppendLine("  \"manifestStatus\": " + Json(gate.manifestStatus) + ",");
        sb.AppendLine("  \"issueCount\": " + gate.issues.Count + ",");
        sb.AppendLine("  \"requirementsRows\": " + M3AssetRequirements.All.Length + ",");
        sb.AppendLine("  \"v1\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v2\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"v4\": \"NOT_EXECUTED\",");
        sb.AppendLine("  \"blocked\": " + (gate.Blocked ? "true" : "false") + ",");
        sb.AppendLine("  \"evidenceDirectory\": " + Json(gate.evidenceDirectory));
        sb.AppendLine("}");
        return sb.ToString();
    }

    static string Csv(string value)
    {
        return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    }

    static string Json(string value)
    {
        if (value == null) return "null";
        StringBuilder sb = new StringBuilder();
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
