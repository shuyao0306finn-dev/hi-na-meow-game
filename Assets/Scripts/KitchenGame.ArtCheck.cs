using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        IEnumerator RunArtInteractionCheck()
        {
            yield return null;
            var report = new List<string>();
            string failure = null;
            Directory.CreateDirectory(EvidenceDirectory);
            try
            {
                KitchenChecks.Require(world.usingKitchenArt, "art kitchen loaded");
                CheckFengzeAnimation();
                report.Add("PASS five delivered clips play through the movement and interaction handlers");
                GameObject room = GameObject.Find("Artist kitchen scene");
                foreach (string name in new[]{"wall (33)","wall", "wall (17)", "wall (20)", "wall (34)", "wall (35)"})
                {
                    Transform segment = room.transform.Find(name);
                    KitchenChecks.Require(segment && segment.GetComponentInChildren<Renderer>().enabled &&
                        segment.Find("Gameplay · Wall").GetComponent<BoxCollider>().enabled,
                        "authored wall/roof visible with collider: " + name);
                }
                report.Add("PASS original roof and front wall meshes remain active with wall colliders");
                bool allSelectable = true;
                foreach (Spot spot in Enum.GetValues(typeof(Spot)))
                {
                    var station = world.stations[spot];
                    try {
                        FocusArt(spot);
                        report.Add($"PASS {spot} on {station.transform.parent.name} at {station.Placement()}");
                    }
                    catch (Exception error) { allSelectable = false; report.Add("FAIL " + spot + ": " + error.Message); }
                }

                KitchenChecks.Require(allSelectable, "every imported station is selectable");
                CheckArtWalkability();
                report.Add($"PASS all {world.stations.Count} approaches connected to spawn by character-width walkable space");
                CheckFengzeBindings();
                report.Add("PASS ordering sheet opens Supply, and each baking pan highlights only its own models");
                CheckFourPans();
                report.Add("PASS two baking pans and two frying pans selected, processed and cleared independently");
                model.Reset();
                // The same action dispatcher used by F / E in Update receives the resolved focus.
                TapArt(Spot.PotatoShelf);
                TapArt(Spot.Board);
                WorkArt(Spot.Board);
                TapArt(Spot.Board);
                TapArt(Spot.Stove);
                WorkArt(Spot.Stove);
                TapArt(Spot.BowlShelf);
                WorkArt(Spot.Flour);
                WorkArt(Spot.Water);
                TapArt(Spot.Mixing);
                TapArt(Spot.ToolShelf);
                WorkArt(Spot.Mixing);
                TapArt(Spot.ToolShelf);
                TapArt(Spot.Mixing);
                TapArt(Spot.Pan);
                TapArt(Spot.BowlShelf);
                model.Tick(16.1f, false);
                RefreshVisuals(true);
                KitchenChecks.Require(CakeRendersAtPan(), "finished cake renders at art pan anchor");
                TapArt(Spot.Pan);
                Item cake = model.held;
                KitchenChecks.Require(cake != null && cake.kind == Kind.OpenCake, "F lifts the baked cake into the hand");
                TapArt(Spot.Filling);
                KitchenChecks.Require(model.At(Spot.Filling) == cake, "F places the cake on the visible counter");
                FoldArt(Spot.Filling);
                KitchenChecks.Require(cake.kind == Kind.OpenCake, "E does not fold a loose cake");
                TapArt(Spot.Filling);
                TapArt(Spot.PlateShelf);
                TapArt(Spot.Stove);
                WorkArt(Spot.PlateShelf);
                TapArt(Spot.Spare);
                FoldArt(Spot.PlateShelf);
                KitchenChecks.Require(cake.kind == Kind.FoldedCake, "E folds after filling inside the plate");
                TapArt(Spot.PlateShelf);
                KitchenChecks.Require(world.heldAnchor.GetComponentInChildren<MeshFilter>() != null &&
                    Array.Exists(world.heldAnchor.GetComponentsInChildren<Transform>(), t => t.name == "White round plate"),
                    "plate held for delivery uses the circular mesh");
                TapArt(Spot.Delivery);
                KitchenChecks.Require(model.moneyOnTable > 0 && model.balance == 200, "delivery places money at the visible hatch");
                TapArt(Spot.Delivery);
                KitchenChecks.Require(model.balance == 300 && model.stars == 5, "F collects payment for the first order");
                report.Add("PASS first order through the player F/E dispatcher on the imported objects");

                Restart();
                model.held = new Item(Kind.Mixer);
                DropToFloor();
                KitchenChecks.Require(floorItems.Count == 1 && model.held == null, "drop onto real floor");
                AimWithPlayerCamera(floorItems[0].transform.position + Vector3.up * .2f);
                Physics.SyncTransforms();
                FindFocus();
                KitchenChecks.Require(floorFocus != null, "dropped item can be aimed at");
                blockHeldKey = false;
                ApplyInteraction(true, true, false, 0f);
                KitchenChecks.Require(floorItems.Count == 0 && model.held != null, "F retrieves dropped item");
                report.Add("PASS floor drop and F pickup");
                Restart();
            }
            catch (Exception error) { failure = error.ToString(); }

            File.WriteAllLines(Path.Combine(EvidenceDirectory, "场景交互检查.txt"), report);
            if (failure == null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                FocusArt(Spot.Pan);
                yield return new WaitForSecondsRealtime(.5f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, "对准实际饼锅.png"));
                yield return new WaitForSecondsRealtime(.35f);
                FocusArt(Spot.PlateShelf);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, "白色圆盘.png"));
                yield return new WaitForSecondsRealtime(.35f);
            }
            FinishSmoke(failure == null, failure ?? "Art interaction check passed.");
        }

        bool CakeRendersAtPan() => world.foodRoot.childCount > 0 &&
            Vector3.Distance(world.foodRoot.GetChild(0).position, world.stations[Spot.Pan].Placement()) < .02f;

        void CheckFengzeAnimation()
        {
            KitchenChecks.Require(catMotion, "the playable biscuit cat uses the delivered Animation component");
            foreach (string state in new[]{"Idle","SlowWalk","Walk","Run","Use"})
                KitchenChecks.Require(catMotion.GetClip(state) && catMotion.GetClip(state).length > 0,
                    "the delivered clip is bound: " + state);
            catActionUntil = 0;
            DrivePlayer(Vector3.zero,false,false,0f);
            KitchenChecks.Require(catMotion.IsPlaying("Idle"), "idle motion plays");
            DrivePlayer(Vector3.forward,false,true,.02f);
            KitchenChecks.Require(catMotion.IsPlaying("SlowWalk"), "Ctrl movement plays SlowWalk");
            DrivePlayer(Vector3.forward,false,false,.02f);
            KitchenChecks.Require(catMotion.IsPlaying("Walk"), "normal movement plays Walk");
            DrivePlayer(Vector3.forward,true,false,.02f);
            KitchenChecks.Require(catMotion.IsPlaying("Run"), "Shift movement plays Run");
            TriggerCatAction();
            KitchenChecks.Require(catMotion.IsPlaying("Use") && world.heldAnchor.parent.name == "hand.R_end",
                "interacting plays the delivered Use clip and props follow the animated hand");
            catActionUntil = 0;
            SetCatMotion("Idle");
        }

        void CheckFengzeBindings()
        {
            var sheet = FindObjectOfType<SceneOrderSheetBinding>();
            KitchenChecks.Require(sheet, "Fengze's ordering sheet marker is present");
            Vector3 target = sheet.transform.TransformPoint(sheet.interactionCenter);
            foreach (Vector3 offset in new[]{new Vector3(-1.2f,0,-.4f),new Vector3(-1.3f,0,.2f),new Vector3(.9f,0,-.5f)})
            {
                Vector3 point = target + offset;
                point.y = .04f;
                if (!ArtCapsuleFits(point)) continue;
                Teleport(point);
                AimWithPlayerCamera(target);
                Physics.SyncTransforms();
                FindFocus();
                if (sheetFocus == sheet) break;
            }
            KitchenChecks.Require(sheetFocus == sheet, "the ordering sheet is reachable with the art walls enabled");
            blockHeldKey = false;
            ApplyInteraction(true,true,false,0f);
            KitchenChecks.Require(tablet.Current == TabletApp.Supply && tablet.IsOpen, "F on the sheet opens the supply page");
            tablet.Close();

            FocusArt(Spot.Pan);
            var first = new HashSet<Renderer>(selectedModelRenderers);
            KitchenChecks.Require(first.Count > 0 && !highlight.gameObject.activeSelf, "pan 1 uses model highlight");
            FocusArt(Spot.Pan2);
            KitchenChecks.Require(selectedModelRenderers.Count > 0 && !highlight.gameObject.activeSelf, "pan 2 uses model highlight");
            foreach (Renderer renderer in selectedModelRenderers)
                KitchenChecks.Require(!first.Contains(renderer), "switching pans highlights a different set of models");
        }

        void CheckFourPans()
        {
            model.held = new Item(Kind.CutPotato);
            TapArt(Spot.Stove);
            model.held = new Item(Kind.CutPotato);
            TapArt(Spot.Stove2);
            WorkArt(Spot.Stove2);
            KitchenChecks.Require(model.At(Spot.Stove2).kind == Kind.CookedPotato && model.At(Spot.Stove).kind == Kind.CutPotato,
                "cooking at frying pan 2 does not process frying pan 1");
            WorkArt(Spot.Stove);
            TapArt(Spot.Stove2);
            KitchenChecks.Require(model.held.kind == Kind.CookedPotato && model.At(Spot.Stove2) == null &&
                model.At(Spot.Stove).kind == Kind.CookedPotato, "take the finished side from the selected frying pan");

            model.Reset();
            model.held = new Item(Kind.Batter);
            TapArt(Spot.Pan);
            model.Tick(12f, false);
            model.held = new Item(Kind.Batter);
            TapArt(Spot.Pan2);
            model.held = null;
            model.Tick(8.1f, false);
            KitchenChecks.Require(model.PanPhase(Spot.Pan) == 2 && model.PanPhase(Spot.Pan2) == 1,
                "the two baking pans have independent timers");
            RefreshVisuals(true);
            foreach (Spot spot in KitchenModel.BakingSpots)
                KitchenChecks.Require(Array.Exists(world.foodRoot.GetComponentsInChildren<Transform>(),
                    t => t.parent == world.foodRoot && Vector3.Distance(t.position, world.stations[spot].Placement()) < .02f),
                    "cake renders at the selected pan: " + spot);
            Item first = model.CakeInPan(Spot.Pan);
            TapArt(Spot.Pan);
            KitchenChecks.Require(model.held == first && model.CakeInPan(Spot.Pan2) != null, "pan 1 lifts its own cake");
            model.held = null;
            model.Tick(8f, false);
            Item second = model.CakeInPan(Spot.Pan2);
            TapArt(Spot.Pan2);
            KitchenChecks.Require(second != null && model.held == second && model.CakeInPan(Spot.Pan2) == null, "pan 2 lifts its own cake");

            model.Reset();
            model.held = new Item(Kind.Batter);
            TapArt(Spot.Pan2);
            model.Tick(12f, false);
            model.held = new Item(Kind.Batter);
            TapArt(Spot.Pan);
            model.Tick(20.1f, false);
            model.held = new Item(Kind.Extinguisher);
            WorkArt(Spot.Pan2);
            KitchenChecks.Require(model.CakeInPan(Spot.Pan2) == null && model.PanPhase(Spot.Pan) == 2,
                "extinguishing baking pan 2 leaves the first cake and its timer alone");
        }

        void CheckArtWalkability()
        {
            const float step = .14f;
            const int maxCells = 24000;
            Vector3 start = world.SpawnPosition;
            var visited = new HashSet<Vector2Int> { Vector2Int.zero };
            var pending = new Queue<Vector2Int>();
            pending.Enqueue(Vector2Int.zero);
            Vector2Int[] neighbours = { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            while (pending.Count > 0)
            {
                Vector2Int cell = pending.Dequeue();
                foreach (Vector2Int direction in neighbours)
                {
                    Vector2Int next = cell + direction;
                    if (visited.Contains(next)) continue;
                    Vector3 point = start + step * new Vector3(next.x, 0, next.y);
                    Vector3 halfStep = .5f * step * new Vector3(direction.x, 0, direction.y);
                    if (!ArtCapsuleFits(point) || !ArtCapsuleFits(point - halfStep)) continue;
                    visited.Add(next);
                    pending.Enqueue(next);
                    KitchenChecks.Require(visited.Count < maxCells, "art walkable area is bounded");
                }
            }
            foreach (var station in world.stations.Values)
            {
                Vector3 local = (station.ApproachPosition - start) / step;
                var nearest = new Vector2Int(Mathf.RoundToInt(local.x), Mathf.RoundToInt(local.z));
                bool connected = visited.Contains(nearest);
                foreach (Vector2Int direction in neighbours) connected |= visited.Contains(nearest + direction);
                KitchenChecks.Require(connected && ArtCapsuleFits(station.ApproachPosition), "reachable art station " + station.spot);
            }
        }

        bool ArtCapsuleFits(Vector3 point)
        {
            const float bottomClearance = .045f;
            if (!world.TryArtFloor(point, out Vector3 ground)) return false;
            float radius = controller.radius;
            return !Physics.CheckCapsule(ground + Vector3.up * (radius + bottomClearance),
                ground + Vector3.up * (controller.height - radius + bottomClearance), radius,
                ~(1<<2), QueryTriggerInteraction.Ignore);
        }

        void FocusArt(Spot spot)
        {
            var station = world.stations[spot];
            KitchenChecks.Require(station.binding && station.binding.placement, "art binding is present for " + spot);
            Physics.SyncTransforms();
            KitchenChecks.Require(world.TryArtFloor(station.ApproachPosition, out _), "walkable approach for " + spot);
            Teleport(station.ApproachPosition);
            AimWithPlayerCamera(station.AimPosition);
            Physics.SyncTransforms();
            FindFocus();
            if (focus != station)
            {
                Ray ray = world.cameraView.ViewportPointToRay(new Vector3(.5f, .5f));
                Physics.Raycast(ray, out RaycastHit hit, 9f, ~(1<<2), QueryTriggerInteraction.Collide);
                throw new InvalidOperationException($"aiming at {spot} selected {(focus ? focus.spot.ToString() : "nothing")}; first hit {hit.collider?.name} {hit.point}; player {world.cat.position}; camera {ray.origin}; aim {station.AimPosition}; target bounds {station.GetComponent<BoxCollider>().bounds}; clear {ClearInteractionLine(station.AimPosition)}");
            }
        }

        void AimWithPlayerCamera(Vector3 target)
        {
            Vector3 flat = target - world.cat.position;
            yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            pitch = 32f;
            for (int i = 0; i < 16; i++)
            {
                MoveCamera(true);
                Vector3 direction = (target - world.cameraView.transform.position).normalized;
                yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                pitch = ClampCameraPitch(-Mathf.Asin(direction.y) * Mathf.Rad2Deg);
            }
            MoveCamera(true);
        }

        void TapArt(Spot spot)
        {
            FocusArt(spot);
            blockHeldKey = false;
            ApplyInteraction(true, true, false, 0f);
            RefreshVisuals(true);
        }

        void WorkArt(Spot spot)
        {
            FocusArt(spot);
            blockHeldKey = false;
            KitchenChecks.Require(ApplyInteraction(true, true, false, 1f), "F starts processing at " + spot);
            KitchenChecks.Require(ApplyInteraction(true, false, false, 1f), "F continues processing at " + spot);
            RefreshVisuals(true);
        }

        void FoldArt(Spot spot)
        {
            FocusArt(spot);
            ApplyInteraction(false, false, true, 0f);
            RefreshVisuals(true);
        }
    }
}




