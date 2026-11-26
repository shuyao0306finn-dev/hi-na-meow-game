
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        Spot? activeProcessingSpot;
        Vector3? processingEffectOrigin;
        bool processingLocked;

        void UpdateWaterBowlVisibility()
        {
            if(!world || !world.heldAnchor || model==null)return;
            bool receiving=activeProcessingSpot==Spot.Water && processingLocked && model.held?.kind==Kind.FlourBowl && !Paused;
            if(world.heldAnchor.gameObject.activeSelf==receiving)world.heldAnchor.gameObject.SetActive(!receiving);
        }

        void PresentWorkEffects()
        {
            UpdateWaterBowlVisibility();
            if (panWorkEffects) panWorkEffects.Present(world,activeProcessingSpot,model.wash.Running,false,processingEffectOrigin);
        }
        PanWorkEffects panWorkEffects;

        void FaceProcessingTarget(Vector3 target)
        {
            Vector3 direction=target-world.cat.position;
            direction.y=0f;
            if(direction.sqrMagnitude>.0001f) world.cat.rotation=Quaternion.LookRotation(direction);
        }
        bool panPreview;
        int panExample;
        Text panPreviewTitle;

        void InstallPanEffects()
        {
            var source = Resources.Load<GameObject>("Art/PanWorkEffects");
            if (source) panWorkEffects = Instantiate(source, world.transform).GetComponent<PanWorkEffects>();
            var chop = Resources.Load<AnimationClip>("Cat/Animations/PanChop");
            if (catMotion && chop) catMotion.AddClip(chop, "PanChop");
            panPreview = Array.IndexOf(Environment.GetCommandLineArgs(), "-pan-effects-preview") >= 0 ||
                         Array.IndexOf(Environment.GetCommandLineArgs(), "-pan-effects-check") >= 0;
            if (!panPreview) return;
            automated = started = true;
            tablet.Close();
            if (hudView) hudView.gameObject.SetActive(false);
            var canvas = new GameObject("Pan preview canvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var title = new GameObject("Pan effects comparison", typeof(RectTransform), typeof(Text));
            title.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)title.transform;
            rect.anchorMin = new Vector2(0,1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f,1);
            rect.offsetMin = new Vector2(20,-90); rect.offsetMax = new Vector2(-20,-12);
            panPreviewTitle = title.GetComponent<Text>();
            panPreviewTitle.font = world.chineseFont;
            panPreviewTitle.fontSize = 23;
            panPreviewTitle.alignment = TextAnchor.UpperCenter;
            panPreviewTitle.color = new Color(.12f,.16f,.13f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pan-effects-check") < 0)
                ShowPanExample(Array.IndexOf(Environment.GetCommandLineArgs(), "-pan-chop-first") >= 0 ? 0 : 3);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pan-effects-check") >= 0)
                StartCoroutine(CapturePanExamples());
        }

        void CheckPanWorkEffects()
        {
            KitchenChecks.Require(panWorkEffects && catMotion["PanChop"] != null, "Pan clip and compact particle asset loaded");
            CheckWashedPlateSupply();
            foreach (Spot spot in new[] { Spot.Board, Spot.Stove, Spot.Stove2 })
            {
                panWorkEffects.Present(world, spot, false, false);
                KitchenChecks.Require(panWorkEffects.FoodPlaying && panWorkEffects.FoodCovered,
                    "processing smoke covers the selected cutting or frying ingredient: "+spot);
                Bounds fixture=world.stations[spot].binding.transform.parent.GetComponent<MeshRenderer>().bounds;
                float required=spot==Spot.Board ? Mathf.Max(fixture.size.x,fixture.size.z)*1.55f : Mathf.Min(fixture.size.x,fixture.size.z)*1.50f;
                KitchenChecks.Require(Mathf.Abs(panWorkEffects.WorkCoverWidth-required)<.001f,
                    "smoke covers the cutting board or selected pot opening: "+spot);
            }
            panWorkEffects.Present(world, null, true, false);
            KitchenChecks.Require(!panWorkEffects.FoodPlaying && panWorkEffects.WashPlaying, "wash starts without food fragments");
            Transform sink=world.stations[Spot.DishSink].binding.transform.parent;
            Vector3 foam=panWorkEffects.WashImpactPosition;
            Vector3 bowl=sink.Find("Pan basin floor").position;
            KitchenChecks.Require(Mathf.Abs(foam.y-bowl.y-.055f)<.005f &&
                FlatDistance(foam,bowl)<.001f,
                "the wash effect is anchored over the recessed basin floor");
            KitchenChecks.Require(Mathf.Abs(foam.x-sink.GetComponent<Renderer>().bounds.center.x)>.15f,
                "wash is in the offset basin and clear of the central draining board");
            KitchenChecks.Require(panWorkEffects.WaterPosition.y>foam.y+.35f,
                "water starts at faucet height and falls into the basin");
            panWorkEffects.Present(world, null, true, true);
            KitchenChecks.Require(!panWorkEffects.WashPlaying, "paused washing freezes both water and foam");
            panWorkEffects.Present(world, null, true, false);
            KitchenChecks.Require(panWorkEffects.WashPlaying, "water and foam resume together");
            panWorkEffects.Present(world, null, false, false);
            CheckProcessingFacing();
            KitchenChecks.Require(!panWorkEffects.FoodPlaying && !panWorkEffects.WashPlaying, "effects clear after work and round reset");
        }

        void CheckWashedPlateSupply()
        {
            Restart();
            KitchenChecks.Require(model.At(Spot.PlateShelf)==null,"no clean plate exists at the start");
            TapArt(Spot.PlateShelf);
            KitchenChecks.Require(model.held==null,"dirty stack cannot provide a usable plate");
            TapArt(Spot.DishSink);
            KitchenChecks.Require(model.wash.Running && model.held==null,"wash begins without creating a plate early");
            model.Tick(1f,false);
            KitchenChecks.Require(model.held==null,"one second is too early to receive a clean plate");
            model.Tick(1f,false);
            KitchenChecks.Require(model.held?.kind==Kind.Plate && !model.wash.Running,"washing for two seconds provides the clean plate");
            Restart();
        }

        void CheckProcessingFacing()
        {
            foreach (Spot spot in new[] {Spot.Water, Spot.Board, Spot.Stove, Spot.Stove2})
            {
                Restart();
                if (spot==Spot.Water) {model.Press(Spot.BowlShelf);model.Press(Spot.Flour);}
                else model.slots[spot]=new Item(spot==Spot.Board ? Kind.Potato : Kind.CutPotato);
                FocusArt(spot);
                world.cat.rotation=Quaternion.Euler(0,world.cat.rotation.eulerAngles.y+110f,0);
                Vector3 position=world.cat.position;
                blockHeldKey=false;
                KitchenChecks.Require(ApplyInteraction(true,true,false,1f) && processingLocked,"hold begins movement lock: "+spot);
                Vector3 towards=world.stations[spot].Placement()-position;towards.y=0;
                KitchenChecks.Require(Vector3.Angle(world.cat.forward,towards)<.1f,"character faces the active work surface: "+spot);
                DrivePlayer(Vector3.forward,true,false,.1f);
                KitchenChecks.Require(Vector3.Distance(position,world.cat.position)<.001f,"WASD cannot move during processing: "+spot);
                PresentWorkEffects();
                if(spot==Spot.Board)
                    KitchenChecks.Require(panWorkEffects.FoodPlaying && panWorkEffects.LiveFoodCount>=8 && panWorkEffects.FoodCovered,"actual F processing covers the ingredient with dense particles immediately");
                ApplyInteraction(true,false,false,1f);
                KitchenChecks.Require(!processingLocked,"two seconds completion releases movement: "+spot);
                Teleport(world.SpawnPosition);
                position=world.cat.position;
                DrivePlayer(Vector3.forward,false,false,.06f);
                KitchenChecks.Require(FlatDistance(position,world.cat.position)>.03f,"movement resumes immediately after processing: "+spot);
            }
            Restart();
        }

        void ShowPanExample(int example)
        {
            panExample = example;
            Spot spot = example == 0 ? Spot.Board : example == 3 ? Spot.DishSink : Spot.Stove;
            FocusArt(spot);
            world.cat.rotation = Quaternion.LookRotation(new Vector3(
                world.stations[spot].position.x - world.cat.position.x, 0,
                world.stations[spot].position.z - world.cat.position.z));
            Vector3 forward=world.cat.forward;
            Vector3 side=Vector3.Cross(Vector3.up,forward);
            Vector3 target=Vector3.Lerp(world.cat.position+Vector3.up*.78f,world.stations[spot].AimPosition,.45f);
            world.cameraView.transform.position=target+side*1.65f+Vector3.up*.85f-forward*.65f;
            world.cameraView.transform.LookAt(target);
            model.slots[Spot.Board] = example == 0 ? new Item(Kind.Potato) : null;
            model.slots[Spot.Stove] = example == 1 || example == 2 ? new Item(Kind.CutPotato) : null;
            RefreshVisuals(true);
            catActionUntil = 0;
            SetCatMotion(example == 0 || example == 1 ? "PanChop" : "CookingLook");
            panWorkEffects.Present(world, example < 3 ? spot : (Spot?)null, example == 3, false);
            string[] labels = { "菜板 · Pan 切菜动作", "炒锅 · 试用 Pan 切菜动作", "炒锅 · 原来的烹饪动作", "水槽 · 水柱与泡沫接入预览" };
            panPreviewTitle.text = labels[example] + "\n按 1 看切菜　2 看切菜动作炒菜　3 对比原动作　4 看洗碗";
        }

        void UpdatePanPreview()
        {
            if (!panPreview) return;
            for (int i=0; i<4; i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) ShowPanExample(i);
        }

        IEnumerator CapturePanExamples()
        {
            Directory.CreateDirectory(EvidenceDirectory);
            for (int example=0; example<4; example++)
            {
                ShowPanExample(example);
                yield return new WaitForSecondsRealtime(.45f);
                KitchenChecks.Require(catMotion["PanChop"].length > 1f, "chop motion has a complete animated cycle");
                if (example == 3) KitchenChecks.Require(panWorkEffects.LiveFoamCount>0,"foam is visible inside the bowl");
                for (int frame=0; frame<45; frame++)
                {
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(EvidenceDirectory, $"sample{example}_{frame:000}.png"));
                    yield return new WaitForSecondsRealtime(1f/30f);
                }
            }
            FinishSmoke(true, "Four animation and particle examples captured in the real kitchen.");
        }
    }
}
