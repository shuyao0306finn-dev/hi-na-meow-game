using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        bool countertopAimed;
        bool groundAimed;
        Vector3 placementPoint;
        readonly RaycastHit[] countertopHits = new RaycastHit[32];

        StationTarget StationInteraction
        {
            get
            {
                if (!focus || formalWorld || !world.usingKitchenArt) return focus;
                if (floorFocus || countertopAimed || groundAimed) return null;
                Spot spot = focus.spot;
                if (spot == Spot.PlateShelf && model.MustWashPlates && model.At(spot) == null) return focus;
                if (spot == Spot.Filling2) return !model.useChilledFoodLayout && model.held?.kind == Kind.WhippedCream ? focus : null;
                if (!IsGeneralSurfaceStation(spot)) return focus;
                if (model.At(spot) != null) return focus;
                return spot == Spot.ExtinguisherShelf && model.held?.kind == Kind.Extinguisher ? focus : null;
            }
        }

        static bool IsGeneralSurfaceStation(Spot spot) => spot == Spot.BatterShelf || spot == Spot.Mixing || spot == Spot.Filling ||
            spot == Spot.Spare || spot == Spot.ToolShelf || spot == Spot.BowlShelf || spot == Spot.PlateShelf || spot == Spot.ExtinguisherShelf;

        void LookPastSurfaceMarker(Ray ray)
        {
            if (formalWorld || floorFocus || !focus || !IsSurfaceMarker(focus.spot)) return;
            FloorTarget nearestItem = null;
            StationTarget nearestOccupiedStation = null;
            float nearest = 9f;
            int count = Physics.RaycastNonAlloc(ray, countertopHits, nearest, ~(1 << 2), QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = countertopHits[i];
                StationTarget station = hit.collider.GetComponentInParent<StationTarget>();
                if (hit.distance >= nearest || station && IsSurfaceMarker(station.spot) && model.At(station.spot)==null) continue;
                nearest = hit.distance;
                nearestItem = hit.collider.GetComponentInParent<FloorTarget>();
                nearestOccupiedStation = station;
            }
            if (nearestItem && FlatDistance(nearestItem.transform.position, world.cat.position) < 2.35f) floorFocus = nearestItem;
            else if (nearestOccupiedStation && FlatDistance(nearestOccupiedStation.position,world.cat.position)<2.6f && ClearInteractionLine(nearestOccupiedStation.AimPosition)) focus=nearestOccupiedStation;
        }

        bool IsSurfaceMarker(Spot spot) => IsGeneralSurfaceStation(spot) ||
            spot == Spot.Filling2 && (model.useChilledFoodLayout || model.held?.kind != Kind.WhippedCream);

        bool BlocksGenericStationDrop(Spot spot) => !formalWorld && model.held != null && model.At(spot) == null &&
            (spot == Spot.Board || KitchenModel.IsStove(spot)) && !Ingredients.StepAt(spot, model.held.kind, out _, out _);

        void DetectPlacementSurface(Ray ray)
        {
            if (formalWorld || floorFocus || sheetFocus || world.Countertops == null) return;
            StationTarget station = StationInteraction;
            // The chopping and frying interaction zones may extend past the actual mesh.
            if (station && station.spot != Spot.Board && !KitchenModel.IsStove(station.spot)) return;
            if (!world.Countertops.Trace(ray, out RaycastHit hit) || FlatDistance(world.cat.position, hit.point) >= 2.35f ||
                !ClearInteractionLine(hit.point + Vector3.up * .055f)) return;

            countertopAimed = KitchenCountertops.IsTable(hit) && (!station || model.At(station.spot) == null &&
                (BlocksGenericStationDrop(station.spot) || Vector3.Distance(station.AimPosition, hit.point) > .26f));
            groundAimed = !station && KitchenCountertops.IsGround(hit);
            if (countertopAimed || groundAimed) placementPoint = hit.point;
        }

        void PlaceAtAim()
        {
            Item item = model.held;
            if (item == null) return;
            var root = new GameObject(item.Name);
            root.transform.position = placementPoint + Vector3.up * .006f;
            world.ItemVisual(item, root.transform, Vector3.zero);
            bool roundBowl = PlacementVolumes(root.transform, item.kind, out Bounds contact, out Bounds body);
            if (!world.Countertops.Fits(placementPoint, countertopAimed, contact, body, roundBowl, out string reason) ||
                PlacementOccupied(contact, body))
            {
                root.SetActive(false);
                Destroy(root);
                model.message = reason ?? "这里已有物件。";
                return;
            }

            var target = root.AddComponent<FloorTarget>();
            target.item = item;
            target.onCountertop = countertopAimed;
            FitLooseItemCollider(target);
            floorItems.Add(target);
            model.onFloor.Add(item);
            model.held = null;
            model.message = countertopAimed ? "已放到台面。" : "已放到地面。";
            ObserveAudioNow();
        }

        bool PlacementOccupied(Bounds contact, Bounds body)
        {
            foreach (FloorTarget other in floorItems)
                if (other && IntersectsItem(other.transform, other.item.kind, contact, body)) return true;
            foreach (var stationary in world.placedVisuals)
                if (stationary.Value && model.At(stationary.Key) != null &&
                    IntersectsItem(stationary.Value.transform, model.At(stationary.Key).kind, contact, body)) return true;
            return false;
        }

        static bool IntersectsItem(Transform item, Kind kind, Bounds contact, Bounds body)
        {
            PlacementVolumes(item, kind, out Bounds otherContact, out Bounds otherBody);
            return otherContact.Intersects(contact) || otherBody.Intersects(body) ||
                otherContact.Intersects(body) || otherBody.Intersects(contact);
        }

        static bool PlacementVolumes(Transform item, Kind kind, out Bounds contact, out Bounds body)
        {
            Bounds visual = LooseItemBounds(item);
            bool bowl = item.GetComponentInChildren<MeshFilter>()?.name.StartsWith("bowl", System.StringComparison.OrdinalIgnoreCase) == true;
            float baseRatio = bowl ? .40f : kind == Kind.Mixer ? .72f : .60f;
            Vector3 baseSize = new Vector3(visual.size.x * baseRatio, .034f, visual.size.z * baseRatio);
            Vector3 center = new Vector3(item.position.x, item.position.y + baseSize.y * .5f, item.position.z);
            contact = new Bounds(center, baseSize);

            float bottom = bowl ? visual.min.y + visual.size.y * .31f : visual.min.y;
            float width = bowl ? .69f : .84f;
            body = new Bounds(new Vector3(visual.center.x, (bottom + visual.max.y) * .5f, visual.center.z),
                new Vector3(visual.size.x * width, visual.max.y - bottom, visual.size.z * width));
            return bowl;
        }

        static Bounds LooseItemBounds(Transform item)
        {
            var bounds = new Bounds(item.position + Vector3.up * .032f, new Vector3(.12f, .064f, .12f));
            foreach (MeshFilter mesh in item.GetComponentsInChildren<MeshFilter>())
                if (mesh.TryGetComponent(out MeshRenderer renderer)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static void FitLooseItemCollider(FloorTarget item)
        {
            Bounds bounds = LooseItemBounds(item.transform);
            if (!item.TryGetComponent(out BoxCollider box)) box = item.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = item.transform.InverseTransformPoint(bounds.center);
            box.size = bounds.size + new Vector3(.035f,.065f,.035f);
        }

        bool CanWorkLooseItem => floorFocus && (model.CanHoldFilling(floorFocus.item) ||
            floorFocus.onCountertop && model.CanMix(floorFocus.item));
    }
}
