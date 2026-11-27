using System;
using System.Collections.Generic;
using System.Linq;
using NiniUI.Tutorial;
using UnityEngine;

namespace MeowKitchen
{
    // Presentation consumes gameplay facts. Reading a cooking line never creates food.
    [DefaultExecutionOrder(2300)]
    internal sealed partial class ArtistTutorialBridge : MonoBehaviour
    {
        KitchenGame game;
        internal TutorialUiAdapter Adapter { get; private set; }
        RectTransform canvas;
        string opening = "TXT-OPEN-01", shown, round;
        bool begun, openingDone, introPracticeRead;
        bool supplyPageSeen;
        bool burntSeen, fireSeen;
        Spot? burnGuide, fireGuide;
        Item burntCake;
        Transform target;
        Vector2 taskHome;
        int pageSibling;
        internal UnityEngine.UI.Button EndPhotoShortcut { get; private set; }
        internal RectTransform DialogueFrame { get; private set; }
        readonly Vector3[] orderCorners = new Vector3[4];
        readonly HashSet<string> read = new HashSet<string>();
        internal bool ModalOpen => begun && game.started && Adapter.page.gameObject.activeInHierarchy && Adapter.page.ModalVisible;
        internal string CurrentId => shown;

        internal void Bind(KitchenGame owner, TutorialUiAdapter adapter, RectTransform hostCanvas)
        {
            game = owner; Adapter = adapter; canvas = hostCanvas;
            DialogueFrame=adapter.page.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Where(image=>image.name=="DialogueFrame")
                .Select(image=>image.rectTransform)
                .First(frame=>frame.rect.width>1200&&frame.rect.height<500);
            // A fully transparent hit target still needs its mesh for GraphicRaycaster.
            adapter.page.continueButton.targetGraphic.canvasRenderer.cullTransparentMesh=false;
            taskHome = ((RectTransform)adapter.page.taskStrip.transform).anchoredPosition;
            pageSibling = adapter.page.transform.GetSiblingIndex();
            adapter.page.onDialogueRead.AddListener(Read);
            adapter.page.onGlyphRevealed.AddListener(_ => KitchenAudioUi.PlayTyping());
            adapter.onNamesCommitted.AddListener(Names);
            adapter.page.onSkipPracticeRequested.AddListener(game.TutorialSkipConfirmed);
            adapter.page.onModalRequested.AddListener(_ => game.RefreshCursor());
            // Owner requests order and tutorial together; retain the artist event for other hosts.
        }

        internal void Begin()
        {
            ResetApplicationTeaching();
            begun = true; openingDone = introPracticeRead = false;
            supplyPageSeen=false;
            opening = "TXT-OPEN-01"; shown = null; read.Clear();
            burntSeen = NoticeDone("hazard:burnt");
            fireSeen = NoticeDone("hazard:fire");
            burnGuide = fireGuide = null; burntCake = null;
            round = game.model.reviews.RoundId;
            string shop = game.ShopDisplayName;
            Adapter.Begin(round, game.model.BusinessDay, game.PlayerDisplayName, shop);
            Sync();
        }

        void Names(string boss, string shop)
        {
            var id = Adapter.page.CurrentStep.id;
            game.TutorialNames(boss, shop);
            if (id == "TXT-OPEN-02") opening = "TXT-OPEN-03";
            else if (id == "TXT-OPEN-03") opening = "TXT-OPEN-04";
            if(id=="TXT-OPEN-03"&&game.FirstDay.NamesConfirmed)game.SavePreOpenStage("Named");
            Sync();
        }

        void Read(string id)
        {
            if(game.model.Business!=null&&(game.model.Business.Bankrupt||game.model.Business.SaveBlocked))return;
            read.Add(id);
            if (id == "TXT-OPEN-01")
            {
                while (game.FirstDay.CurrentDialogueId == "TXT-OPEN-01" && game.FirstDay.Stage == PreOpenStage.OpeningDialogue)
                    game.FirstDay.AdvanceDialogue();
                opening = "TXT-OPEN-02";
            }
            else if (id == "TXT-OPEN-04") openingDone = true;
            else if (id == "TXT-OPEN-06") introPracticeRead = true;
            else if (id == "TXT-SUP-07") read.Add("TXT-SUP-08"); // Supply teaching ends at receipt; do not repeat cooking instructions.
            else if(id=="TXT-END-FEE-01")game.CompleteBusinessNotice(id);
            else if(id=="TXT-DAY-SUMMARY")game.CloseDayLedger();
            if(game.model.Business?.Closed==true)game.model.Business.CompleteMutation();
            Sync();
        }

        void LateUpdate() => Sync();
        internal void Sync()
        {
            if (!begun || !game.started || game.model == null)
            {
                HideApplicationTeaching();
                Adapter.Hide(); return;
            }
            if(game.model.reviews.RoundId!=round){round=game.model.reviews.RoundId;Adapter.Begin(round,game.model.BusinessDay,game.PlayerDisplayName,game.ShopDisplayName);}
            target = null;
            if(game.model.Business!=null&&(game.model.Business.Bankrupt||
                game.model.Business.data.allTeachingSkipped&&game.CurrentDayPhase!=DayPhase.EndOptions&&game.CurrentDayPhase!=DayPhase.AwaitFinalMoney)){HideApplicationTeaching();Adapter.Hide();return;}
            if(game.tabletPhotos&&game.tabletPhotos.IsCameraOpen&&game.model.Business?.Closed==true)read.Add("TXT-PHOTO-01");
            if(game.BusinessOpen&&game.model.book.index==1&&game.tablet.IsOpen&&game.tablet.Current==TabletApp.Unlocks)supplyPageSeen=true;
            RefreshClosingShortcut();
            if(game.ClosingExploring){HideApplicationTeaching();Adapter.Hide();return;}
            if(PresentApplicationTeaching()) {Adapter.Hide();return;}
            // Interactive pages always take priority. Disable the whole tutorial page so
            // neither the dialogue nor its task/arrow graphics can intercept clicks.
            if (game.CookbookOpen || game.menuOpen || game.ColdStorageOpen || game.tablet.IsOpen ||
                (game.settingsUi != null && game.settingsUi.page.gameObject.activeInHierarchy)) {
                Adapter.Hide(); return;
            }
            string id = Resolve();
            if (string.IsNullOrEmpty(id)) { Adapter.Hide(); shown = null; return; }
            bool external = false;
            var rect = (RectTransform)Adapter.page.transform;
            rect.localScale = Vector3.one * Mathf.Min(canvas.rect.width / 1920f, canvas.rect.height / 1080f);
            if (shown != id)
            {
                if (shown != null && Completed(shown)) Adapter.ReportSuccessfulResult(shown, round + ":" + game.model.book.index + ":" + shown);
                shown = id;
            }
            Adapter.Apply(new TutorialViewState { stepId = id, worldTarget = target,
                worldCamera = game.world.cameraView, externalModalOpen = external,
                bossName = game.FirstDay.BossNameConfirmed ? game.FirstDay.BossName : Adapter.page.BossName,
                shopName = game.FirstDay.ShopNameConfirmed ? game.FirstDay.ShopName : Adapter.page.ShopName,
                rank = game.model.ranking, dialogueOverride=ClosingDialogue(id) });
            // Keep the artist's body-only continue hit area; decoration must not intercept other controls.
            // Include inactive ancestors: hidden name/skip controls must remain clickable when later shown.
            foreach(var graphic in Adapter.page.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                if(!graphic.GetComponentInParent<UnityEngine.UI.Selectable>(true))graphic.raycastTarget=false;
            if(id=="TXT-END-01"&&Adapter.page.DialogueRead)Adapter.page.continueCaption.text="对准出餐口的小鱼干，短按 F 收齐餐费";
            if(id=="TXT-DAY-SUMMARY"&&!Adapter.page.IsTyping)Adapter.page.continueCaption.text="按【空格】或点击文字，继续收工";
            bool practicing = game.CurrentDayPhase == DayPhase.PreOpen && game.FirstDay.Stage == PreOpenStage.Practice;
            Adapter.page.skipButton.gameObject.SetActive(practicing && Adapter.page.CurrentStep.IsPractice);
            if (!practicing) Adapter.page.progress.text = "";
            var strip = (RectTransform)Adapter.page.taskStrip.transform;
            if (game.BusinessOpen && !game.model.WaitingForCustomer && game.cookingHud != null && game.cookingHud.Page.orderRoot.activeInHierarchy) {
                var order = (RectTransform)game.cookingHud.Page.orderRoot.transform;
                order.GetWorldCorners(orderCorners);
                var bottomLeft = rect.InverseTransformPoint(orderCorners[0]);
                var bottomRight = rect.InverseTransformPoint(orderCorners[3]);
                strip.localPosition = new Vector3((bottomLeft.x+bottomRight.x-strip.rect.width)*.5f, bottomLeft.y-12f, 0);
            } else strip.anchoredPosition = taskHome;
        }

        void RefreshClosingShortcut()
        {
            bool closing = game.CurrentDayPhase == DayPhase.EndOptions;
            bool show = closing && !game.tablet.IsOpen && !game.menuOpen;
            if (!EndPhotoShortcut && game.cookingHud != null && game.tabletPhotos) {
                EndPhotoShortcut = Instantiate(game.cookingHud.Page.photoButton, canvas, false);
                EndPhotoShortcut.name = "收工相机 · 原生 HUD 素材";
                // 克隆出来的按钮带着原按钮的持久回调，先换一个空事件，再接带音频反馈的监听。
                EndPhotoShortcut.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                EndPhotoShortcut.onClick.AddListener(() => { if (game == null) return; KitchenAudioUi.Run(EndPhotoShortcut, "tutorial.end-photo", () => { game.tablet.Open(); game.tabletPhotos.OpenCamera(); game.RefreshCursor(); }); });
            }
            Adapter.page.transform.SetSiblingIndex(pageSibling);
            if (closing && !game.menuOpen) Adapter.page.transform.SetAsLastSibling();
            if (!EndPhotoShortcut) return;
            EndPhotoShortcut.gameObject.SetActive(show);
            EndPhotoShortcut.interactable=show&&!game.BusinessSaveBlocked;
            float scale = Mathf.Min(canvas.rect.width/1920f, canvas.rect.height/1080f);
            var rect = (RectTransform)EndPhotoShortcut.transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one;
            rect.sizeDelta=new Vector2(96,96);rect.localScale=Vector3.one*scale;
            rect.anchoredPosition=new Vector2(-32,-32)*scale;
            if (show) rect.SetAsLastSibling();
        }

        string Resolve()
        {
            var model = game.model;
            if(game.CurrentDayPhase==DayPhase.AwaitFinalMoney){Target(Spot.Delivery);return "TXT-END-01";}
            if(game.CurrentDayPhase==DayPhase.EndOptions)return game.PendingBusinessNotice??"TXT-DAY-SUMMARY";
            if(game.CurrentDayPhase==DayPhase.Closing){
                if(model.BusinessDay!=1)return null;
                if(NoticeDone("first-rank:displayed")&&!read.Contains("TXT-END-03"))return "TXT-END-03";
                if(!read.Contains("TXT-END-02"))return "TXT-END-02";
                if(!read.Contains("TXT-PHOTO-01")){target=game.cookingHud?game.cookingHud.Page.photoButton.transform:null;return "TXT-PHOTO-01";}
                return read.Contains("TXT-END-04")?null:"TXT-END-04";
            }
            if (!openingDone) return opening;
            string hazard=FirstHazard();if(hazard!=null)return hazard;
            if (game.CurrentDayPhase == DayPhase.PreOpen && game.FirstDay.Active)
            {
                if (game.FirstDay.Stage == PreOpenStage.Move)
                    return game.explorationElapsed < KitchenGame.ExplorationSeconds || game.FirstDay.MovedDistance < IntroduceAndFridgeContract.MoveDistanceThreshold ? "TXT-OPEN-05A" : "TXT-OPEN-05B";
                if (!introPracticeRead) return "TXT-OPEN-06";
                if (game.FirstDay.CanOpenDoor) { target = game.world.door ? game.world.door.transform : null; return "TXT-OPEN-08"; }
                return Cooking(true);
            }
            if(NeedsFirstCookbookVisit()){target=game.CookbookEntryTarget;return "TUT-COOKBOOK";}
            bool thirdArrived=game.BusinessOpen&&model.BusinessDay==1&&model.book.index==2&&!model.WaitingForCustomer&&!model.served;
            if(thirdArrived&&!read.Contains("TUT-COLD-02A")){Target(Spot.StrawberryShelf);return "TUT-COLD-02A";}
            var first=model.Business?.data.payments.FirstOrDefault(p=>p.day==1);
            if(first!=null&&!first.collected){Target(Spot.Delivery);return "TUT-08";}
            if(game.BusinessOpen&&model.BusinessDay==1&&model.book.index==0&&!model.WaitingForCustomer&&!model.served&&model.held?.kind==Kind.Plate&&model.held.cakes.Any(c=>c.kind==Kind.FoldedCake)){
                Target(Spot.Delivery);return "TUT-07";
            }
            if (!game.BusinessOpen || model.served || model.settled || model.AllOrdersDone) return FirstReviewHint(first);
            string supply=SupplyTeaching();if(supply!=null)return supply;
            if(NeedsFirstFreezerVisit()){Target(Spot.HamShelf);return "TUT-FREEZER";}
            Item openPlate = Items().FirstOrDefault(i=>i.kind==Kind.Plate && i.cakes.Any(c=>c.kind==Kind.OpenCake));
            bool berryInUse = Find(Kind.Strawberry)!=null || Find(Kind.StrawberryJar)!=null || model.magicFridge.phase!=MagicFridgePhase.Idle;
            bool berryAlreadyPrepared = Items().Any(i=>i.kind==Kind.Plate && i.cakes.Any(c=>c.Has(Ingredient.Strawberry))) ||
                Enumerable.Range(0,model.PendingDeliveredPlateCount).Any(i=>model.PendingDeliveredIngredients(i).Contains(Ingredient.Strawberry));
            bool orderNeedsBerry = model.Order!=null && model.Order.cakes.Any(c=>c.Contains(Ingredient.Strawberry));
            if (thirdArrived && (berryInUse || orderNeedsBerry && !berryAlreadyPrepared)) return Strawberry(openPlate);
            return FirstReviewHint(first);
        }
        bool NoticeDone(string id)=>game.model.Business?.data.completedNotices.Contains(id)==true;
        void MarkNotice(string id){var notices=game.model.Business?.data.completedNotices;if(notices!=null&&!notices.Contains(id))notices.Add(id);}
        bool NeedsFirstCookbookVisit()=>game.BusinessOpen&&game.model.BusinessDay==1&&game.model.book.index==0&&!game.model.WaitingForCustomer&&!game.model.served&&game.model.Business?.data.allTeachingSkipped!=true&&!NoticeDone("cookbook:first-open");
        internal void NotifyCookbookOpened(){if(NeedsFirstCookbookVisit())MarkNotice("cookbook:first-open");}
        internal void NotifyFirstRankDisplayed(){if(game.model.BusinessDay==1&&game.model.Business?.Closed==true&&!NoticeDone("first-rank:displayed")){MarkNotice("first-rank:displayed");game.model.Business.CompleteMutation();}}
        string ClosingDialogue(string id)
        {
            if(id=="TXT-END-FEE-01")return Adapter.Copy.Find(id).dialogue.Replace("{余额}",game.model.balance.ToString());
            if(id!="TXT-DAY-SUMMARY")return null;
            var s=game.CurrentBusinessSummary;
            if(s==null)return "今天的账本还在整理中喵。";
            return $"老板，第{s.day}天收工啦喵！营业收入 {s.receipts}、房租水电 -{s.fixedExpenses}、余额 {s.balance} 小鱼干。今天接待 {s.customers} 位顾客，评分 {s.stars:0.0} 星，进度已自动保存喵。";
        }
        internal void CompleteIngredientLearning(){read.Add("TXT-SUP-03");MarkNotice("NEWS-FIVE-LEARNED");}
        bool NeedsFirstFreezerVisit()=>game.model.BusinessDay==1&&game.model.book.index==1&&!NoticeDone("freezer:first-open")&&SupplyGuideState.AllFiveUnlocked(game.model)&&!SupplyGuideState.NeedsSupply(game.model)&&Find(Kind.Ham)==null;
        internal void NotifyFreezerOpened(){if(game.model.BusinessDay==1&&game.model.book.index>=1)MarkNotice("freezer:first-open");}
        internal void NotifyFirstReviewDisplayed(){if(game.model.reviews.Entries.Any(e=>e.businessDay==1))MarkNotice("first-review:displayed");}
        string FirstReviewHint(OrderPayment first)
        {
            if(first==null||!first.collected||NoticeDone("first-review:displayed")||game.model.reviews.Count==0)return null;
            target=game.cookingHud?game.cookingHud.Page.phoneButton.transform:null;return "TUT-09";
        }
        string SupplyTeaching(){
            if(game.model.BusinessDay!=1||game.model.book.index!=1||read.Contains("TXT-SUP-08")||game.model.WaitingForCustomer)return null;
            if(!SupplyGuideState.AllFiveUnlocked(game.model)){
                if(supplyPageSeen)return "TXT-SUP-03";
                return "TXT-SUP-01";
            }
            var step=SupplyGuideState.Evaluate(game.model,game.tablet);
            if(step==SupplyGuideStep.OrderSupply)return "TXT-SUP-04";
            if(step==SupplyGuideStep.ReceiveBox){Target(Spot.SupplyWindow);return "TXT-SUP-06";}
            if(step==SupplyGuideStep.CloseTablet)return "TXT-SUP-05";
            if(step==SupplyGuideStep.Ready&&!read.Contains("TXT-SUP-07"))return "TXT-SUP-07";
            return null;
        }
        internal void CaptureBusinessTutorial(BusinessCheckpoint save){save.tutorialRead=read.ToArray();save.openingDone=openingDone;save.introPracticeRead=introPracticeRead;save.supplyPageSeen=supplyPageSeen;}
        internal void RestoreBusinessTutorial(BusinessCheckpoint save){
            Begin();read.Clear();foreach(var id in save.tutorialRead??new string[0])read.Add(id);
            openingDone=save.openingDone||save.phase!="Opening"||save.rules.allTeachingSkipped;
            introPracticeRead=save.introPracticeRead;supplyPageSeen=save.supplyPageSeen;Sync();
        }

        string FirstHazard()
        {
            if (fireGuide.HasValue && !game.model.FireAt(fireGuide.Value)) fireGuide = null;
            if (!fireSeen) {
                foreach(var pan in KitchenModel.BakingSpots) if(game.model.FireAt(pan)) {
                    fireSeen=true; fireGuide=pan; burnGuide=null;
                    MarkNotice("hazard:fire");break;
                }
            }
            if (fireGuide.HasValue) {
                if(game.model.held?.kind==Kind.Extinguisher){Target(fireGuide.Value);return "TUT-FIRE-B";}
                Target(Find(Kind.Extinguisher),Spot.ExtinguisherShelf);return "TUT-FIRE-A";
            }
            if (!burntSeen) {
                foreach(var pan in KitchenModel.BakingSpots) if(game.model.PanPhase(pan)==3) {
                    burntSeen=true; burnGuide=pan; burntCake=game.model.CakeInPan(pan);
                    MarkNotice("hazard:burnt");break;
                }
            }
            if (burnGuide.HasValue && !read.Contains("TUT-BURNT")) {
                if(game.model.CakeInPan(burnGuide.Value)==burntCake&&game.model.PanPhase(burnGuide.Value)==3){Target(burnGuide.Value);return "TUT-BURNT";}
                if(game.model.held==burntCake){Target(Spot.Trash);return "TUT-BURNT";}
            }
            burnGuide=null;return null;
        }

        IEnumerable<Item> Items()
        {
            if (game.model.held != null) yield return game.model.held;
            foreach (var item in game.model.slots.Values) if (item != null) yield return item;
            foreach (var item in game.model.onFloor) if (item != null) yield return item;
        }
        Item Find(Kind kind) => Items().FirstOrDefault(i => i.kind == kind);
        Item EmptyBowl() => Items().FirstOrDefault(i => i.kind == Kind.SmallBowl && i.bowlType==BowlType.WhiteFilling);
        void Target(Spot spot) { target = game.TutorialItemTarget(null, spot); }
        void Target(Item item, Spot fallback) { target = game.TutorialItemTarget(item, fallback); }
        string NeedHeld(Item item, string id, Spot fallback)
        { Target(item, fallback); return id; }

        string Cooking(bool practice)
        {
            var m = game.model;
            var h = m.held;
            foreach (var pan in KitchenModel.BakingSpots)
                if (m.PanPhase(pan) == 2) { Target(pan); return "TUT-05"; }
            Item folded = Items().FirstOrDefault(i => i.kind == Kind.Plate && i.cakes.Any(c => c.kind == Kind.FoldedCake));
            if (folded != null)
            {
                if (!practice) { Target(Spot.Delivery); return m.Order.CakeCount == 2 ? "TUT-DOUBLE" : "TUT-07"; }
                Target(folded, Spot.Filling); return "TUT-06B";
            }
            Item plate = Items().FirstOrDefault(i => i.kind == Kind.Plate && i.cakes.Any(c => c.kind == Kind.OpenCake));
            Item cake = plate?.cakes.First(c => c.kind == Kind.OpenCake) ?? Find(Kind.OpenCake);
            if (cake != null)
            {
                if (plate == null)
                {
                    var clean = Find(Kind.Plate);
                    if (clean == null)
                    {
                        Target(h == null ? Spot.DishSink : Spot.Spare);
                        return h == null ? "TUT-07A-2" : "TUT-07A-1";
                    }
                    Target(h == clean ? cake : clean, Spot.Filling); return "TUT-05B";
                }
                if (m.Order == null || practice || m.book.index == 0)
                {
                    if (!cake.Has(Ingredient.Potato)) return Potato(plate);
                    Target(plate, Spot.Filling); return "TUT-06B";
                }
                if (m.book.index == 1)
                {
                    if (!cake.Has(Ingredient.Potato)) return Potato(plate);
                    if (!cake.Has(Ingredient.Ham)) return IngredientPrep(Ingredient.Ham, plate);
                    if (!cake.Has(Ingredient.Floss)) return IngredientPrep(Ingredient.Floss, plate);
                    Target(plate, Spot.Filling); return "TUT-06B";
                }
                bool strawberryUsed = Enumerable.Range(0,m.PendingDeliveredPlateCount).Any(i=>m.PendingDeliveredIngredients(i).Contains(Ingredient.Strawberry)) || Items().Where(i=>i.kind==Kind.Plate).Any(p=>p.cakes.Any(c=>c!=cake && c.Has(Ingredient.Strawberry)));
                if (!cake.Has(Ingredient.Strawberry) && !cake.Has(Ingredient.Chocolate))
                    return strawberryUsed ? IngredientPrep(Ingredient.Chocolate,plate) : Strawberry(plate);
                if (!cake.Has(Ingredient.Cream)) return Cream(plate);
                Target(plate, Spot.Filling); return "TUT-06B";
            }
            if (KitchenModel.BakingSpots.Any(p => m.CakeInPan(p) != null))
            {
                return null; // Live per-pot bar replaces the old automatic timing dialogue.
            }
            var batter = Find(Kind.Batter);
            if (batter != null)
            {
                if(practice&&!Items().Any(i=>i.kind==Kind.CookedPotato&&i.bowlType==BowlType.WhiteFilling))return Potato(null);
                if(h!=null&&h!=batter){Target(Spot.Spare);return "TUT-03A";}
                if (h != batter) return NeedHeld(batter, "TUT-03A", Spot.Mixing);
                Target(KitchenModel.BakingSpots.First(p => m.CakeInPan(p) == null)); return "TUT-03B";
            }
            var wet = Find(Kind.WetBowl);
            if (wet != null)
            {
                if (h == wet) { Target(Spot.Mixing); return "TUT-02B"; }
                if (h?.kind != Kind.Mixer) Target(Find(Kind.Mixer), Spot.ToolShelf); else Target(wet, Spot.Mixing);
                return "TUT-02C";
            }
            var flour = Find(Kind.FlourBowl);
            if (flour != null) { Target(h == flour ? null : flour, h == flour ? Spot.Water : Spot.Mixing); return "TUT-02A"; }
            var bowl = Find(Kind.Bowl);
            if (bowl == null || h != bowl) return NeedHeld(bowl, "TUT-01A", Spot.BatterShelf);
            Target(Spot.Flour); return "TUT-01B";
        }

        string Potato(Item plate)
        {
            var m = game.model; var h = m.held;
            var cooked = Find(Kind.CookedPotato);
            if (cooked != null)
            {
                if (h == cooked) { Target(plate, Spot.Filling); return "TUT-06A"; }
                if (h?.kind != Kind.SmallBowl) Target(EmptyBowl(), Spot.BowlShelf); else Target(cooked, Spot.Stove);
                return "TUT-04H";
            }
            foreach (var spot in new[] { Spot.Stove, Spot.Stove2 })
                if (m.At(spot)?.kind == Kind.CutPotato) { Target(spot); return "TUT-04G"; }
            var cut = Find(Kind.CutPotato);
            if (cut != null)
            {
                if (h == cut) { Target(Spot.Stove); return "TUT-04F"; }
                if (h?.kind != Kind.SmallBowl) { Target(EmptyBowl(), Spot.BowlShelf); return "TUT-04D"; }
                Target(cut, Spot.Board); return "TUT-04E";
            }
            var potato = Find(Kind.Potato);
            if (potato != null) { Target(potato == h ? null : potato, Spot.Board); return potato == h ? "TUT-04B" : "TUT-04C"; }
            Target(Spot.PotatoShelf); return "TUT-04A";
        }

        string Strawberry(Item plate)
        {
            var m = game.model; var h = m.held;
            if (h?.kind == Kind.StrawberryJar) { Target(plate, Spot.Filling); return "TUT-COLD-02E"; }
            var jam = Find(Kind.StrawberryJar);
            if (jam != null) return NeedHeld(jam, "TUT-COLD-02E", Spot.StrawberryShelf);
            if (m.magicFridge.phase == MagicFridgePhase.Done)
            {
                if (h?.kind != Kind.SmallBowl) Target(EmptyBowl(), Spot.BowlShelf); else Target(Spot.StrawberryShelf);
                return "TUT-COLD-02D";
            }
            if (m.magicFridge.phase != MagicFridgePhase.Idle) { Target(Spot.StrawberryShelf); return "TUT-COLD-02C"; }
            if (Find(Kind.Strawberry) is Item berry)
            {
                Target(berry == h ? null : berry, Spot.StrawberryShelf); return "TUT-COLD-02B";
            }
            Target(KitchenModel.StrawberryStockSpot); return "TUT-COLD-01";
        }

        string Cream(Item plate)
        {
            var h = game.model.held;
            var whipped = Find(Kind.WhippedCream) ?? Find(Kind.CreamJar);
            if (whipped != null) { Target(h == whipped ? plate : whipped, Spot.Filling); return "TUT-CREAM-B"; }
            var raw = Find(Kind.CreamBottle);
            if (raw != null) {
                if (h == raw) Target(Spot.Mixing);
                else if (h?.kind == Kind.Mixer) Target(raw, Spot.Mixing);
                else Target(Find(Kind.Mixer), Spot.ToolShelf);
                return "TUT-CREAM-B";
            }
            if (h?.kind != Kind.SmallBowl) Target(EmptyBowl(), Spot.BowlShelf); else Target(Spot.HamShelf);
            return "TUT-CREAM-A";
        }

        string IngredientPrep(Ingredient ingredient, Item plate)
        {
            // The delivered package has no separate ham/floss operation IDs. Keep its
            // official second-order explanation, and point at the actual next object.
            var m = game.model; var def = Ingredients.Of(ingredient);
            var ready = Items().FirstOrDefault(i => i.kind == def.readyKind);
            if (ready != null) Target(m.held == ready ? plate : ready, Spot.Filling);
            else if (ingredient == Ingredient.Ham)
            {
                var raw = Find(Kind.Ham);
                Target(raw, raw == null ? Spot.HamShelf : Spot.Board);
            }
            else { Spot shelf; Target(IntroduceAndFridgeContract.IsCold(ingredient) ? Spot.HamShelf : Ingredients.FormalShelfOf(ingredient,out shelf) ? shelf : Spot.FlossShelf); }
            return ingredient == Ingredient.Chocolate ? "TUT-DOUBLE" : "TXT-SUP-08";
        }

        bool Completed(string id)
        {
            if(id=="TUT-COOKBOOK")return NoticeDone("cookbook:first-open");
            if (id == "TUT-03B") return KitchenModel.BakingSpots.Any(p => game.model.CakeInPan(p) != null);
            if (id == "TUT-02C") return Find(Kind.Batter) != null;
            if (id == "TUT-COLD-02C") return game.model.magicFridge.phase == MagicFridgePhase.Done;
            if (id == "TUT-DOUBLE") return game.model.served;
            return read.Contains(id) && id.StartsWith("TXT-OPEN", StringComparison.Ordinal);
        }
    }
}
