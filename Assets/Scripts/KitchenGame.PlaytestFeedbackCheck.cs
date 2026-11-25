using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        int feedbackChecks;
        void FeedbackRequire(bool ok,string detail){KitchenChecks.Require(ok,detail);feedbackChecks++;Debug.Log("PLAYTEST_FEEDBACK_CHECK "+detail);}
        IEnumerator CheckPlaytestFeedback()
        {
            Screen.SetResolution(1440,900,false);
            yield return StartFeedbackFixture("反馈小店");
            automated=false; // Keep production opening/modal gates during this check.
            foreach(var spot in new[]{Spot.StrawberryShelf,Spot.HamShelf})
            {
                var station=world.stations[spot];var root=station.binding.transform.parent;
                var bounds=root.GetComponent<Renderer>().bounds;
                Vector3 normal=(station.ApproachPosition-station.position).normalized;normal.y=0;normal.Normalize();
                var tangent=Vector3.Cross(Vector3.up,normal);
                for(int side=-1;side<=1;side++)
                {
                    Teleport(station.ApproachPosition+tangent*side*.25f);
                    for(int level=-1;level<=1;level++)
                    {
                        var point=bounds.center+normal*(Mathf.Abs(normal.x)*bounds.extents.x+Mathf.Abs(normal.z)*bounds.extents.z);
                        point+=Vector3.up*level*bounds.extents.y*.45f+tangent*side*.18f;
                        Physics.SyncTransforms();AimWithPlayerCamera(point);FindFocus();
                        FeedbackRequire(StationInteraction==station&&activeHighlightedItem==root,$"{spot} visible body selects and highlights at side {side}, height {level}; actual {focus?.spot}");
                    }
                }
                yield return CaptureBakingTimers(spot==Spot.HamShelf?"02_冰柜多角度命中.png":"01_冰箱多角度命中.png");
                Teleport(station.ApproachPosition);AimWithPlayerCamera(station.AimPosition+tangent*(bounds.extents.z+.45f));FindFocus();
                FeedbackRequire(activeHighlightedItem!=root,"looking outside visible appliance clears its highlight "+spot);
                FocusArt(spot);
                // A portable item's trigger in front keeps pickup priority over the appliance.
                var loose=GameObject.CreatePrimitive(PrimitiveType.Sphere);loose.name="检查用暂放物品";
                loose.transform.position=station.AimPosition+normal*.28f;
                loose.transform.localScale=Vector3.one*.22f;loose.GetComponent<Collider>().isTrigger=true;
                var looseTarget=loose.AddComponent<FloorTarget>();looseTarget.item=new Item(Kind.SmallBowl);
                Physics.SyncTransforms();world.cameraView.transform.LookAt(loose.transform.position);FindFocus();
                FeedbackRequire(floorFocus==looseTarget&&activeHighlightedItem==loose.transform,"portable item in front retains pickup/highlight priority "+spot+"; floor="+floorFocus?.name+" focus="+focus?.spot+" highlighted="+activeHighlightedItem?.name);
                Destroy(loose);yield return null;FocusArt(spot);
                var obstacle=GameObject.CreatePrimitive(PrimitiveType.Cube);obstacle.name="检查用隔墙";
                obstacle.transform.position=(world.cat.position+station.AimPosition)*.5f+Vector3.up*.5f;
                obstacle.transform.localScale=new Vector3(.1f,3f,3f);Physics.SyncTransforms();FindFocus();
                FeedbackRequire(StationInteraction!=station,"opaque wall prevents through-wall appliance interaction "+spot);
                Destroy(obstacle);yield return null;Physics.SyncTransforms();FocusArt(spot);
                if(spot==Spot.StrawberryShelf)
                {
                    model.held=new Item(Kind.Strawberry);blockHeldKey=false;ApplyInteraction(true,true,false,.01f);
                    FeedbackRequire(model.held==null&&model.magicFridge.phase==MagicFridgePhase.Loaded,"F on visible fridge inserts actual strawberry");
                    model.Work(spot,2.1f);var bowl=model.At(Spot.BowlShelf);model.slots[Spot.BowlShelf]=null;model.held=bowl;
                    FeedbackRequire(model.Press(spot)&&model.magicFridge.phase==MagicFridgePhase.Idle,"fridge focus fixture releases jam into the actual shared bowl");
                    bowl.kind=Kind.SmallBowl;bowl.stock=0;model.slots[Spot.BowlShelf]=bowl;model.held=null;
                }
                else
                {
                    blockHeldKey=false;ApplyInteraction(true,true,false,.01f);
                    FeedbackRequire(ColdStorageOpen,"F on visible freezer opens the delivered page");CloseColdStorage();
                }
                Teleport(station.ApproachPosition+normal*3.3f);AimWithPlayerCamera(station.AimPosition);FindFocus();
                FeedbackRequire(StationInteraction!=station,"appliance cannot be used beyond reach "+spot);
            }
            // The order is still hidden while the third customer walks, then the
            // actual arrival changes the guide without spawning or holding a berry.
            FocusArt(Spot.Board);model.book.index=2;model.served=model.settled=false;model.held=null;
            BeginCustomerArrival();artistTutorial.Sync();
            FeedbackRequire(model.WaitingForCustomer&&artistTutorial.CurrentId!="TUT-COLD-02A","third customer's walk does not prematurely reveal magic-fridge introduction");
            for(int i=0;i<20&&model.WaitingForCustomer;i++)TickCustomerArrival(1f);
            artistTutorial.Sync();
            FeedbackRequire(!model.WaitingForCustomer&&artistTutorial.CurrentId=="TUT-COLD-02A"&&model.held==null,"actual third customer arrival triggers Wang introduction before picking up strawberry");
            yield return CaptureBakingTimers("03_第三客到台立即介绍冰箱.png");
            yield return ReadTutorial("TUT-COLD-02A");
            FeedbackRequire(artistTutorial.CurrentId=="TUT-COLD-01","intro directs to actual warehouse berry basket without requiring a plated cake; actual "+artistTutorial.CurrentId);
            model.held=new Item(Kind.Strawberry);artistTutorial.Sync();
            FeedbackRequire(artistTutorial.CurrentId=="TUT-COLD-02B","later strawberry pickup follows insertion instruction and does not replay introduction");model.held=null;

            FocusArt(Spot.Board);
            foreach(var app in new[]{TabletApp.Reviews,TabletApp.Ranking,TabletApp.Unlocks})
            {
                tablet.OpenApp(app);reviewsUi.Sync();rankingsUi.Sync();newItemsUi.Sync();artistTutorial.Sync();
                yield return new WaitForSecondsRealtime(.4f);
                Transform page=app==TabletApp.Reviews?reviewsUi.Page.transform:app==TabletApp.Ranking?rankingsUi.Page.transform:newItemsUi.Page.transform;
                var outer=page.parent.GetComponent<Image>();var blocker=page.GetComponentsInChildren<Image>(true).Single(i=>i.name=="InputBlocker");
                FeedbackRequire(outer.color.a==0&&blocker.color.a==0&&outer.raycastTarget&&blocker.raycastTarget,"both backgrounds are transparent while pointer blocking remains for "+app);
                FeedbackRequire(Paused&&!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"scene continues behind page while gameplay and tutorial input are suppressed "+app);
                var results=new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=new Vector2(4,Screen.height/2f)},results);
                FeedbackRequire(results.Count>0&&results[0].gameObject.transform.IsChildOf(page.parent),"transparent outside area intercepts pointer before world/HUD "+app);
                yield return CaptureBakingTimers("04_场景底图_"+app+".png");
                var back=app==TabletApp.Reviews?reviewsUi.Page.back.Button:app==TabletApp.Ranking?rankingsUi.Page.back.Button:newItemsUi.Page.GetComponentsInChildren<Button>().Single(b=>b.name=="BackButton");
                ClickCookingHud(back);yield return new WaitForSecondsRealtime(.35f);
                FeedbackRequire(tablet.Current==TabletApp.Desktop,"actual back click still returns to tablet "+app);
                tablet.Close();reviewsUi.Sync();rankingsUi.Sync();newItemsUi.Sync();
            }
            // Fresh isolated business data; only the changed end presentation is
            // inspected, not the previously passed recipe/score/payment formulae.
            customerArrival.Reset();model=new KitchenModel(settings,null,true,true);BindBusinessSignals();model.TryOpenDay();model.AutoCustomerFlow=true;
            businessSummaryDismissed=businessPresentationCleared=false;
            for(int order=0;order<3;order++)
            {
                model.WaitingForCustomer=false;
                foreach(var recipe in model.Order.cakes)
                {
                    var cake=new Item(Kind.FoldedCake);cake.contents.AddRange(recipe);var plate=new Item(Kind.Plate);plate.cakes.Add(cake);model.held=plate;
                    FeedbackRequire(model.Press(Spot.Delivery),"end presentation fixture delivers actual plate "+order);
                }
                model.AdvanceCustomerAfterServing();
            }
            RefreshVisuals(true);artistTutorial.Sync();endShiftView.Refresh();
            FeedbackRequire(CurrentDayPhase==DayPhase.AwaitFinalMoney&&artistTutorial.CurrentId=="TXT-END-01"&&!endShiftView.IsVisible&&!Paused,"unpaid final orders use Wang guidance without generated panel or forced pause");
            FeedbackRequire(!pauseView.Canvas.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="AwaitPanel"||t.name=="EndOptionsPanel"||t.name=="EndOptionsFallback"),"old generated end panel trees are completely absent");
            yield return CaptureBakingTimers("05_收齐餐费_王大锤引导.png");
            while(model.moneyOnTable>0)model.Press(Spot.Delivery);
            TickBusinessPersistence();artistTutorial.Sync();endShiftView.Refresh();
            FeedbackRequire(CurrentDayPhase==DayPhase.EndOptions&&artistTutorial.CurrentId=="TXT-END-FEE-01"&&!endShiftView.IsVisible,"actual paid daily fee starts Wang's fee explanation before ledger");
            yield return ReadTutorial("TXT-END-FEE-01");TickBusinessPersistence();artistTutorial.Sync();endShiftView.Refresh();
            FeedbackRequire(artistTutorial.CurrentId=="TXT-DAY-SUMMARY"&&endShiftView.IsVisible&&Paused,"daily ledger uses delivered Wang page with a hand-drawn close control");
            FeedbackRequire(artistTutorial.Adapter.page.CurrentFullText.Contains(model.balance.ToString())&&CanStartNextBusinessDay,"ledger renders actual balance and successful save permits next day");
            yield return new WaitForSecondsRealtime(.4f);if(artistTutorial.Adapter.page.IsTyping)artistTutorial.Adapter.page.Advance();
            FeedbackRequire(artistTutorial.Adapter.page.PageCount==1&&artistTutorial.Adapter.page.body.text.Contains(model.balance.ToString()),"all current ledger figures fit one delivered dialogue bubble");
            yield return CaptureBakingTimers("06_日结账本_王大锤素材.png");
            ClickCookingHud(endShiftView.ActionButton);yield return null;artistTutorial.Sync();endShiftView.Refresh();
            FeedbackRequire(CurrentDayPhase==DayPhase.Closing&&artistTutorial.CurrentId=="TXT-END-02","close button releases summary modal and returns to optional Wang closing guide");
            yield return ReadTutorial("TXT-END-02");yield return ReadTutorial("TXT-PHOTO-01");yield return ReadTutorial("TXT-END-04");TickBusinessPersistence();endShiftView.Refresh();
            FeedbackRequire(endShiftView.IsVisible&&!Paused,"closing retains next-day entry without generated options screen");
            int fees=model.Business.data.paidFeeDays.Count,balance=model.balance;
            ClickCookingHud(endShiftView.LedgerButton);yield return null;artistTutorial.Sync();
            FeedbackRequire(CurrentDayPhase==DayPhase.EndOptions&&artistTutorial.CurrentId=="TXT-DAY-SUMMARY"&&model.balance==balance&&model.Business.data.paidFeeDays.Count==fees,"closing can reopen the actual ledger without repeating fees or fee dialogue");
            ClickCookingHud(endShiftView.ActionButton);yield return null;endShiftView.Refresh();
            ClickCookingHud(endShiftView.ActionButton);yield return null;
            FeedbackRequire(model.BusinessDay==2&&CurrentDayPhase==DayPhase.PreOpen&&!endShiftView.IsVisible,"actual hand-drawn next-day button reaches next preparation without losing day checkpoint");
            File.WriteAllText(Path.Combine(EvidenceDirectory,"本次试玩反馈检查.txt"),"PASS "+feedbackChecks+" focused appliance, scene-backed UI, third-arrival and Wang closing checks.");
        }
    }
}
