using System;
using System.Collections;
using System.IO;
using System.Linq;
using NiniUI.BasicMotion;
using NiniUI.Ordering;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace MeowKitchen
{
    public partial class KitchenGame
    {
        int orderMotionChecks;
        IEnumerator CheckStartFooter()
        {
            Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.6f);
            var menu=openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true);
            ORequire(menu.GetComponentsInChildren<Button>(true).Length==3&&menu.Effects.Length==3&&!menu.transform.Find("RecipeButton"),"recipe control is removed and opening/settings/quit remain");
            var left=(RectTransform)menu.settingsButton.transform;var right=(RectTransform)menu.QuitButton.transform;
            ORequire(left.sizeDelta==new Vector2(178.25f,92)&&right.sizeDelta==new Vector2(230,92),"both footer buttons grow fifteen percent with original artwork proportions");
            float gap=right.anchoredPosition.x-right.rect.width*.5f-(left.anchoredPosition.x+left.rect.width*.5f);
            ORequire(Mathf.Abs(gap-12)<.01f&&left.anchoredPosition.y==right.anchoredPosition.y,"footer buttons align with a compact twelve-unit gap");
            for(int i=0;i<80&&openingMenu.BackgroundVideo&&!openingMenu.BackgroundVideo.Image.enabled;i++)yield return new WaitForSecondsRealtime(.1f);
            yield return new WaitForSecondsRealtime(2);yield return CaptureBakingTimers("开门页_删除菜谱_双按钮放大靠拢.png");
            // A detached page exercises quit callback without exiting the test player.
            var clone=Instantiate(openingUiAssets.mainMenu,pauseView.Canvas.transform,false).GetComponent<NiniUI.StartMenu.StartMenuPage>();
            ((RectTransform)clone.transform).localScale=Vector3.one*.7f;
            int settings=0,quit=0;clone.onSettingsRequested.AddListener(()=>settings++);clone.onQuitRequested.AddListener(()=>quit++);
            yield return MotionCheck(clone.Effects[1],()=>ClickCookingHud(clone.settingsButton),1,()=>settings);
            yield return MotionCheck(clone.Effects[2],()=>ClickCookingHud(clone.QuitButton),1,()=>quit);
            clone.settingsButton.onClick.Invoke();clone.gameObject.SetActive(false);yield return new WaitForSecondsRealtime(.3f);
            ORequire(settings==1&&!clone.IsAnimating,"closing cancels an unfinished footer click");Destroy(clone.gameObject);yield return null;
            ClickCookingHud(menu.settingsButton);yield return new WaitForSecondsRealtime(.4f);
            ORequire(openingMenu.SettingsOpen,"real enlarged settings button still opens settings");openingMenu.Back();yield return null;
            ORequire(menu.gameObject.activeInHierarchy,"return restores the revised opening page");
            File.WriteAllText(Path.Combine(EvidenceDirectory,"开门页双按钮检查.txt"),"PASS "+orderMotionChecks+" focused layout and direct footer callback checks.");
        }
        bool MergeAudioCheck=>Array.IndexOf(Environment.GetCommandLineArgs(),"-merge-ui-audio-only")>=0;
        void PrepareButtonAudioCheck()
        {
            var fixture=ScriptableObject.CreateInstance<KitchenAudioConfig>();
            fixture.sfx=new[]{new KitchenSfxDefinition{id=KitchenSfxIds.UiClick,clip=AudioClip.Create("UI merge event fixture",4410,1,44100,false),volume=.01f}};
            AudioManager.Initialize(fixture);
        }
        IEnumerator CheckRecipeCatMotion()
        {
            Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.6f);
            var menu=openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true);
            var page=fishOpening.Page;
            ClickCookingHud(menu.openBusinessButton);yield return new WaitForSecondsRealtime(.4f);
            ORequire(page.gameObject.activeInHierarchy&&page.CardEffects.Length==4,"selection page exposes four shared interaction effects");
            page.PlayerName.text="动效核对";page.ShopName.text="小店";
            int calls=0,received=-1;page.SelectionChanged+=index=>{calls++;received=index;};
            for(int i=0;i<4;i++)
            {
                int index=i;
                var effect=page.CardEffects[i];var rect=(RectTransform)page.CardButtons[i].transform;
                var position=rect.anchoredPosition;var size=rect.sizeDelta;
                ORequire(!page.CardButtons[i].GetComponent<NiniUI.FishSpineButton>().pointerFeedback,"legacy pointer animation disabled for card "+i);
                yield return MotionCheck(effect,()=>{ClickCookingHud(page.CardButtons[index]);ORequire(!page.Confirm.interactable,"confirm cannot commit a previous cat during card bounce "+index);},i+1,()=>calls);
                ORequire(page.Selected==i&&received==i&&SelectedFishCat==(FishCatChoice)i&&SelectedPlayerId==CatModels.PlayerForCard(i),"card callback retains corresponding player identity "+i);
                ORequire(rect.anchoredPosition==position&&rect.sizeDelta==size&&page.Confirm.interactable&&page.CardButtons.All(b=>b.interactable),"card geometry and confirmation recover after bounce "+i);
                ORequire(page.CardButtons.Count(b=>b.GetComponent<NiniUI.FishSpineButton>().selectionMark.activeSelf)==1&&page.CardButtons[i].GetComponent<NiniUI.FishSpineButton>().selectionMark.activeSelf,"exclusive selected appearance retained "+i);
            }
            var cancel=page.CardEffects[0];cancel.Button.onClick.Invoke();
            ORequire(!page.Confirm.interactable&&!page.CardButtons[1].interactable,"a pending card selection blocks conflicting selection and confirmation");
            page.gameObject.SetActive(false);yield return new WaitForSecondsRealtime(.35f);
            ORequire(calls==4&&!cancel.Busy&&page.Selected==3&&cancel.visualTarget.localScale==cancel.OriginalScale,"closing selection cancels pending callback and restores card scale");
            page.gameObject.SetActive(true);yield return null;
            ORequire(page.Confirm.interactable&&page.CardButtons.All(b=>b.interactable),"reopening selection restores button interaction");
            var hover=page.CardEffects[2];hover.OnPointerEnter(null);yield return new WaitForSecondsRealtime(.25f);
            yield return CaptureBakingTimers("02_选猫悬停放大与选中.png");hover.OnPointerExit(null);
            ClickCookingHud(page.Confirm);yield return new WaitForSecondsRealtime(1.5f);
            ORequire(PlayerStartsAccepted==1&&ConfirmedFishCat==FishCatChoice.Siamese&&ConfirmedPlayerId==CatModels.PlayerForCard(3),"confirm starts once with the final selected cat");
            File.WriteAllText(Path.Combine(EvidenceDirectory,"菜谱字体与选猫动效检查.txt"),"PASS "+orderMotionChecks+" checks covering only recipe font and cat-card motion plus direct selection/confirmation effects.");
        }
        void ORequire(bool value,string detail){KitchenChecks.Require(value,detail);orderMotionChecks++;Debug.Log("ORDER_BUTTON_CHECK "+detail);}
        IEnumerator MotionCheck(BasicButtonInteraction effect,Action click,int expected,Func<int> count)
        {
            int soundBefore=MergeAudioCheck?AudioManager.PlayedOneShotCount:0;
            var root=(RectTransform)effect.transform;var size=root.rect.size;var scale=root.localScale;
            effect.OnPointerEnter(new PointerEventData(EventSystem.current));yield return new WaitForSecondsRealtime(.25f);
            ORequire(effect.visualTarget.localScale.x>effect.OriginalScale.x*1.05f&&root.rect.size==size&&root.localScale==scale,"hover scales artwork while fixed hit area and layout stay unchanged "+effect.name);
            click();click();yield return new WaitForSecondsRealtime(.08f);
            ORequire(effect.Busy&&count()==expected-1,"click bounce delays existing callback and ignores repeated clicks "+effect.name);
            yield return new WaitForSecondsRealtime(.22f);
            ORequire(!effect.Busy&&count()==expected,"one existing callback after animation "+effect.name);
            if(MergeAudioCheck)ORequire(AudioManager.PlayedOneShotCount==soundBefore+1,"merged animated button emits exactly one accepted click event "+effect.name);
            effect.OnPointerExit(null);yield return new WaitForSecondsRealtime(.25f);
            ORequire(Vector3.Distance(effect.visualTarget.localScale,effect.OriginalScale)<.001f,"pointer exit restores original visual size "+effect.name);
        }
        IEnumerator OpenOrderingCheck()
        {
            tablet.Close();tablet.Open();tabletDesktop.Sync();yield return new WaitForSecondsRealtime(.1f);ClickTabletControl(3);yield return new WaitForSecondsRealtime(.35f);orderingUi.Sync();
            ORequire(orderingUi.IsVisible&&Paused&&tablet.Current==TabletApp.Supply,"real tablet supply icon opens delivered compact ordering UI and freezes gameplay");
        }
        IEnumerator OrderRowClick(string key,bool plus=true)
        {
            var page=orderingUi.Page;var row=page.Rows.Single(r=>r.IngredientId==key);var rect=(RectTransform)row.transform;
            Canvas.ForceUpdateCanvases();page.scroll.StopMovement();page.listContent.anchoredPosition=new Vector2(0,Mathf.Clamp(-rect.anchoredPosition.y,0,Mathf.Max(0,page.listContent.rect.height-page.scroll.viewport.rect.height)));
            yield return null;ClickCookingHud((plus?row.plus:row.minus).Button);yield return new WaitForSecondsRealtime(.3f);
        }
        IEnumerator CheckOrderingButtons()
        {
            if(MergeAudioCheck)PrepareButtonAudioCheck();
            Screen.SetResolution(1440,900,false);yield return new WaitForSecondsRealtime(.6f);
            for(int i=0;i<80&&openingMenu.BackgroundVideo&&!openingMenu.BackgroundVideo.Image.enabled;i++)yield return new WaitForSecondsRealtime(.1f);
            Debug.Log("TITLE_CURRENT_VIDEO "+(openingMenu.BackgroundVideo?("enabled="+openingMenu.BackgroundVideo.Image.enabled+" playing="+openingMenu.BackgroundVideo.Player.isPlaying+" error="+openingMenu.BackgroundVideo.LastError):"none"));
            yield return new WaitForSecondsRealtime(2f);
            foreach(var graphic in pauseView.Canvas.GetComponentsInChildren<Graphic>())if(graphic.enabled&&RectTransformUtility.RectangleContainsScreenPoint(graphic.rectTransform,new Vector2(Screen.width*.5f,Screen.height*.45f)))Debug.Log("TITLE_CENTER_GRAPHIC "+graphic.name+" "+graphic.GetType().Name+" colour="+graphic.color+" material="+graphic.material.name);
            yield return CaptureBakingTimers("00_开门四个独立按钮.png");
            // Independent clone verifies all four actual start-page bindings without
            // quitting the test player or transitioning away from the live opening.
            var menu=Instantiate(openingUiAssets.mainMenu,pauseView.Canvas.transform,false).GetComponent<NiniUI.StartMenu.StartMenuPage>();
            var menuRect=(RectTransform)menu.transform;menuRect.localScale=Vector3.one*.7f;

            int[] calls=new int[3];var events=new[]{menu.onOpenBusinessRequested,menu.onSettingsRequested,menu.onQuitRequested};
            for(int i=0;i<3;i++){int index=i;events[i].AddListener(()=>calls[index]++);}
            ORequire(menu.Effects.Length==3&&menu.QuitButton.targetGraphic.GetComponent<Image>().sprite,"three real start controls retain native artwork without recipe");
            for(int i=0;i<3;i++){int index=i;yield return MotionCheck(menu.Effects[i],()=>menu.Effects[index].Button.onClick.Invoke(),1,()=>calls[index]);}
            menu.settingsButton.onClick.Invoke();menu.gameObject.SetActive(false);yield return new WaitForSecondsRealtime(.3f);menu.gameObject.SetActive(true);
            ORequire(calls[1]==1&&!menu.IsAnimating,"closing during a bounce cancels the pending settings callback");
            Destroy(menu.gameObject);yield return null;
            yield return StartFeedbackFixture("按钮订货核对");automated=false;
            tablet.Open();tabletDesktop.Sync();yield return null;
            var desktop=tabletDesktop.page;
            ORequire(desktop.Effects.Length==8&&desktop.GetComponentsInChildren<BasicHoverDisplay>().Count(e=>e.GetType()==typeof(BasicHoverDisplay))==2,"eight functional tablet entries use interaction and read-only day/clock use display template");
            var display=desktop.dayText.GetComponent<BasicHoverDisplay>();ORequire(desktop.dayText.raycastTarget&&!display.GetComponent<Button>(),"read-only day display can receive hover without adding a click action");
            for(int i=0;i<8;i++)
            {
                tablet.Open();tabletDesktop.Sync();yield return null;int called=0;NiniUI.TabletDesktop.TabletDesktopAction received=0;
                UnityEngine.Events.UnityAction<NiniUI.TabletDesktop.TabletDesktopAction> listener=a=>{called++;received=a;};desktop.onActionRequested.AddListener(listener);
                int soundBefore=MergeAudioCheck?AudioManager.PlayedOneShotCount:0;
                ClickTabletControl(i);ClickTabletControl(i);yield return new WaitForSecondsRealtime(.32f);
                ORequire(called==1&&(int)received==i,"tablet animation routes exactly one existing action "+i);
                if(MergeAudioCheck)ORequire(AudioManager.PlayedOneShotCount==soundBefore+1,"merged tablet button emits exactly one click sound "+i);
                desktop.onActionRequested.RemoveListener(listener);
                if(tabletPhotos.IsOpen)tabletPhotos.Close();if(settingsUi&&settingsUi.page.gameObject.activeSelf)settingsUi.page.gameObject.SetActive(false);
                tablet.Close();tabletDesktop.Sync();
            }
            if(MergeAudioCheck)
            {
                yield return OpenOrderingCheck();
                int soundBefore=AudioManager.PlayedOneShotCount;
                yield return OrderRowClick("FLOUR");
                ORequire(orderingUi.Page.Cart.Quantity("FLOUR")==1&&AudioManager.PlayedOneShotCount==soundBefore+1,"replacement ordering plus retains exactly one quantity change and audio event");
                soundBefore=AudioManager.PlayedOneShotCount;yield return OrderRowClick("FLOUR",false);
                ORequire(orderingUi.Page.Cart.Quantity("FLOUR")==0&&AudioManager.PlayedOneShotCount==soundBefore+1,"replacement ordering minus retains exactly one quantity change and audio event");
                yield return OrderRowClick("FLOUR");soundBefore=AudioManager.PlayedOneShotCount;int cashBefore=model.balance;
                ClickCookingHud(orderingUi.Page.confirm.Button);yield return new WaitForSecondsRealtime(.35f);
                ORequire(model.balance==cashBefore-5&&model.commerce.BoxWaiting&&AudioManager.PlayedOneShotCount==soundBefore+1,"replacement ordering submit pays once and retains one accepted click sound");
                File.WriteAllText(Path.Combine(EvidenceDirectory,"合并按钮与音效检查.txt"),"PASS "+orderMotionChecks+" checks of conflicting start/tablet callbacks, cancellation and exactly-once audio only. Fixture verifies event routing, not formal sound quality.");
                yield break;
            }
            foreach(var sku in Enum.GetValues(typeof(SupplySku)).Cast<SupplySku>())ORequire(CommerceState.UnitsPerPack(sku)==1&&CommerceState.PackPriceOf(sku)==(sku==SupplySku.Flour?5:10),"single-portion price and arrival quantity "+sku);
            yield return OpenOrderingCheck();
            var page=orderingUi.Page;ORequire(page.catalog.ingredients.Count==7&&page.Rows.Count==2&&page.Rows.First().IngredientId=="FLOUR"&&page.Rows.Single(r=>r.IngredientId=="FLOUR").plus.Button.interactable,"seven-item catalog shows only flour and potato initially, flour first and purchasable without learning");
            var icons=Resources.Load<NiniUI.FoodIcons.FoodIconCatalog>("UI/FoodIconCatalog");
            ORequire(icons&&page.Rows.All(r=>r.icon.sprite)&&page.catalog.ingredients.All(i=>i.icon&&!i.missingRawIcon)&&newItemsUi.Page.catalog.items.All(i=>i.icon&&!i.placeholderArt),"new native raw art replaces all ordering and new-item placeholders");
            ORequire(cookingHud.Page.ingredientSprites[0]==icons.OrderIcon("T")&&icons.RawIcon("T")!=icons.OrderIcon("T")&&cookingHud.Page.ingredientSprites[1]==null&&cookingHud.Page.ingredientSprites[5]==null,"orders use processed icons while missing chopped ham/chocolate keep textual labels instead of wrong raw images");
            var flourRow=page.Rows.Single(r=>r.IngredientId=="FLOUR");ORequire(flourRow.stockFill.sprite==flourRow.stockRed&&Mathf.Abs(flourRow.stockFill.fillAmount-8f/30)<.001f,"initial flour stock has real short red bar");
            ORequire(!page.Rows.Any(r=>r.IngredientId=="HAM"),"unlearned ingredients are absent rather than disabled shopping rows");
            int balance=model.balance,flour=model.flourStock;
            yield return OrderRowClick("FLOUR");
            ORequire(page.Cart.Quantity("FLOUR")==1&&page.totalText.text=="5"&&model.balance==balance&&model.flourStock==flour,"actual plus selects one flour at five without early stock or cash changes");
            yield return CaptureBakingTimers("01_订货紧密排版与按份金额.png");
            var firstRequest=page.Cart.Request(page.catalog,page.Data);
            ClickCookingHud(page.confirm.Button);ClickCookingHud(page.confirm.Button);yield return new WaitForSecondsRealtime(.35f);
            ORequire(model.balance==balance-5&&model.flourStock==flour&&model.commerce.ReservedOf(SupplySku.Flour)==1&&model.commerce.BoxWaiting,"actual animated confirm charges once and reserves exactly one flour");
            ORequire(!page.confirm.Button.interactable&&!page.AwaitingHost&&page.Cart.Kinds(page.catalog)==0,"authoritative response clears cart and disables buying while a box waits");
            var receipt=model.Business.data.orderingReceipts.Last();firstRequest.requestId=receipt.requestId;
            ORequire(SubmitOrdering(firstRequest,out _)&&model.balance==balance-5,"duplicate accepted request returns same result without duplicate charge");
            ORequire(!model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Flour,1)},out _),"backend also rejects second pending box");
            tablet.Close();orderingUi.Sync();model.held=null;FocusArt(Spot.SupplyWindow);blockHeldKey=false;ApplyInteraction(true,true,false,.01f);
            ORequire(model.flourStock==flour+1&&!model.commerce.BoxWaiting&&!model.commerce.TryReceiveBox(out _),"actual F receipt adds one flour and repeated receipt is rejected");
            model.flourStock=8;foreach(var ingredient in Ingredients.All)if(ingredient.id!=Ingredient.Potato)model.commerce.TryUnlock(ingredient.id,out _);
            model.shelfStock[Ingredient.Strawberry]=16;model.coldStock[Ingredient.Chocolate]=4;yield return OpenOrderingCheck();
            ORequire(page.Rows.Count==7,"learning makes each corresponding ingredient visible even with zero stock");
            var berryRow=page.Rows.Single(r=>r.IngredientId=="STRAWBERRY");model.shelfStock[Ingredient.Strawberry]=7;orderingUi.Sync();ORequire(berryRow.stockFill.sprite==berryRow.stockOrange&&Mathf.Abs(berryRow.stockFill.fillAmount-.35f)<.001f,"thirty-five percent uses orange at actual stock length");
            model.shelfStock[Ingredient.Strawberry]=10;orderingUi.Sync();ORequire(berryRow.stockFill.sprite==berryRow.stockGreen&&berryRow.stockFill.fillAmount==.5f,"fifty percent uses green at half length");
            model.shelfStock[Ingredient.Strawberry]=6;orderingUi.Sync();ORequire(berryRow.stockFill.sprite==berryRow.stockRed,"below thirty-five percent uses red");
            model.shelfStock[Ingredient.Strawberry]=16;orderingUi.Sync();
            ORequire(page.Cart.MaxQuantity(page.catalog.ingredients.Single(i=>i.id=="FLOUR"),page.Data.Find("FLOUR"))==22,"flour can fill all twenty-two remaining spaces");
            page.Change("STRAWBERRY",4);page.Change("CHOCOLATE",16);orderingUi.Sync();
            ORequire(page.summaryText.text=="合计2种食材"&&page.totalText.text=="200"&&page.Cart.TotalUnits(page.catalog)==20,"canonical strawberry/chocolate example uses two kinds, twenty portions and total two hundred");
            balance=model.balance;ClickCookingHud(page.wallet.Button);yield return new WaitForSecondsRealtime(.3f);
            ORequire(model.balance==balance&&page.hintText.text.Contains("暂未开放"),"wallet plus provides feedback without creating money");
            model.Business.TryCash("fixture-balance",150-model.balance,"核对起始现金",false);orderingUi.Sync();ClickCookingHud(page.confirm.Button);yield return new WaitForSecondsRealtime(.3f);
            ORequire(model.balance==-50&&model.shelfStock[Ingredient.Strawberry]==16&&model.coldStock[Ingredient.Chocolate]==4,"purchase allows debt and does not grant items before receipt");
            var checkpoint=model.CaptureBusiness(PlayerId.OrangeWhite,"Opening");var restored=KitchenModel.RestoreBusiness(checkpoint,settings);
            ORequire(restored.commerce.ReservedOf(SupplySku.Strawberry)==4&&restored.commerce.ReservedOf(SupplySku.Chocolate)==16,"new purchase restores the exact portion reservations");
            bool restoredReceipt=restored.commerce.TryReceiveBox(out var restoreReason);
            ORequire(restoredReceipt&&restored.shelfStock[Ingredient.Strawberry]==20&&restored.coldStock[Ingredient.Chocolate]==20,"restored purchase fills exact capacities once; reason="+restoreReason+" berry="+restored.shelfStock[Ingredient.Strawberry]+" choc="+restored.coldStock[Ingredient.Chocolate]+" held="+restored.held?.kind);
            var legacy=checkpoint.supplies;legacy.quantityVersion=0;legacy.lines=new System.Collections.Generic.List<SupplyLineSnapshot>{new SupplyLineSnapshot{sku=SupplySku.Flour,packs=1}};
            restored.commerce.Restore(legacy);ORequire(restored.commerce.ReservedOf(SupplySku.Flour)==4,"legacy paid box preserves historical four flour portions during one-time migration");
            var bankrupt=new KitchenModel(settings,null,true,true);bankrupt.balance=-295;
            ORequire(bankrupt.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Flour,1)},out _)&&bankrupt.balance==-300&&bankrupt.Business.Bankrupt&&!bankrupt.commerce.BoxWaiting,"minus-three-hundred purchase records debt and enters bankruptcy without a claimable box");
            tablet.Close();orderingUi.Sync();tablet.Open();tabletDesktop.Sync();yield return new WaitForSecondsRealtime(.3f);yield return CaptureBakingTimers("02_平板原生按钮动效.png");
            File.WriteAllText(Path.Combine(EvidenceDirectory,"订货与按钮检查.txt"),"PASS "+orderMotionChecks+" focused checks.");
        }
    }
}
