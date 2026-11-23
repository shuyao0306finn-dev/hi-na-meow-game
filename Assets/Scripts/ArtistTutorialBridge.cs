using System;
using System.Collections.Generic;
using System.Linq;
using NiniUI.Tutorial;
using UnityEngine;

namespace MeowKitchen
{
    // Presentation consumes gameplay facts. Reading a cooking line never creates food.
    [DefaultExecutionOrder(2300)]
    internal sealed class ArtistTutorialBridge : MonoBehaviour
    {
        KitchenGame game;
        internal TutorialUiAdapter Adapter { get; private set; }
        RectTransform canvas;
        string opening = "TXT-OPEN-01", shown, round;
        bool begun, openingDone, introPracticeRead;
        const string BurnSeenKey = "hina.tutorial.once.burnt.v1", FireSeenKey = "hina.tutorial.once.fire.v1";
        bool burntSeen, fireSeen;
        Spot? burnGuide, fireGuide;
        Item burntCake;
        Transform target;
        Vector2 taskHome;
        int pageSibling;
        internal UnityEngine.UI.Button EndPhotoShortcut { get; private set; }
        readonly Vector3[] orderCorners = new Vector3[4];
        readonly HashSet<string> read = new HashSet<string>();
        internal bool ModalOpen => begun && game.started && Adapter.page.gameObject.activeInHierarchy && Adapter.page.ModalVisible;
        internal string CurrentId => shown;

        internal void Bind(KitchenGame owner, TutorialUiAdapter adapter, RectTransform hostCanvas)
        {
            game = owner; Adapter = adapter; canvas = hostCanvas;
            taskHome = ((RectTransform)adapter.page.taskStrip.transform).anchoredPosition;
            pageSibling = adapter.page.transform.GetSiblingIndex();
            adapter.page.onDialogueRead.AddListener(Read);
            adapter.onNamesCommitted.AddListener(Names);
            adapter.page.onSkipPracticeRequested.AddListener(game.TutorialSkipConfirmed);
            adapter.page.onModalRequested.AddListener(_ => game.RefreshCursor());
            // Owner requests order and tutorial together; retain the artist event for other hosts.
        }

        internal void Begin()
        {
            begun = true; openingDone = introPracticeRead = false;
            opening = "TXT-OPEN-01"; shown = null; read.Clear();
            burntSeen = game.pref.Store.GetInt(BurnSeenKey,0)!=0;
            fireSeen = game.pref.Store.GetInt(FireSeenKey,0)!=0;
            burnGuide = fireGuide = null; burntCake = null;
            round = game.model.reviews.RoundId;
            string shop = game.ShopDisplayName;
            const string suffix = "的蛋烘糕店";
            if (shop.EndsWith(suffix, StringComparison.Ordinal)) shop = shop.Substring(0, shop.Length - suffix.Length);
            Adapter.Begin(round, game.model.BusinessDay, game.PlayerDisplayName, shop);
            Sync();
        }

        void Names(string boss, string shop)
        {
            var id = Adapter.page.CurrentStep.id;
            game.TutorialNames(boss, shop);
            if (id == "TXT-OPEN-02") opening = "TXT-OPEN-03";
            else if (id == "TXT-OPEN-03") opening = "TXT-OPEN-04";
            Sync();
        }

        void Read(string id)
        {
            read.Add(id);
            if (id == "TXT-OPEN-01")
            {
                while (game.FirstDay.CurrentDialogueId == "TXT-OPEN-01" && game.FirstDay.Stage == PreOpenStage.OpeningDialogue)
                    game.FirstDay.AdvanceDialogue();
                opening = "TXT-OPEN-02";
            }
            else if (id == "TXT-OPEN-04") openingDone = true;
            else if (id == "TXT-OPEN-06") introPracticeRead = true;
            Sync();
        }

        void LateUpdate() => Sync();
        internal void Sync()
        {
            if (!begun || !game.started || game.model == null || game.model.reviews.RoundId != round)
            {
                Adapter.Hide(); return;
            }
            target = null;
            RefreshClosingShortcut();
            // Interactive pages always take priority. Disable the whole tutorial page so
            // neither the dialogue nor its task/arrow graphics can intercept clicks.
            if (game.menuOpen || game.ColdStorageOpen || game.tablet.IsOpen ||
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
                rank = game.model.ranking });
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
                EndPhotoShortcut.onClick.RemoveAllListeners();
                EndPhotoShortcut.onClick.AddListener(() => { game.tablet.Open(); game.tabletPhotos.OpenCamera(); game.RefreshCursor(); });
            }
            Adapter.page.transform.SetSiblingIndex(pageSibling);
            if (closing && !game.menuOpen) Adapter.page.transform.SetAsLastSibling();
            if (!EndPhotoShortcut) return;
            EndPhotoShortcut.gameObject.SetActive(show);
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
            if (!openingDone) return opening;
            if (game.CurrentDayPhase == DayPhase.PreOpen && game.FirstDay.Active)
            {
                string safety = FirstHazard();
                if (safety != null) return safety;
                if (game.FirstDay.Stage == PreOpenStage.Move)
                    return game.explorationElapsed < KitchenGame.ExplorationSeconds || game.FirstDay.MovedDistance < IntroduceAndFridgeContract.MoveDistanceThreshold ? "TXT-OPEN-05A" : "TXT-OPEN-05B";
                if (!introPracticeRead) return "TXT-OPEN-06";
                if (game.FirstDay.CanOpenDoor) { target = game.world.door ? game.world.door.transform : null; return "TXT-OPEN-08"; }
                return Cooking(true);
            }
            // Business is self-directed after opening. Only the strawberry magic-fridge
            // sequence remains; no cooking, purchase, payment, review or closing tutorial.
            if (!game.BusinessOpen || model.served || model.settled || model.AllOrdersDone) return null;
            Item openPlate = Items().FirstOrDefault(i=>i.kind==Kind.Plate && i.cakes.Any(c=>c.kind==Kind.OpenCake));
            bool berryInUse = Find(Kind.Strawberry)!=null || Find(Kind.StrawberryJar)!=null || model.magicFridge.phase!=MagicFridgePhase.Idle;
            bool berryAlreadyPrepared = Items().Any(i=>i.kind==Kind.Plate && i.cakes.Any(c=>c.Has(Ingredient.Strawberry))) ||
                Enumerable.Range(0,model.PendingDeliveredPlateCount).Any(i=>model.PendingDeliveredIngredients(i).Contains(Ingredient.Strawberry));
            bool orderNeedsBerry = model.Order!=null && model.Order.cakes.Any(c=>c.Contains(Ingredient.Strawberry));
            if (berryInUse || (openPlate!=null && orderNeedsBerry && !berryAlreadyPrepared)) return Strawberry(openPlate);
            return null;
        }

        string FirstHazard()
        {
            if (fireGuide.HasValue && !game.model.FireAt(fireGuide.Value)) fireGuide = null;
            if (!fireSeen) {
                foreach(var pan in KitchenModel.BakingSpots) if(game.model.FireAt(pan)) {
                    fireSeen=true; fireGuide=pan; burnGuide=null;
                    game.pref.Store.SetInt(FireSeenKey,1);game.pref.Store.Flush();break;
                }
            }
            if (fireGuide.HasValue) {
                if(game.model.held?.kind==Kind.Extinguisher){Target(fireGuide.Value);return "TUT-FIRE-B";}
                Target(Find(Kind.Extinguisher),Spot.ExtinguisherShelf);return "TUT-FIRE-A";
            }
            if (!burntSeen) {
                foreach(var pan in KitchenModel.BakingSpots) if(game.model.PanPhase(pan)==3) {
                    burntSeen=true; burnGuide=pan; burntCake=game.model.CakeInPan(pan);
                    game.pref.Store.SetInt(BurnSeenKey,1);game.pref.Store.Flush();break;
                }
            }
            if (burnGuide.HasValue && game.model.CakeInPan(burnGuide.Value)==burntCake &&
                game.model.PanPhase(burnGuide.Value)==3 && !read.Contains("TUT-BURNT")) {
                Target(burnGuide.Value);return "TUT-BURNT";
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
        Item EmptyBowl() => Items().FirstOrDefault(i => i.kind == Kind.SmallBowl || i.kind == Kind.Bowl);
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
            var bowl = EmptyBowl();
            if (bowl == null || h != bowl) return NeedHeld(bowl, "TUT-01A", Spot.BowlShelf);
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
                if (!read.Contains("TUT-COLD-02A")) return "TUT-COLD-02A";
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
            if (id == "TUT-03B") return KitchenModel.BakingSpots.Any(p => game.model.CakeInPan(p) != null);
            if (id == "TUT-02C") return Find(Kind.Batter) != null;
            if (id == "TUT-COLD-02C") return game.model.magicFridge.phase == MagicFridgePhase.Done;
            if (id == "TUT-DOUBLE") return game.model.served;
            return read.Contains(id) && id.StartsWith("TXT-OPEN", StringComparison.Ordinal);
        }
    }
}
