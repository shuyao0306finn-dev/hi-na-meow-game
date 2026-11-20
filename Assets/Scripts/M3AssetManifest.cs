using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    public enum PlayerId { Cow, Siamese, Tabby, OrangeWhite }

    [Serializable]
    public class M3AssetRecord
    {
        public string assetId;
        public string roleOrState;
        public string sourcePath;
        public string guid;
        public string prefabOrTexture;
        public string pivot;
        public string colliderNotes;
        public string handBonePath;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Vector3 localScale = Vector3.one;
    }

    [Serializable]
    public class M3StationBinding
    {
        public string spot;
        public string assetId;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Vector3 stationForward;
        public Vector3 approachPosition;
        public float counterHeight;
        public float counterDepth;
        public float approachDistance;
    }

    [Serializable]
    public class M3AssetIssue
    {
        public string assetId;
        public string code;
        public string message;

        public M3AssetIssue() { }

        public M3AssetIssue(string assetId, string code, string message)
        {
            this.assetId = assetId;
            this.code = code;
            this.message = message;
        }

        public override string ToString()
        {
            string id = string.IsNullOrWhiteSpace(assetId) ? "<manifest>" : assetId;
            string issueCode = string.IsNullOrWhiteSpace(code) ? "UNKNOWN" : code;
            string detail = string.IsNullOrWhiteSpace(message) ? "(no message)" : message;
            return issueCode + " [" + id + "] " + detail;
        }
    }

    [Serializable]
    public class M3AssetManifest
    {
        public const string ResourcePath = "M3/asset-manifest";
        public const string RequiredVersion = "1";
        public const string RequiredUnits = "m";
        public const string RequiredUpAxis = "Y";
        public const string NotDeliveredCode = "NOT_DELIVERED";
        public const float VectorEpsilon = 0.0001f;

        public string version;
        public string units;
        public string upAxis;
        public M3AssetRecord[] assets;
        public M3StationBinding[] stations;

        public M3AssetRecord Find(string assetId)
        {
            if (assets == null || string.IsNullOrEmpty(assetId)) return null;
            for (int i = 0; i < assets.Length; i++)
            {
                M3AssetRecord record = assets[i];
                if (record != null && string.Equals(record.assetId, assetId, StringComparison.Ordinal)) return record;
            }
            return null;
        }

        public M3AssetRecord FindByRole(string roleOrState)
        {
            if (assets == null || string.IsNullOrEmpty(roleOrState)) return null;
            for (int i = 0; i < assets.Length; i++)
            {
                M3AssetRecord record = assets[i];
                if (record != null && string.Equals(record.roleOrState, roleOrState, StringComparison.Ordinal)) return record;
            }
            return null;
        }

        public GameObject LoadPrefab(string assetId)
        {
            M3AssetRecord record = Find(assetId);
            if (record == null || string.IsNullOrWhiteSpace(record.prefabOrTexture)) return null;
            if (!IsValidResourceKey(record.prefabOrTexture)) return null;
            try { return Resources.Load<GameObject>(record.prefabOrTexture); }
            catch { return null; }
        }

        public static bool TryLoad(out M3AssetManifest manifest, out string[] errors)
        {
            manifest = null;
            var failures = new List<string>();
            TextAsset source = null;
            try { source = Resources.Load<TextAsset>(ResourcePath); }
            catch (Exception ex) { failures.Add("MANIFEST_LOAD_FAILED " + ex.GetType().Name + ": " + ex.Message); }

            if (source == null || string.IsNullOrWhiteSpace(source.text))
            {
                if (failures.Count == 0) failures.Add("MANIFEST_NOT_FOUND Resources/" + ResourcePath + ".json");
                errors = failures.ToArray();
                return false;
            }

            try { manifest = JsonUtility.FromJson<M3AssetManifest>(source.text); }
            catch (Exception ex)
            {
                failures.Add("MANIFEST_JSON_INVALID " + ex.GetType().Name + ": " + ex.Message);
                errors = failures.ToArray();
                return false;
            }

            if (manifest == null)
            {
                failures.Add("MANIFEST_JSON_NULL");
                errors = failures.ToArray();
                return false;
            }

            M3AssetIssue[] issues = manifest.Validate(null);
            if (issues != null)
            {
                for (int i = 0; i < issues.Length; i++) failures.Add(issues[i] == null ? "MANIFEST_ISSUE_NULL" : issues[i].ToString());
            }
            errors = failures.ToArray();
            return errors.Length == 0;
        }

        public M3AssetIssue[] Validate(Func<string, GameObject> loadPrefab)
        {
            var issues = new List<M3AssetIssue>();
            Func<string, GameObject> loader = loadPrefab ?? DefaultLoadPrefab;

            if (!string.Equals(version, RequiredVersion, StringComparison.Ordinal))
                AddIssue(issues, null, "VERSION_INVALID", "version must be \"" + RequiredVersion + "\".");
            if (!string.Equals(units, RequiredUnits, StringComparison.Ordinal))
                AddIssue(issues, null, "UNITS_INVALID", "units must be \"" + RequiredUnits + "\".");
            if (!string.Equals(upAxis, RequiredUpAxis, StringComparison.Ordinal))
                AddIssue(issues, null, "UP_AXIS_INVALID", "upAxis must be \"" + RequiredUpAxis + "\".");

            Dictionary<string, M3Requirement> requirementsById = BuildRequirementIndexById();
            Dictionary<string, M3Requirement> requirementsByRole = BuildRequirementIndexByRole();
            Dictionary<string, M3AssetRecord> firstById = new Dictionary<string, M3AssetRecord>(StringComparer.Ordinal);
            Dictionary<string, M3AssetRecord> firstByRole = new Dictionary<string, M3AssetRecord>(StringComparer.Ordinal);
            HashSet<string> seenIds = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> seenRoles = new HashSet<string>(StringComparer.Ordinal);

            if (assets == null)
            {
                AddIssue(issues, null, "ASSETS_ARRAY_MISSING", "assets must be an array; an empty array means every required row is missing.");
            }
            else
            {
                for (int i = 0; i < assets.Length; i++)
                {
                    M3AssetRecord record = assets[i];
                    if (record == null)
                    {
                        AddIssue(issues, null, "ASSET_RECORD_NULL", "assets[" + i + "] is null.");
                        continue;
                    }

                    string id = record.assetId;
                    string role = record.roleOrState;
                    if (string.IsNullOrWhiteSpace(id))
                        AddIssue(issues, role, "ASSET_ID_EMPTY", "Every asset record needs a non-empty assetId.");
                    else
                    {
                        if (!seenIds.Add(id))
                            AddIssue(issues, id, "ASSET_ID_DUPLICATE", "assetId \"" + id + "\" appears more than once.");
                        if (!firstById.ContainsKey(id)) firstById.Add(id, record);
                    }

                    if (string.IsNullOrWhiteSpace(role))
                        AddIssue(issues, id, "ROLE_STATE_EMPTY", "Every asset record needs a non-empty roleOrState.");
                    else
                    {
                        if (!seenRoles.Add(role))
                            AddIssue(issues, role, "ROLE_STATE_DUPLICATE", "roleOrState \"" + role + "\" appears more than once.");
                        if (!firstByRole.ContainsKey(role)) firstByRole.Add(role, record);
                        if (!requirementsByRole.ContainsKey(role))
                            AddIssue(issues, id, "UNKNOWN_ROLE_STATE", "roleOrState \"" + role + "\" is not in the Requirements table.");
                    }
                }
            }

            foreach (M3Requirement requirement in M3AssetRequirements.All)
            {
                M3AssetRecord byId;
                if (!firstById.TryGetValue(requirement.assetId, out byId))
                    AddIssue(issues, requirement.assetId, "REQUIRED_ASSET_MISSING", "Required assetId is absent; status is " + NotDeliveredCode + ".");
                else if (!string.Equals(byId.roleOrState, requirement.roleOrState, StringComparison.Ordinal))
                    AddIssue(issues, requirement.assetId, "ROLE_BINDING_MISMATCH", "Expected roleOrState \"" + requirement.roleOrState + "\".");

                M3AssetRecord byRole;
                if (!firstByRole.TryGetValue(requirement.roleOrState, out byRole))
                    AddIssue(issues, requirement.assetId, "REQUIRED_ROLE_STATE_MISSING", "Required roleOrState \"" + requirement.roleOrState + "\" is absent; status is " + NotDeliveredCode + ".");
                else if (!string.Equals(byRole.assetId, requirement.assetId, StringComparison.Ordinal))
                    AddIssue(issues, requirement.roleOrState, "ASSET_BINDING_MISMATCH", "Expected assetId \"" + requirement.assetId + "\".");
            }

            if (assets != null)
            {
                for (int i = 0; i < assets.Length; i++)
                {
                    M3AssetRecord record = assets[i];
                    if (record == null || string.IsNullOrWhiteSpace(record.roleOrState)) continue;
                    M3Requirement requirement;
                    if (requirementsByRole.TryGetValue(record.roleOrState, out requirement))
                        ValidateRecord(record, requirement, loader, issues);
                    else
                        ValidateTransform(record, issues);
                }
            }

            ValidateStations(stations, issues);
            return issues.ToArray();
        }

        static GameObject DefaultLoadPrefab(string resourceKey)
        {
            return Resources.Load<GameObject>(resourceKey);
        }

        static Dictionary<string, M3Requirement> BuildRequirementIndexById()
        {
            var result = new Dictionary<string, M3Requirement>(StringComparer.Ordinal);
            foreach (M3Requirement requirement in M3AssetRequirements.All)
                if (!result.ContainsKey(requirement.assetId)) result.Add(requirement.assetId, requirement);
            return result;
        }

        static Dictionary<string, M3Requirement> BuildRequirementIndexByRole()
        {
            var result = new Dictionary<string, M3Requirement>(StringComparer.Ordinal);
            foreach (M3Requirement requirement in M3AssetRequirements.All)
                if (!result.ContainsKey(requirement.roleOrState)) result.Add(requirement.roleOrState, requirement);
            return result;
        }

        static void ValidateRecord(M3AssetRecord record, M3Requirement requirement, Func<string, GameObject> loader, List<M3AssetIssue> issues)
        {
            if (AllResourceLocatorsEmpty(record))
            {
                AddIssue(issues, record.assetId, NotDeliveredCode, "Resource locators are empty; this is a requirement row, not a delivered asset.");
                ValidateTransform(record, issues);
                return;
            }

            string sourcePath = record.sourcePath == null ? string.Empty : record.sourcePath;
            string guid = record.guid == null ? string.Empty : record.guid;
            string resourceKey = record.prefabOrTexture == null ? string.Empty : record.prefabOrTexture;

            if (string.IsNullOrWhiteSpace(sourcePath))
                AddIssue(issues, record.assetId, "SOURCE_PATH_MISSING", "sourcePath is required after a resource starts being filled.");
            else if (!IsValidSourcePath(sourcePath))
                AddIssue(issues, record.assetId, "SOURCE_PATH_INVALID", "sourcePath must be an unprefixed Assets/... path using forward slashes and no surrounding whitespace.");

            if (string.IsNullOrWhiteSpace(guid))
                AddIssue(issues, record.assetId, "GUID_MISSING", "guid is required after a resource starts being filled.");
            else if (!IsLowerHexGuid(guid))
                AddIssue(issues, record.assetId, "GUID_INVALID", "guid must be 32 lowercase hexadecimal characters.");

            if (string.IsNullOrWhiteSpace(resourceKey))
                AddIssue(issues, record.assetId, "PREFAB_OR_TEXTURE_PATH_MISSING", "prefabOrTexture is required after a resource starts being filled.");
            else if (!IsValidResourceKey(resourceKey))
                AddIssue(issues, record.assetId, "PREFAB_OR_TEXTURE_PATH_INVALID", "prefabOrTexture must be a Resources-relative path without extension, Resources/ prefix, backslashes, or surrounding whitespace.");
            else if (loader == null)
                AddIssue(issues, record.assetId, "PREFAB_LOADER_MISSING", "No Resources loader was supplied.");
            else
            {
                try
                {
                    if (loader(resourceKey) == null)
                        AddIssue(issues, record.assetId, "PREFAB_LOAD_FAILED", "Resources.Load<GameObject>(\"" + resourceKey + "\") returned null.");
                }
                catch (Exception ex)
                {
                    AddIssue(issues, record.assetId, "PREFAB_LOAD_THREW", "Resource load threw " + ex.GetType().Name + ": " + ex.Message);
                }
            }

            if (requirement.requiresPivot && string.IsNullOrWhiteSpace(record.pivot))
                AddIssue(issues, record.assetId, "PIVOT_REQUIRED", "Describe the authored pivot/origin convention for this category.");
            if (requirement.requiresColliderNotes && string.IsNullOrWhiteSpace(record.colliderNotes))
                AddIssue(issues, record.assetId, "COLLIDER_NOTES_REQUIRED", "Describe the collider/selection separation or why no collider is required.");
            if (requirement.requiresHandBone && string.IsNullOrWhiteSpace(record.handBonePath))
                AddIssue(issues, record.assetId, "HAND_BONE_PATH_REQUIRED", "Formal players must name the hand bone path under the preserved motion root.");

            ValidateTransform(record, issues);
        }

        static void ValidateTransform(M3AssetRecord record, List<M3AssetIssue> issues)
        {
            CheckFiniteVector(record.assetId, "localPosition", record.localPosition, issues);
            CheckFiniteVector(record.assetId, "localEulerAngles", record.localEulerAngles, issues);
            CheckFiniteVector(record.assetId, "localScale", record.localScale, issues);
            if (IsFinite(record.localScale.x) && IsFinite(record.localScale.y) && IsFinite(record.localScale.z) &&
                (record.localScale.x <= 0f || record.localScale.y <= 0f || record.localScale.z <= 0f))
                AddIssue(issues, record.assetId, "LOCAL_SCALE_NOT_POSITIVE", "localScale requires three strictly positive components.");
        }

        static void ValidateStations(M3StationBinding[] actualStations, List<M3AssetIssue> issues)
        {
            M3StationBinding[] expectedStations = M3StationCatalog.All;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var expectedBySpot = new Dictionary<string, M3StationBinding>(StringComparer.Ordinal);
            foreach (M3StationBinding expected in expectedStations) expectedBySpot.Add(expected.spot, expected);

            if (actualStations == null)
            {
                AddIssue(issues, null, "STATIONS_ARRAY_MISSING", "stations must contain all 23 frozen station bindings.");
                foreach (M3StationBinding expected in expectedStations)
                    AddIssue(issues, StationAssetId(expected.spot), "STATION_MISSING", "Frozen station binding is absent.");
                return;
            }

            if (actualStations.Length != expectedStations.Length)
                AddIssue(issues, null, "STATION_COUNT_MISMATCH", "Expected " + expectedStations.Length + " station rows, found " + actualStations.Length + ".");

            for (int i = 0; i < actualStations.Length; i++)
            {
                M3StationBinding actual = actualStations[i];
                if (actual == null)
                {
                    AddIssue(issues, null, "STATION_RECORD_NULL", "stations[" + i + "] is null.");
                    continue;
                }

                string spot = actual.spot;
                if (string.IsNullOrWhiteSpace(spot))
                {
                    AddIssue(issues, actual.assetId, "STATION_SPOT_EMPTY", "Every station binding needs a spot name.");
                    continue;
                }

                M3StationBinding expected;
                if (!expectedBySpot.TryGetValue(spot, out expected))
                {
                    AddIssue(issues, actual.assetId, "UNKNOWN_STATION", "Station spot \"" + spot + "\" is not one of the 23 frozen spots.");
                    continue;
                }

                if (!seen.Add(spot))
                    AddIssue(issues, StationAssetId(spot), "STATION_DUPLICATE", "Station spot \"" + spot + "\" appears more than once.");

                if (!string.Equals(actual.assetId, expected.assetId, StringComparison.Ordinal))
                    AddIssue(issues, StationAssetId(spot), "STATION_ASSET_BINDING_MISMATCH", "Expected station assetId \"" + expected.assetId + "\".");

                CheckFiniteVector(StationAssetId(spot), "station.localPosition", actual.localPosition, issues);
                CheckFiniteVector(StationAssetId(spot), "station.localEulerAngles", actual.localEulerAngles, issues);
                CheckFiniteVector(StationAssetId(spot), "station.stationForward", actual.stationForward, issues);
                CheckFiniteVector(StationAssetId(spot), "station.approachPosition", actual.approachPosition, issues);
                CheckFiniteFloat(StationAssetId(spot), "counterHeight", actual.counterHeight, issues);
                CheckFiniteFloat(StationAssetId(spot), "counterDepth", actual.counterDepth, issues);
                CheckFiniteFloat(StationAssetId(spot), "approachDistance", actual.approachDistance, issues);

                if (!VectorsClose(actual.localPosition, expected.localPosition))
                    AddIssue(issues, StationAssetId(spot), "STATION_CENTER_MISMATCH", "localPosition must exactly match the frozen Counter root center.");
                if (!VectorsClose(actual.localEulerAngles, expected.localEulerAngles))
                    AddIssue(issues, StationAssetId(spot), "STATION_ROTATION_MISMATCH", "localEulerAngles must match the frozen Counter yaw.");
                if (!VectorsClose(actual.stationForward, expected.stationForward))
                    AddIssue(issues, StationAssetId(spot), "STATION_FORWARD_MISMATCH", "stationForward must equal Quaternion.Euler(0,yaw,0) * Vector3.forward.");
                if (!InContractRange(actual.counterHeight, expected.counterHeight, M3StationCatalog.CounterHeightTolerance))
                    AddIssue(issues, StationAssetId(spot), "STATION_COUNTER_HEIGHT_OUT_OF_RANGE", "counterHeight must stay within 1.04 +/- 0.08 m.");
                if (!InContractRange(actual.counterDepth, expected.counterDepth, M3StationCatalog.CounterDepthTolerance))
                    AddIssue(issues, StationAssetId(spot), "STATION_COUNTER_DEPTH_OUT_OF_RANGE", "counterDepth must stay within 1.05 +/- 0.15 m.");
                if (!InContractRange(actual.approachDistance, expected.approachDistance, M3StationCatalog.ApproachDistanceTolerance))
                    AddIssue(issues, StationAssetId(spot), "STATION_APPROACH_DISTANCE_OUT_OF_RANGE", "approachDistance must stay within 1.8 +/- 0.2 m.");

                if (IsFinite(actual.approachDistance))
                {
                    Vector3 requiredApproach = expected.localPosition - expected.stationForward * actual.approachDistance;
                    if (!VectorsClose(actual.approachPosition, requiredApproach))
                        AddIssue(issues, StationAssetId(spot), "STATION_APPROACH_POSITION_MISMATCH", "approachPosition must be localPosition - stationForward * approachDistance.");
                }
            }

            foreach (M3StationBinding expected in expectedStations)
                if (!seen.Contains(expected.spot))
                    AddIssue(issues, expected.assetId, "STATION_MISSING", "Frozen station binding is absent.");
        }

        static string StationAssetId(string spot)
        {
            return string.IsNullOrWhiteSpace(spot) ? "station" : "station." + spot;
        }

        static bool AllResourceLocatorsEmpty(M3AssetRecord record)
        {
            return string.IsNullOrWhiteSpace(record.sourcePath) &&
                   string.IsNullOrWhiteSpace(record.guid) &&
                   string.IsNullOrWhiteSpace(record.prefabOrTexture);
        }

        static bool IsValidSourcePath(string value)
        {
            if (value == null || value != value.Trim()) return false;
            if (!value.StartsWith("Assets/", StringComparison.Ordinal)) return false;
            if (!HasOnlyValidPathSegments(value)) return false;
            return value.Length > "Assets/".Length;
        }

        static bool IsValidResourceKey(string value)
        {
            if (value == null || value != value.Trim()) return false;
            if (value.Length == 0 || value[0] == '/') return false;
            if (value.StartsWith("Assets/", StringComparison.Ordinal) || value.StartsWith("Resources/", StringComparison.Ordinal)) return false;
            if (!HasOnlyValidPathSegments(value)) return false;
            int lastSlash = value.LastIndexOf('/');
            int lastDot = value.LastIndexOf('.');
            return lastDot <= lastSlash;
        }

        static bool HasOnlyValidPathSegments(string value)
        {
            if (value == null || value.Length == 0) return false;
            if (value.IndexOf('\\') >= 0 || value.IndexOf("//", StringComparison.Ordinal) >= 0) return false;
            string[] segments = value.Split('/');
            foreach (string segment in segments)
            {
                if (segment.Length == 0 || segment == "." || segment == "..") return false;
                if (segment != segment.Trim()) return false;
                for (int i = 0; i < segment.Length; i++)
                {
                    char c = segment[i];
                    if (char.IsControl(c)) return false;
                    if (c == '<' || c == '>' || c == ':' || c == '"' || c == '|' || c == '?' || c == '*') return false;
                }
            }
            return true;
        }

        static bool IsLowerHexGuid(string value)
        {
            if (value == null || value.Length != 32) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool digit = c >= '0' && c <= '9';
                bool lower = c >= 'a' && c <= 'f';
                if (!digit && !lower) return false;
            }
            return true;
        }

        static void CheckFiniteVector(string assetId, string field, Vector3 value, List<M3AssetIssue> issues)
        {
            if (!IsFinite(value.x) || !IsFinite(value.y) || !IsFinite(value.z))
                AddIssue(issues, assetId, "TRANSFORM_NON_FINITE", field + " contains NaN or Infinity.");
        }

        static void CheckFiniteFloat(string assetId, string field, float value, List<M3AssetIssue> issues)
        {
            if (!IsFinite(value)) AddIssue(issues, assetId, "TRANSFORM_NON_FINITE", field + " contains NaN or Infinity.");
        }

        static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        static bool VectorsClose(Vector3 a, Vector3 b)
        {
            return NearlyEqual(a.x, b.x) && NearlyEqual(a.y, b.y) && NearlyEqual(a.z, b.z);
        }

        static bool NearlyEqual(float a, float b)
        {
            if (!IsFinite(a) || !IsFinite(b)) return false;
            return Math.Abs(a - b) <= VectorEpsilon;
        }

        static bool InContractRange(float value, float center, float tolerance)
        {
            if (!IsFinite(value)) return false;
            return value >= center - tolerance && value <= center + tolerance;
        }

        static void AddIssue(List<M3AssetIssue> issues, string assetId, string code, string message)
        {
            issues.Add(new M3AssetIssue(assetId, code, message));
        }
    }

    public enum M3RequirementCategory
    {
        World,
        Player,
        Customer,
        Npc,
        Station,
        Item,
        Cake,
        Filling,
        Ingredient,
        Effect,
        DirtyPlate
    }

    [Serializable]
    public struct M3Requirement
    {
        public string assetId;
        public string roleOrState;
        public M3RequirementCategory category;
        public bool requiresPivot;
        public bool requiresColliderNotes;
        public bool requiresHandBone;

        public M3Requirement(string assetId, string roleOrState, M3RequirementCategory category, bool requiresPivot, bool requiresColliderNotes, bool requiresHandBone)
        {
            this.assetId = assetId;
            this.roleOrState = roleOrState;
            this.category = category;
            this.requiresPivot = requiresPivot;
            this.requiresColliderNotes = requiresColliderNotes;
            this.requiresHandBone = requiresHandBone;
        }
    }

    public static class M3AssetRequirements
    {
        public const int ExpectedKitchenKindCount = 22;
        public const int ExpectedStationCount = 23;
        public static readonly string[] ItemKinds =
        {
            "Bowl", "FlourBowl", "WetBowl", "Batter", "Mixer", "Potato", "CutPotato", "CookedPotato",
            "SmallBowl", "OpenCake", "FoldedCake", "Plate", "Extinguisher", "Ham", "ChoppedHam", "FlossJar",
            "StrawberryJar", "Chocolate", "ChoppedChocolate", "CreamBottle", "WhippedCream", "CreamJar"
        };
        public static readonly string[] CakeStates = { "wet", "spread", "bubble", "cooked", "burnt", "folded" };
        public static readonly string[] FillingIds = { "Potato", "Ham", "Floss", "Strawberry", "Chocolate", "Cream" };
        public static readonly string[] IngredientIds = { "Flour", "Potato", "Ham", "Floss", "Strawberry", "Chocolate", "Cream" };
        public static readonly string[] EffectIds = { "smoke", "burntSmoke", "fire", "spray" };
        public static readonly M3RequirementCategory[] Categories =
        {
            M3RequirementCategory.World,
            M3RequirementCategory.Player,
            M3RequirementCategory.Customer,
            M3RequirementCategory.Npc,
            M3RequirementCategory.Station,
            M3RequirementCategory.Item,
            M3RequirementCategory.Cake,
            M3RequirementCategory.Filling,
            M3RequirementCategory.Ingredient,
            M3RequirementCategory.Effect,
            M3RequirementCategory.DirtyPlate
        };

        public static readonly M3Requirement[] All = BuildAll();

        static M3Requirement[] BuildAll()
        {
            var rows = new List<M3Requirement>(83);
            Add(rows, "world.room", M3RequirementCategory.World, true, true, false);
            Add(rows, "world.payment", M3RequirementCategory.World, true, true, false);
            Add(rows, "world.supplyBox", M3RequirementCategory.World, true, true, false);

            AddPair(rows, "CAT-P01", "player.Cow", M3RequirementCategory.Player, true, true, true);
            AddPair(rows, "CAT-P02", "player.Siamese", M3RequirementCategory.Player, true, true, true);
            AddPair(rows, "CAT-P03", "player.Tabby", M3RequirementCategory.Player, true, true, true);
            AddPair(rows, "CAT-P04", "player.OrangeWhite", M3RequirementCategory.Player, true, true, true);
            AddPair(rows, "CAT-C01", "customer.Customer01", M3RequirementCategory.Customer, true, true, false);
            AddPair(rows, "CAT-C02", "customer.Customer02", M3RequirementCategory.Customer, true, true, false);
            AddPair(rows, "CAT-C03", "customer.Customer03", M3RequirementCategory.Customer, true, true, false);
            AddPair(rows, "CAT-N01", "npc.NpcHammer", M3RequirementCategory.Npc, true, true, false);

            foreach (M3StationBinding station in M3StationCatalog.All)
                Add(rows, station.assetId, M3RequirementCategory.Station, true, true, false);

            foreach (string kind in ItemKinds) Add(rows, "item." + kind, M3RequirementCategory.Item, true, true, false);
            foreach (string cake in CakeStates) Add(rows, "cake." + cake, M3RequirementCategory.Cake, true, true, false);
            foreach (string filling in FillingIds) Add(rows, "filling." + filling, M3RequirementCategory.Filling, true, true, false);
            foreach (string ingredient in IngredientIds) Add(rows, "ingredient." + ingredient, M3RequirementCategory.Ingredient, true, true, false);
            foreach (string effect in EffectIds) Add(rows, "effect." + effect, M3RequirementCategory.Effect, true, false, false);
            for (int i = 1; i <= 4; i++) Add(rows, "world.dirtyPlate." + i.ToString("00"), M3RequirementCategory.DirtyPlate, true, true, false);
            return rows.ToArray();
        }

        static void Add(List<M3Requirement> rows, string role, M3RequirementCategory category, bool requiresPivot, bool requiresColliderNotes, bool requiresHandBone)
        {
            rows.Add(new M3Requirement(role, role, category, requiresPivot, requiresColliderNotes, requiresHandBone));
        }

        static void AddPair(List<M3Requirement> rows, string assetId, string roleOrState, M3RequirementCategory category, bool requiresPivot, bool requiresColliderNotes, bool requiresHandBone)
        {
            rows.Add(new M3Requirement(assetId, roleOrState, category, requiresPivot, requiresColliderNotes, requiresHandBone));
        }

        public static int CountOf(M3RequirementCategory category)
        {
            int count = 0;
            foreach (M3Requirement row in All) if (row.category == category) count++;
            return count;
        }

        public static M3AssetRecord[] CreateTemplateRecords()
        {
            var records = new M3AssetRecord[All.Length];
            for (int i = 0; i < All.Length; i++)
            {
                records[i] = new M3AssetRecord
                {
                    assetId = All[i].assetId,
                    roleOrState = All[i].roleOrState,
                    sourcePath = string.Empty,
                    guid = string.Empty,
                    prefabOrTexture = string.Empty,
                    pivot = string.Empty,
                    colliderNotes = string.Empty,
                    handBonePath = string.Empty,
                    localPosition = Vector3.zero,
                    localEulerAngles = Vector3.zero,
                    localScale = Vector3.one
                };
            }
            return records;
        }
    }

    public static class M3StationCatalog
    {
        public const float CounterHeight = 1.04f;
        public const float CounterDepth = 1.05f;
        public const float ApproachDistance = 1.8f;
        public const float CounterHeightTolerance = 0.08f;
        public const float CounterDepthTolerance = 0.15f;
        public const float ApproachDistanceTolerance = 0.2f;
        public static readonly M3StationBinding[] All = Build();

        static M3StationBinding[] Build()
        {
            return new[]
            {
                Make(Spot.Flour, -6.4f, 2.7f, -90f),
                Make(Spot.PotatoShelf, -6.4f, 0.9f, -90f),
                Make(Spot.HamShelf, -4.55f, 4.3f, 0f),
                Make(Spot.ChocolateShelf, -5.35f, 4.3f, 0f),
                Make(Spot.ToolShelf, -6.4f, -1f, -90f),
                Make(Spot.Mixing, -6.4f, -3f, -90f),
                Make(Spot.BowlShelf, -4.6f, -3.9f, 180f),
                Make(Spot.PlateShelf, -2.9f, -3.9f, 180f),
                Make(Spot.Board, -1.2f, -3.9f, 180f),
                Make(Spot.Stove, 0.5f, -3.9f, 180f),
                Make(Spot.Spare, 2.2f, -3.9f, 180f),
                Make(Spot.Filling, 2.2f, -2.2f, 90f),
                Make(Spot.Pan, 2.2f, -0.4f, 90f),
                Make(Spot.Delivery, 2.2f, 1.4f, 90f),
                Make(Spot.Trash, -3.6f, 4.3f, 0f),
                Make(Spot.ExtinguisherShelf, -2.2f, 4.3f, 0f),
                Make(Spot.Water, -0.2f, 4.3f, 0f),
                Make(Spot.Filling2, 1.5f, 4.3f, 0f),
                Make(Spot.FlossShelf, -6.85f, 4.3f, 0f),
                Make(Spot.StrawberryShelf, -6.15f, 4.3f, 0f),
                Make(Spot.CreamShelf, 2.76f, 4.3f, 0f),
                Make(Spot.SupplyWindow, 3.6f, 4.3f, 0f),
                Make(Spot.DishSink, -1.41f, 4.3f, 0f)
            };
        }

        static M3StationBinding Make(Spot spot, float x, float z, float yaw)
        {
            Vector3 position = new Vector3(x, 0f, z);
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return new M3StationBinding
            {
                spot = spot.ToString(),
                assetId = "station." + spot,
                localPosition = position,
                localEulerAngles = new Vector3(0f, yaw, 0f),
                stationForward = forward,
                approachPosition = position - forward * ApproachDistance,
                counterHeight = CounterHeight,
                counterDepth = CounterDepth,
                approachDistance = ApproachDistance
            };
        }

        public static M3StationBinding Find(string spot)
        {
            if (string.IsNullOrEmpty(spot)) return null;
            foreach (M3StationBinding binding in All)
                if (string.Equals(binding.spot, spot, StringComparison.Ordinal)) return binding;
            return null;
        }
    }
}
