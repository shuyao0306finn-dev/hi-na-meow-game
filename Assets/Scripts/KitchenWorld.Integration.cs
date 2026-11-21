using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenWorld
    {
        public GameObject RoundPlateArt { get; private set; }
        internal KitchenCountertops Countertops { get; private set; }
        GameObject doughArt;
        GameObject supplyCartonArt;
        public readonly Dictionary<Spot, GameObject> placedVisuals = new Dictionary<Spot, GameObject>();

        void BindIntegratedKitchen()
        {
            var authored = new Dictionary<Spot, SceneStationBinding>();
            foreach (SceneStationBinding marker in FindObjectsOfType<SceneStationBinding>())
                if (marker.identified && (!authored.ContainsKey(marker.spot) || marker.name == "dough rolling"))
                    authored[marker.spot] = marker;

            kitchenArt = GameObject.Find("Artist kitchen scene");
            if (!kitchenArt)
            {
                var prefab = Resources.Load<GameObject>("Art/KitchenScene");
                if (!prefab) throw new InvalidOperationException("Missing authored kitchen prefab.");
                kitchenArt = Instantiate(prefab);
                kitchenArt.name = "Artist kitchen scene";
            }
            RoundPlateArt = Resources.Load<GameObject>("Art/RoundPlate");
            if (!RoundPlateArt) throw new InvalidOperationException("Missing the authored round plate.");
            doughArt = Resources.Load<GameObject>("Art/DoughVisual");
            if (!doughArt) throw new InvalidOperationException("Missing the dough used for cooking visuals.");
            supplyCartonArt = Resources.Load<GameObject>("Art/SupplyCarton");
            if (!supplyCartonArt) throw new InvalidOperationException("Missing the supply carton artwork.");
            Transform spawn = kitchenArt.transform.Find("Gameplay · Player spawn");
            if (!spawn) throw new InvalidOperationException("The kitchen has no player spawn marker.");
            SpawnPosition = spawn.position;
            SpawnRotation = spawn.rotation;

            foreach (KitchenStationBinding marker in kitchenArt.GetComponentsInChildren<KitchenStationBinding>())
            {
                if (!marker.placement || !marker.approach || !marker.GetComponent<BoxCollider>().isTrigger || stations.ContainsKey(marker.spot))
                    throw new InvalidOperationException("Invalid kitchen station: " + marker.spot);
                var target = marker.gameObject.AddComponent<StationTarget>();
                target.spot = marker.spot;
                target.title = marker.title;
                target.binding = marker;
                authored.TryGetValue(target.spot, out target.sceneBinding);
                if (KitchenModel.IsBakingSpot(target.spot) || target.spot == Spot.BowlShelf || target.spot == Spot.PlateShelf)
                {
                    Color color = target.sceneBinding ? target.sceneBinding.highlightColor : new Color(.1f,.9f,.9f);
                    var selection = marker.gameObject.AddComponent<SceneStationBinding>();
                    selection.spot = marker.spot;
                    selection.highlightColor = color;
                    selection.highlightModels = marker.spot == Spot.Pan ? new[]{"stove_single", "pan_A (4)", "pan_A (5)"}
                        : marker.spot == Spot.Pan2 ? new[]{"stove_single (1)", "pan_A (2)", "pan_A (3)"}
                        : Array.Empty<string>();
                    target.sceneBinding = selection;
                }
                stations.Add(marker.spot, target);
            }
            foreach (Spot spot in Enum.GetValues(typeof(Spot)))
                if (!stations.ContainsKey(spot)) throw new InvalidOperationException("Missing kitchen station: " + spot);

            foreach (SceneOrderSheetBinding sheet in FindObjectsOfType<SceneOrderSheetBinding>())
            {
                BoxCollider hit = sheet.GetComponent<BoxCollider>();
                if (!hit) hit = sheet.gameObject.AddComponent<BoxCollider>();
                hit.isTrigger = true;
                hit.center = sheet.interactionCenter;
                hit.size = sheet.interactionSize;
            }
        }

        public bool TryArtFloor(Vector3 point, out Vector3 surface)
        {
            surface = point;
            if (!Physics.Raycast(point + Vector3.up * .55f, Vector3.down, out RaycastHit hit, 1.5f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                return false;
            if (hit.collider.name != "Gameplay · Floor" || !hit.collider.transform.IsChildOf(kitchenArt.transform)) return false;
            surface = hit.point;
            return true;
        }

        void OnDestroy() => Countertops?.Dispose();

        public void StatusMarker(string text, Transform parent, Vector3 offset)
        {
            var marker = new GameObject(text);
            marker.transform.SetParent(parent,false);
            marker.transform.localPosition = offset;
            var label = marker.AddComponent<TextMesh>();
            label.font = chineseFont;
            label.text = text;
            label.fontSize = 48;
            label.characterSize = .028f;
            label.anchor = TextAnchor.MiddleCenter;
            label.color = new Color(.95f,.88f,.65f);
            marker.GetComponent<MeshRenderer>().sharedMaterial = chineseFont.material;
            marker.AddComponent<FaceCamera>();
        }

        // Reuse the delivered meshes without copying their colliders or station components.
        internal void DrawSupplyCarton() =>
            DrawArtProp(supplyCartonArt.transform, viewRoot, .46f, stations[Spot.SupplyWindow].Placement(), Vector3.one);

        bool DrawArtProp(Transform original, Transform parent, float diameter, Vector3 offset, Vector3 proportions)
        {
            MeshFilter mesh = original ? original.GetComponentInChildren<MeshFilter>(true) : null;
            MeshRenderer renderer = mesh ? mesh.GetComponent<MeshRenderer>() : null;
            if (!renderer || !mesh.sharedMesh) return false;
            var prop = new GameObject(original.name);
            prop.transform.SetParent(parent,false);
            var bounds = mesh.sharedMesh.bounds;
            float width = Mathf.Max(bounds.size.x, bounds.size.z);
            if (width < .001f) { Destroy(prop); return false; }
            var scale = proportions * (diameter / width);
            prop.transform.localScale = scale;
            prop.transform.localPosition = offset - Vector3.Scale(scale,new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
            prop.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            prop.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            return true;
        }
    }
}
