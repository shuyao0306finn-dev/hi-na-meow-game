using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenWorld
    {
        public GameObject RoundPlateArt { get; private set; }
        internal KitchenCountertops Countertops { get; private set; }
        OutdoorWalkArea outdoorWalkArea;
        GameObject doughArt;
        GameObject supplyCartonArt;
        GameObject goldenFishArt;

        internal GameObject PaymentVisual { get; private set; }

        static readonly (Vector2 offset, float yaw)[] PaymentFishPoses = {
            (new Vector2(-.075f, -.033f), 28f), (new Vector2(.065f, .028f), 108f),
            (new Vector2(-.127f, .085f), -26f), (new Vector2(.124f, -.080f), 203f),
            (new Vector2(-.008f, .138f), 154f), (new Vector2(.130f, .133f), 47f),
            (new Vector2(-.164f, -.115f), 68f), (new Vector2(0f, -.147f), -16f)
        };

        internal static int PaymentFishCount(int amount) =>
            amount <= 0 ? 0 : amount <= 100 ? 2 : 4 + 2 * ((amount - 101) / 50);

        internal void DrawPayment(int amount)
        {
            PaymentVisual = null;
            int count = PaymentFishCount(amount);
            if (count == 0) return;

            if (!goldenFishArt) goldenFishArt = Resources.Load<GameObject>("Art/GoldenFishPayment");
            if (!goldenFishArt) throw new InvalidOperationException("Missing the gold fish payment model.");

            StationTarget counter = stations[Spot.Delivery];
            PaymentVisual = new GameObject("Golden fish payment");
            Transform pile = PaymentVisual.transform;
            pile.SetParent(viewRoot, false);
            pile.SetPositionAndRotation(PaymentCenter(counter), counter.transform.rotation);

            int posesPerLayer = PaymentFishPoses.Length;
            int baseCount = Mathf.Min(count, posesPerLayer);
            Vector2 middle = Vector2.zero;
            for (int i = 0; i < baseCount; i++)
                middle += PaymentFishPoses[i].offset;
            middle /= baseCount;
            for (int i = 0; i < count; i++)
            {
                Transform fish = Instantiate(goldenFishArt, pile, false).transform;
                var pose = PaymentFishPoses[i % posesPerLayer];
                Vector2 offset = pose.offset - middle;
                int layer = i / posesPerLayer;
                fish.localPosition = new Vector3(offset.x, layer * .018f, offset.y);
                fish.localRotation = Quaternion.Euler(0f, pose.yaw + layer * 9f, 0f);
            }
        }
        public readonly Dictionary<Spot, GameObject> placedVisuals = new Dictionary<Spot, GameObject>();

        internal static Vector3 PaymentCenter(StationTarget counter)
        {
            Bounds mat = counter.binding.transform.parent.GetComponent<MeshRenderer>().bounds;
            return new Vector3(mat.center.x, mat.max.y + .005f, mat.center.z);
        }

        void BindIntegratedKitchen()
        {
            var authored = new Dictionary<Spot, SceneStationBinding>();
            foreach (SceneStationBinding marker in FindObjectsOfType<SceneStationBinding>())
                if (marker.identified && (!authored.ContainsKey(marker.spot) || marker.name == "dough rolling"))
                    authored[marker.spot] = marker;

            kitchenArt = GameObject.Find("Artist kitchen scene");
            outdoorWalkArea=FindObjectOfType<OutdoorWalkArea>();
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
                if (marker.spot==Spot.DishSink) ExpandDishSinkInteraction(marker);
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
                    selection.highlightModels = marker.spot == Spot.Pan ? new[]{"stove_single", "pan_A (4)"}
                        : marker.spot == Spot.Pan2 ? new[]{"stove_single (1)", "pan_A (2)"}
                        : Array.Empty<string>();
                    target.sceneBinding = selection;
                }
                stations.Add(marker.spot, target);
            }
            // The flour sack is a solid container too: resolve its visible body to
            // the station instead of treating its own collider as an obstruction.
            foreach(var spot in new[]{Spot.StrawberryShelf,Spot.HamShelf,Spot.Flour}){
                var station=stations[spot];var appliance=station.binding.transform.parent;
                var hit=appliance.GetComponent<KitchenApplianceTarget>();if(!hit)hit=appliance.gameObject.AddComponent<KitchenApplianceTarget>();hit.station=station;
                station.sceneBinding=null;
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

        static void ExpandDishSinkInteraction(KitchenStationBinding marker)
        {
            var fixture=marker.transform.parent.GetComponent<MeshRenderer>();
            if(!fixture)return;
            Bounds footprint=fixture.bounds;
            Vector3 center=new Vector3(footprint.center.x,marker.transform.position.y,footprint.center.z);
            Vector3 size=new Vector3(footprint.size.x+.025f,.32f,footprint.size.z+.025f);
            var inverse=marker.transform.worldToLocalMatrix;
            Bounds local=new Bounds(inverse.MultiplyPoint3x4(center),Vector3.zero);
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                local.Encapsulate(inverse.MultiplyPoint3x4(center+Vector3.Scale(size*.5f,new Vector3(x,y,z))));
            var hit=marker.GetComponent<BoxCollider>();hit.center=local.center;hit.size=local.size;
        }

        public bool TryArtFloor(Vector3 point, out Vector3 surface)
        {
            surface = point;
            if (!Physics.Raycast(point + Vector3.up * .55f, Vector3.down, out RaycastHit hit, 1.5f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                return false;
            bool indoor=hit.collider.name=="Gameplay · Floor"&&hit.collider.transform.IsChildOf(kitchenArt.transform);
            if(!indoor&&!(outdoorWalkArea&&outdoorWalkArea.Supports(hit.collider,point)&&hit.normal.y>.65f))return false;
            surface = hit.point;
            return true;
        }
        public bool IsOutdoorPosition(Vector3 point)=>outdoorWalkArea&&outdoorWalkArea.Contains(point);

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
