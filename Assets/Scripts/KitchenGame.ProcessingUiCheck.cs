using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace MeowKitchen
{
    public partial class KitchenGame
    {
        int processingChecks;
        void ProcessRequire(bool value,string detail){KitchenChecks.Require(value,detail);processingChecks++;Debug.Log("PROCESS_UI_CHECK "+detail);}
        void ProcessFocus(Spot spot){focus=world.stations[spot];floorFocus=null;sheetFocus=null;doorFocus=null;countertopAimed=groundAimed=false;blockHeldKey=false;processingLocked=false;}
        void ProcessFrame(float seconds){ApplyInteraction(true,false,false,seconds);processingUi.Refresh();}
        void CheckProcessCase(Spot spot,string name,Func<bool> completed)
        {
            ProcessFocus(spot);ProcessFrame(0);
            ProcessRequire(processingUi.IsVisible&&processingUi.Page.Progress==0,name+": real F starts empty new progress");
            ProcessFrame(1);
            ProcessRequire(processingUi.IsVisible&&Mathf.Abs(processingUi.Page.Progress-.5f)<.001f&&!completed(),name+": real one-second work is halfway and has no early product");
            ProcessFrame(1);
            ProcessRequire(completed()&&!processingUi.IsVisible,name+": actual two-second completion hides entire card and creates only gameplay result");
        }
        IEnumerator CheckProcessingUi()
        {
            yield return StartFeedbackFixture("加工核对");
            ProcessRequire(processingUi&&!processingUi.IsVisible,"new processing page is installed and initially hidden");
            var page=processingUi.Page;
            ProcessRequire(!page.GetComponentsInChildren<Text>(true).Any()&&!page.GetComponentsInChildren<Graphic>(true).Any(g=>g.raycastTarget)&&!page.content.blocksRaycasts,"delivered text-free artwork cannot intercept F or pointer input");
            ProcessRequire(page.track.underHead==68&&Mathf.Abs(page.track.rectTransform.rect.width-362)<.01f&&Mathf.Abs(page.track.rectTransform.anchoredPosition.x-50)<.01f,"final overlap under fixed cat head uses supplied seam correction");
            ProcessRequire(!page.GetComponentInParent<Canvas>().GetComponentsInChildren<Transform>(true).Any(t=>t.name==HudLayout.WorkTrack||t.name==HudLayout.WorkFill),"old generated processing tracks are absent");
            var head=page.catHead.rectTransform;var position=head.anchoredPosition;var size=head.sizeDelta;var scale=head.localScale;
            model.held=new Item(Kind.FlourBowl,true);CheckProcessCase(Spot.Water,"接水",()=>model.held.kind==Kind.WetBowl);
            var wet=model.held;model.held=new Item(Kind.Mixer);model.slots[Spot.Mixing]=wet;CheckProcessCase(Spot.Mixing,"固定台搅面糊",()=>wet.kind==Kind.Batter);model.slots[Spot.Mixing]=null;
            var cream=new Item(Kind.CreamBottle,true);model.slots[Spot.Mixing]=cream;CheckProcessCase(Spot.Mixing,"固定台打发稀奶油",()=>cream.kind==Kind.WhippedCream);model.slots[Spot.Mixing]=null;
            foreach(var pair in new[]{(Kind.Potato,Kind.CutPotato),(Kind.Ham,Kind.ChoppedHam),(Kind.Chocolate,Kind.ChoppedChocolate)}){
                var raw=new Item(pair.Item1);model.held=null;model.slots[Spot.Board]=raw;CheckProcessCase(Spot.Board,"切"+pair.Item1,()=>raw.kind==pair.Item2);model.slots[Spot.Board]=null;
            }
            foreach(var spot in new[]{Spot.Stove,Spot.Stove2}){
                var cut=new Item(Kind.CutPotato,true);model.held=null;model.slots[spot]=cut;CheckProcessCase(spot,"炒土豆丝 "+spot,()=>cut.kind==Kind.CookedPotato);model.slots[spot]=null;
            }
            foreach(var spot in KitchenModel.BakingSpots){
                model.held=new Item(Kind.Batter,true);model.Press(spot);model.held=null;model.Tick(20,false);model.held=new Item(Kind.Extinguisher);
                CheckProcessCase(spot,"灭火 "+spot,()=>model.CakeInPan(spot)==null);
            }
            model.held=new Item(Kind.Strawberry);model.Press(Spot.StrawberryShelf);model.held=null;
            CheckProcessCase(Spot.StrawberryShelf,"神奇冰箱草莓加工",()=>model.magicFridge.phase==MagicFridgePhase.Done);
            model.held=new Item(Kind.SmallBowl,true);model.Press(Spot.StrawberryShelf);model.held=null;
            // Repeatable half-progress exercises release/pause and all modal cover sources once.
            var potato=new Item(Kind.Potato);model.slots[Spot.Board]=potato;ProcessFocus(Spot.Board);ProcessFrame(1);string operation=page.Current.operationId;
            ApplyInteraction(false,false,false,.3f);processingUi.Refresh();
            ProcessRequire(!processingUi.IsVisible&&potato.progress==1,"release hides bar and preserves actual unfinished work");
            blockHeldKey=false;ProcessFrame(0);ProcessRequire(processingUi.IsVisible&&page.Progress==.5f&&page.Current.operationId==operation,"same work resumes same operation and retained half-progress");
            menuOpen=true;processingUi.Refresh();model.Tick(PauseGate.BusinessDelta(4,Paused),false);
            ProcessRequire(!processingUi.IsVisible&&potato.progress==1,"pause hides card and cannot accumulate processing seconds");menuOpen=false;processingUi.Refresh();
            tablet.Open();processingUi.Refresh();ProcessRequire(!processingUi.IsVisible,"tablet and photo modal own input above processing card");tablet.Close();
            OpenColdStorage();processingUi.Refresh();ProcessRequire(!processingUi.IsVisible,"freezer modal hides processing card");CloseColdStorage();
            ProcessFocus(Spot.Board);ProcessFrame(0);ProcessRequire(page.Progress==.5f,"closing modal reconstructs frozen real processing value");
            RefreshVisuals(true);FocusArt(Spot.Board);processingLocked=true;processingUi.Refresh();yield return CaptureBakingTimers("01_切菜一秒_猫头半条.png");
            ProcessFrame(1);model.slots[Spot.Board]=null;
            // Portable bowls must work on any safe countertop, not just the original mixing station.
            foreach(var kind in new[]{Kind.WetBowl,Kind.CreamBottle}){
                var root=new GameObject("进度核对暂放碗");root.transform.position=world.stations[Spot.Mixing].Placement();var floor=root.AddComponent<FloorTarget>();floor.onCountertop=true;floor.item=new Item(kind,true);
                model.held=new Item(Kind.Mixer);focus=null;floorFocus=floor;blockHeldKey=false;countertopAimed=groundAimed=false;ProcessFrame(1);
                ProcessRequire(processingUi.IsVisible&&Mathf.Abs(page.Progress-.5f)<.001f,"portable countertop "+kind+" uses real half-progress");
                ProcessFrame(1);ProcessRequire(!processingUi.IsVisible&&floor.item.kind==(kind==Kind.WetBowl?Kind.Batter:Kind.WhippedCream),"portable "+kind+" completion hides whole card");
                floorFocus=null;Destroy(root);
            }
            var batch=new Item(Kind.WetBowl,true){batchServings=3};model.slots[Spot.Mixing]=batch;model.held=new Item(Kind.Mixer);ProcessFocus(Spot.Mixing);ProcessFrame(2);
            ProcessRequire(batch.kind==Kind.WetBowl&&processingUi.IsVisible&&Mathf.Abs(page.Progress-1f/3)<.001f,"three-portion mixing keeps approved six-second duration and displays one-third after two seconds");
            ProcessFrame(4);ProcessRequire(batch.kind==Kind.Batter&&!processingUi.IsVisible,"batch mixing hides only on actual batch completion");model.slots[Spot.Mixing]=null;
            // Washing is its existing tap-to-start two-second operation; the UI does not change controls.
            model.held=null;ProcessFocus(Spot.DishSink);ApplyInteraction(true,true,false,0);processingUi.Refresh();
            ProcessRequire(model.wash.Running&&processingUi.IsVisible&&page.Progress==0,"washing short-press starts actual wash and empty processing card");
            model.Tick(1,false);processingUi.Refresh();ProcessRequire(processingUi.IsVisible&&page.Progress==.5f&&model.held==null,"wash real one-second progress is halfway without early plate");
            RefreshVisuals(true);FocusArt(Spot.DishSink);processingUi.Refresh();yield return CaptureBakingTimers("02_洗碗一秒_猫头半条.png");
            menuOpen=true;model.Tick(PauseGate.BusinessDelta(5,Paused),false);processingUi.Refresh();ProcessRequire(model.wash.Elapsed==1&&!processingUi.IsVisible,"washing is frozen and hidden by the same pause gate");menuOpen=false;
            model.Tick(1,false);processingUi.Refresh();ProcessRequire(!model.wash.Running&&model.held?.kind==Kind.Plate&&!processingUi.IsVisible,"two-second wash creates one plate and immediately hides cat and track");
            // Instant tap actions and the separate twenty-second baking display must remain distinct.
            model.held=new Item(Kind.SmallBowl,true);ProcessFocus(Spot.Flour);ApplyInteraction(true,true,false,.01f);processingUi.Refresh();
            ProcessRequire(model.held.kind==Kind.FlourBowl&&!processingUi.IsVisible,"instant flour pickup never opens a timed processing bar");
            model.held=new Item(Kind.Batter,true);ProcessFocus(Spot.Pan);ApplyInteraction(true,true,false,.01f);processingUi.Refresh();panCookingProgress.Refresh();
            ProcessRequire(model.CakeInPan(Spot.Pan)!=null&&!processingUi.IsVisible&&panCookingProgress.View(0).Current.elapsedSeconds==0,"instant pour starts separate baking clock without processing UI");
            var plate=new Item(Kind.Plate);plate.cakes.Add(new Item(Kind.OpenCake));model.slots[Spot.Filling]=plate;model.held=new Item(Kind.CookedPotato,true);ProcessFocus(Spot.Filling);ApplyInteraction(true,true,false,.01f);processingUi.Refresh();
            ProcessRequire(plate.cakes[0].Has(Ingredient.Potato)&&!processingUi.IsVisible,"instant filling remains a tap without introducing two-second work");model.slots[Spot.Filling]=null;
            ProcessRequire(head.anchoredPosition==position&&head.sizeDelta==size&&head.localScale==scale,"fixed cat head and frame geometry remain unchanged across actual work types");
            File.WriteAllText(Path.Combine(EvidenceDirectory,"加工进度UI接入检查.txt"),"PASS "+processingChecks+" focused actual-work progress, completion, pause, portable/batch processing and instant-action boundaries.");
        }
    }
}
