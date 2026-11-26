using System;
using System.Collections;
using System.IO;
using System.Linq;
using NiniUI.BasicMotion;
using NiniUI.Reviews;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        int mailboxChecks;
        void MailRequire(bool ok,string message){KitchenChecks.Require(ok,message);mailboxChecks++;Debug.Log("MAILBOX_UI_CHECK "+message);}
        IEnumerator MailClick(BasicButtonInteraction control)
        {
            // A user click occurs after the newly opened page has completed its frame.
            yield return null;
            reviewsUi.Sync();
            var view=reviewsUi.Page;
            if(control.transform.IsChildOf(view.scroll.content))
            {
                Canvas.ForceUpdateCanvases();var viewport=view.scroll.viewport;
                Vector3 point=viewport.InverseTransformPoint(((RectTransform)control.transform).TransformPoint(((RectTransform)control.transform).rect.center));
                float delta=point.y<viewport.rect.yMin+35?viewport.rect.yMin+35-point.y:point.y>viewport.rect.yMax-35?viewport.rect.yMax-35-point.y:0;
                var content=view.scroll.content;content.anchoredPosition=new Vector2(0,Mathf.Clamp(content.anchoredPosition.y+delta,0,Mathf.Max(0,content.rect.height-viewport.rect.height)));
            }
            ClickCookingHud(control.Button);yield return new WaitForSecondsRealtime(.28f);
        }
        BusinessCheckpoint MailFixture()
        {
            var fixture=new KitchenModel(null,null,true,true);fixture.shop.shopName="喵喵喵喵喵喵喵喵喵喵";fixture.shop.ownerName="信箱核对";fixture.TryOpenDay();
            int receipts=0;
            for(int i=0;i<Orders.All.Length;i++)
            {
                var order=Orders.All[i];var cakes=order.cakes.Select(recipe=>{var cake=new Item(Kind.FoldedCake);cake.contents.AddRange(recipe);return cake;}).ToArray();
                if(i==1){cakes[0].contents.Clear();cakes[0].contents.Add(Ingredient.Cream);}if(i==2)cakes[0].burnt=true;
                var plate=new Item(Kind.Plate);plate.cakes.AddRange(cakes);float waiting=i==1?order.waitSeconds+1:0;
                var payment=fixture.Business.Settle(order,cakes,waiting);fixture.Business.Collect(payment.id,payment.actual);receipts+=payment.actual;
                fixture.reviews.CurrentMinute=i+1;fixture.reviews.Add(fixture.reviews.Build(order,fixture.Evaluate(order,plate,waiting),plate,i+1,fixture.BuildReview(order,fixture.Evaluate(order,plate,waiting))));
            }
            fixture.book.index=fixture.book.orders.Length;fixture.Business.TryCloseDay(true,receipts,0,0,fixture.InventoryAssetValue());
            var save=fixture.CaptureBusiness(PlayerId.OrangeWhite,"Closing");save.receipts=receipts;save.openingDone=save.introPracticeRead=true;return save;
        }
        IEnumerator OpenMailboxForCheck()
        {
            tablet.Open();RefreshCursor();yield return new WaitForSecondsRealtime(.12f);ClickTabletControl(1);yield return new WaitForSecondsRealtime(.4f);
            MailRequire(reviewsUi.IsVisible&&tablet.Current==TabletApp.Reviews,"real tablet inbox entry opens the delivered page");
        }
        IEnumerator CheckReviewsUi()
        {
            yield return new WaitForSecondsRealtime(.6f);
            MailRequire(reviewsUi&&!reviewsUi.IsVisible,"mailbox stays absent behind title and cat selection");
            openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.6f);
            fishOpening.Page.PlayerName.text="信箱核对";fishOpening.Page.ShopName.text="信箱小店";fishOpening.Page.Confirm.onClick.Invoke();yield return new WaitForSecondsRealtime(1.5f);
            firstDay.TryConfirmNames("信箱核对","信箱小店",out _);firstDay.ObserveMovement(.6f,20);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(ArtistTutorialBridge).GetField("openingDone",flags).SetValue(artistTutorial,true);typeof(ArtistTutorialBridge).GetField("introPracticeRead",flags).SetValue(artistTutorial,true);TutorialSkipConfirmed();
            yield return OpenMailboxForCheck();var page=reviewsUi.Page;
            MailRequire(model.shop.shopName=="信箱小店"&&page.GetComponentsInChildren<Text>(true).Single(t=>t.name=="ShopName").text=="信箱小店","actual selected shop name reaches mailbox without an appended suffix");
            MailRequire(page.Cards.Count==0&&page.meanText.text=="暂无评分"&&page.waitingText.text=="待回复0","new shop has no fabricated reviews or score");
            MailRequire(!tabletView.Frame.Find(TabletLayout.TabletUi.ReviewsPage)&&!tabletView.Frame.gameObject.activeInHierarchy&&Paused&&!artistTutorial.Adapter.page.gameObject.activeInHierarchy,"old review object is removed and tablet pause owns the page");
            ClickCookingHud(page.channelSwitch.takeaway);yield return new WaitForSecondsRealtime(.2f);
            MailRequire(page.Channel==ReviewChannel.Takeaway&&page.Cards.Count==0&&page.empty.gameObject.activeSelf,"takeaway begins as an actual empty channel");
            yield return MailClick(page.photoEntry);MailRequire(page.photoPanel.activeSelf&&!page.photoConfirm.Button.interactable,"empty real album cannot confirm a fabricated shop photo");yield return MailClick(page.photoCancel);
            tablet.Close();reviewsUi.Sync();
            var fixture=MailFixture();ApplyRestoredBusiness(KitchenModel.RestoreBusiness(fixture,settings),fixture);MailRequire(SaveBusinessCheckpoint("Closing"),"isolated completed-day fixture writes to test checkpoint");
            int balance=model.balance;string affection=model.Business.data.affection;
            yield return OpenMailboxForCheck();
            MailRequire(page.Channel==ReviewChannel.DineIn&&page.Cards.Count==3&&page.ChannelWaiting==3&&page.TotalWaiting==3,"all three saved customer reviews start waiting for reply");
            MailRequire(page.meanText.text=="3.3"&&page.Cards[0].Record.customerName=="米吃饱"&&page.Cards[0].Record.minuteOfDay==3,"host supplies cross-channel mean and immutable game-time ordering");
            var name=page.GetComponentsInChildren<Text>(true).Single(t=>t.name=="ShopName");
            MailRequire(name.text==fixture.shop.shopName&&name.fontSize==44&&!name.text.Contains("的蛋烘糕店"),"ten-character actual shop name is passed without a suffix at delivered size: actual="+name.text+" expected="+fixture.shop.shopName+" size="+name.fontSize);
            MailRequire(page.Cards.All(c=>c.Record.avatar&&c.Record.photo==null)&&page.Cards.Any(c=>c.Record.burnt),"stable customer IDs resolve correct avatars and missing truthful result images remain text-only");
            MailRequire(page.GetComponentsInChildren<Text>(true).Count(t=>t.text=="总结词条")==1&&!page.GetComponentsInChildren<Text>(true).Any(t=>t.text.StartsWith("正常 ·")),"current package retains summary heading without synthetic statistics");
            MailRequire(page.waitingText.color.r>page.waitingText.color.g*2,"positive waiting count uses delivered red badge");
            page.scroll.verticalNormalizedPosition=0;yield return null;MailRequire(model.reviews.WaitingReplyCount==3,"reading and scrolling never clear pending replies");page.scroll.verticalNormalizedPosition=1;
            yield return CaptureMailboxCanvas("01_三条评价_店名与待回复.png");
            string first=page.Cards[0].Record.id;yield return MailClick(page.Cards[0].replyButton);
            MailRequire(page.Cards.First(c=>c.Record.id==first).input!=null,"reply editor expands beneath its own review");
            var card=page.Cards.First(c=>c.Record.id==first);card.input.text="谢谢支持，\n下次也欢迎来喵！";
            var originalStore=businessSaves;string blocked=Path.Combine(EvidenceDirectory,"blocked-path");File.WriteAllText(blocked,"occupied");businessSaves=new BusinessSaveStore(blocked);
            yield return MailClick(card.send);
            MailRequire(model.reviews.WaitingReplyCount==3&&page.Draft(first).Contains("谢谢")&&page.ChannelWaiting==3&&!BusinessSaveBlocked,"failed disk save preserves draft, waiting state and business state");
            businessSaves=originalStore;
            yield return MailClick(page.Cards.First(c=>c.Record.id==first).send);
            var saved=model.reviews.Find(first);string request=saved.replyRequestId;
            MailRequire(saved.Replied&&saved.replyText.Contains("\n")&&page.ChannelWaiting==2&&model.reviews.WaitingReplyCount==2,"only successful durable reply decrements actual waiting count");
            MailRequire(new MailboxSaveStore(businessSaves.SlotDirectory,model.Business.data.runId).TryRead(out var persisted,out _)&&persisted.replies.Any(r=>r.reviewId==first&&r.requestId==request&&r.restoreEligible),"reply and receipt are present in validated disk state before UI reports success");
            int commits=persisted.commits.Count;
            MailRequire(SubmitMailboxReply(request,first,saved.replyText,out _)&&!SubmitMailboxReply(request,first,"改变内容",out _)&&!SubmitMailboxReply("new-request",first,"再次回复",out _),"duplicate receipt is idempotent and cannot overwrite a saved reply");
            MailRequire(model.balance==balance&&model.Business.data.affection==affection&&model.reviews.AverageStarsText=="3.3","reply leaves cash, affection, original scores and mean unchanged");
            MailRequire(page.Cards.First(c=>c.Record.id==first).GetComponentsInChildren<Text>().Any(t=>t.name=="SavedReply"&&t.text.Contains("谢谢")),"saved reply appears beneath original immutable review");
            yield return CaptureMailboxCanvas("02_回复成功_保留原评价.png");
            string second=page.Cards.First(c=>c.Record.id!=first).Record.id;yield return MailClick(page.Cards.First(c=>c.Record.id==second).replyButton);page.Cards.First(c=>c.Record.id==second).input.text="暂存草稿";
            yield return MailClick(page.Cards.First(c=>c.Record.id==second).cancel);page.ToggleReply(second);
            MailRequire(page.Cards.First(c=>c.Record.id==second).input.text=="暂存草稿","cancel preserves draft inside the same open page");
            tablet.Close();reviewsUi.Sync();MailRequire(!page.ResolveReply(request,true),"closed page ignores old UI receipts");
            yield return OpenMailboxForCheck();page.ToggleReply(second);MailRequire(page.Cards.First(c=>c.Record.id==second).input.text=="","closing the entire page clears unsent draft");
            tablet.Close();reviewsUi.Sync();MailRequire(TryContinueBusiness(out _)&&model.reviews.Find(first).Replied&&model.balance==balance,"continuing completed checkpoint overlays saved reply without rolling cash forward");
            yield return OpenMailboxForCheck();
            var takeaway=new ReviewEntry("takeaway-fixture","takeaway-order","Customer01","周一困",5,"外卖接口测试留言",null,false,false,false,0,4,new[]{new[]{Ingredient.Potato}},false){businessDay=1,minuteOfDay=4,channel=ReviewSourceChannel.Takeaway};model.reviews.Add(takeaway);yield return null;
            ClickCookingHud(page.channelSwitch.takeaway);yield return new WaitForSecondsRealtime(.25f);
            MailRequire(page.Cards.Count==1&&page.Cards[0].Record.id==takeaway.reviewId&&page.ChannelWaiting==1&&model.reviews.WaitingReplyCount==3&&page.scroll.content.anchoredPosition.y==0,"channel switch filters real records and resets scroll; global count covers both channels");
            MailRequire(page.meanText.text==model.reviews.AverageStarsText,"channel selection cannot change the global latest-twenty shop mean");
            ClickCookingHud(page.channelSwitch.dineIn);yield return new WaitForSecondsRealtime(.2f);
            tablet.Close();reviewsUi.Sync();tablet.Open();tabletPhotos.OpenCamera();tabletPhotos.TakePhoto();
            while(tabletPhotos.Busy)yield return null;
            string source=tabletPhotos.LastSavedPath;MailRequire(source!=null&&File.Exists(source)&&source.StartsWith(EvidenceDirectory,StringComparison.OrdinalIgnoreCase),"test album consumes an actual game-camera photo in isolated test storage");tabletPhotos.Close();
            File.WriteAllBytes(Path.Combine(tabletPhotos.PhotoDirectory,"broken.jpg"),new byte[]{0,1,2});
            tablet.OpenApp(TabletApp.Reviews);reviewsUi.Sync();yield return MailClick(page.photoEntry);
            var invalid=page.photoPanel.GetComponentsInChildren<BasicButtonInteraction>(true).Single(c=>c.name=="Photo_broken.jpg");
            MailRequire(!invalid.Button.interactable,"corrupt saved photo is visible as unavailable and cannot be selected");page.SelectPhoto("broken.jpg");MailRequire(page.SelectedPhotoId==null,"bad photo cannot replace existing cover");
            string photoId=Path.GetFileName(source);var option=page.photoPanel.GetComponentsInChildren<BasicButtonInteraction>(true).Single(c=>c.name=="Photo_"+photoId);yield return MailClick(option);
            var oldPhoto=page.shopPhoto.sprite;businessSaves=new BusinessSaveStore(blocked);yield return MailClick(page.photoConfirm);
            MailRequire(page.photoPanel.activeSelf&&page.shopPhoto.sprite==oldPhoto&&model.shop.coverKey==ShopProfile.DefaultCoverKey,"failed shop-cover save keeps the old image and selected photo for retry");businessSaves=originalStore;
            yield return MailClick(page.photoConfirm);string cover=model.shop.coverKey;string owned=Path.Combine(businessSaves.SlotDirectory,cover);
            MailRequire(!page.photoPanel.activeSelf&&!Path.IsPathRooted(cover)&&File.Exists(owned)&&File.Exists(source)&&File.ReadAllBytes(owned).SequenceEqual(File.ReadAllBytes(source)),"successful cover transaction owns a copied file and preserves the original camera photo");
            tablet.Close();reviewsUi.Sync();MailRequire(TryContinueBusiness(out _)&&model.shop.coverKey==cover,"cover relative path restores with the same business profile");
            tablet.OpenApp(TabletApp.Reviews);reviewsUi.Sync();MailRequire(page.shopPhoto.sprite!=page.catalog.defaultPhoto&&page.Cards.Count==3,"restored cover displays and uncheckpointed synthetic channel record does not reappear");
            File.Delete(source);MailRequire(File.Exists(owned),"removing original camera photo cannot remove saved owned shop cover");
            foreach(var entry in model.reviews.Entries.Where(r=>!r.Replied).ToArray()){page.SetDraft(entry.reviewId,"谢谢留言喵！");page.SendReply(entry.reviewId);}
            yield return null;MailRequire(page.waitingText.text=="待回复0"&&page.waitingText.color==ReviewUi.Ink&&model.reviews.WaitingReplyCount==0,"all saved replies restore dark waiting-zero badge without a read state");
            yield return MailClick(page.back);MailRequire(tablet.Current==TabletApp.Desktop&&tabletDesktop.page.gameObject.activeInHierarchy&&!tabletDesktop.page.unreadBadge.gameObject.activeSelf,"mailbox back returns to desktop and final saved reply clears the global badge");
            tablet.Close();reviewsUi.Sync();MailRequire(TryStartNextDay(),"existing next-day transition remains available after mailbox-only transactions");
            var unfinished=new ReviewEntry("unfinished-day-two","new-day-order","Customer01","周一困",5,"未完成营业日的新评价",null,false,false,false,0,4,new[]{new[]{Ingredient.Potato}},false){businessDay=2};model.reviews.Add(unfinished);
            MailRequire(SubmitMailboxReply("midday-reply",unfinished.reviewId,"已写入的当日回复",out _),"working-day reply has a durable receipt without replacing completed-day recovery point");
            MailRequire(businessSaves.TryRead(out var recovery,out _)&&recovery.day==1&&recovery.phase=="Closing"&&!recovery.reviews.Any(r=>r.reviewId==unfinished.reviewId),"mailbox persistence cannot promote unfinished orders or cash into the game checkpoint");
            MailRequire(TryContinueBusiness(out _)&&model.BusinessDay==1&&model.reviews.Find(unfinished.reviewId)==null&&model.reviews.WaitingReplyCount==0,"day rollback retains old-review replies and never resurrects a new uncompleted-day review");
            File.Delete(owned);tablet.OpenApp(TabletApp.Reviews);reviewsUi.Sync();MailRequire(page.shopPhoto.sprite==page.catalog.defaultPhoto,"missing owned cover falls back to supplied default art");
            yield return CaptureMailboxCanvas("03_已回复与缺图回退.png");
            tablet.Close();reviewsUi.Sync();tablet.Open();yield return new WaitForSecondsRealtime(.1f);ClickTabletControl(4);yield return new WaitForSecondsRealtime(.4f);
            MailRequire(rankingsUi.IsVisible&&!reviewsUi.IsVisible,"mailbox return does not block the adjacent competition entry");tablet.Close();rankingsUi.Sync();
            System.IO.File.WriteAllText(Path.Combine(EvidenceDirectory,"小喵信箱接入检查.txt"),"PASS "+mailboxChecks+" focused mailbox UI, persisted replies, game metadata, camera album, cover copy/recovery and direct navigation checks.");
        }
        IEnumerator CaptureMailboxCanvas(string file)
        {
            yield return null;var canvas=reviewsUi.Page.GetComponentInParent<Canvas>();var mode=canvas.renderMode;var old=canvas.worldCamera;float distance=canvas.planeDistance;
            var cameraObject=new GameObject("信箱画面检查相机");var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.white;camera.nearClipPlane=.1f;camera.farClipPlane=10;
            var target=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);var prior=RenderTexture.active;Texture2D image=null;
            var children=canvas.GetComponentsInChildren<Transform>(true);var layers=children.Select(t=>t.gameObject.layer).ToArray();
            try
            {
                foreach(var child in children)child.gameObject.layer=5;camera.cullingMask=1<<5;camera.targetTexture=target;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();reviewsUi.Sync();Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                image=new Texture2D(1440,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();
                int ink=image.GetPixels32().Count(p=>p.r<200&&p.g<180&&p.b<160);if(ink<1000||ink>1440*900/2)throw new Exception("Mailbox render empty or black");
                File.WriteAllBytes(Path.Combine(EvidenceDirectory,file),image.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode=mode;canvas.worldCamera=old;canvas.planeDistance=distance;for(int i=0;i<children.Length;i++)if(children[i])children[i].gameObject.layer=layers[i];
                RenderTexture.active=prior;camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);Destroy(cameraObject);Canvas.ForceUpdateCanvases();reviewsUi.Sync();
            }
        }
    }
}
