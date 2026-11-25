using System;
using System.Linq;
using NiniUI.Reviews;
using UnityEngine;
using UnityEngine.UI;
using MailboxViewSnapshot=NiniUI.Reviews.ReviewSnapshot;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        internal ReviewsKitchenBridge reviewsUi;
        internal void InstallReviewsUi(Canvas canvas,TabletView programs)
        {
            var prefab=Resources.Load<GameObject>("UI/ReviewsPage");if(!prefab||model.Business==null)return;
            var controller=new GameObject("小喵信箱接入");controller.transform.SetParent(transform,false);controller.SetActive(false);
            var screen=new GameObject("小喵信箱整页",typeof(RectTransform),typeof(Image));var full=(RectTransform)screen.transform;
            full.SetParent(canvas.transform,false);full.anchorMin=Vector2.zero;full.anchorMax=Vector2.one;full.offsetMin=full.offsetMax=Vector2.zero;
            screen.GetComponent<Image>().color=Color.clear;
            var instance=Instantiate(prefab,full,false);instance.name="妮妮小喵信箱";instance.SetActive(false);screen.SetActive(false);
            reviewsUi=controller.AddComponent<ReviewsKitchenBridge>();reviewsUi.Bind(this,programs,canvas,full,instance.GetComponent<ReviewsPage>());
            var old=programs.Frame.Find(TabletLayout.TabletUi.ReviewsPage);if(old){old.gameObject.SetActive(false);Destroy(old.gameObject);}
            controller.SetActive(true);
        }
    }
    [DefaultExecutionOrder(2100)]
    internal sealed class ReviewsKitchenBridge:MonoBehaviour
    {
        KitchenGame game;TabletView programs;Canvas canvas;RectTransform screen;MailboxPhotoStore photos;
        ReviewStore store;int version=-1;string shop,coverKey;
        internal ReviewsPage Page {get;private set;}
        internal bool IsVisible=>Page&&Page.IsOpen&&screen.gameObject.activeInHierarchy;
        internal void Bind(KitchenGame owner,TabletView existing,Canvas host,RectTransform full,ReviewsPage page)
        {
            game=owner;programs=existing;canvas=host;screen=full;Page=page;
            Page.onBack.AddListener(Back);Page.ReplyRequested+=Reply;Page.PhotosRequested+=ListPhotos;Page.ShopPhotoRequested+=ChangePhoto;
        }
        void EnsurePhotos(){if(photos==null&&game.businessSaves!=null&&game.tabletPhotos!=null)photos=new MailboxPhotoStore(()=>game.businessSaves.SlotDirectory,game.tabletPhotos.PhotoDirectory);}
        internal static string CustomerKey(string id)
        {
            if(!string.IsNullOrEmpty(id)&&id.StartsWith("Customer",StringComparison.Ordinal))return "CAT-"+id.Substring("Customer".Length);
            return id;
        }
        MailboxViewSnapshot Snapshot()
        {
            EnsurePhotos();var snapshot=new MailboxViewSnapshot{shopName=game.model.shop.shopName,shopPhoto=photos?.Cover(game.model.shop.coverKey)};
            if(game.model.reviews.Count>0)snapshot.shopRating=(float)Math.Round(game.model.reviews.AverageStars,1,MidpointRounding.AwayFromZero);
            foreach(var entry in game.model.reviews.Entries)
            {
                string key=CustomerKey(entry.customerId);var profile=Page.catalog.Find(key);
                snapshot.reviews.Add(new ReviewRecord{id=entry.reviewId,orderId=entry.businessDay+":"+entry.orderId,customerId=key,customerName=entry.customerName,day=entry.businessDay,minuteOfDay=entry.minuteOfDay,sequence=entry.deliveredSequence,channel=entry.channel==ReviewSourceChannel.Takeaway?ReviewChannel.Takeaway:ReviewChannel.DineIn,wrong=entry.wrong,wait=entry.late,burnt=entry.burnt,score=entry.stars,text=entry.comment,reply=entry.replyText,avatar=profile?.avatar,photo=null});
            }
            return snapshot;
        }
        void Back()
        {
            if(game.CurrentDayPhase==DayPhase.EndOptions)game.DismissBusinessSummary();
            game.tablet.Back();game.RefreshCursor();Sync();programs.Refresh(true);game.tabletDesktop?.Sync();
        }
        void Reply(ReplyRequest request)
        {
            bool success=game.SubmitMailboxReply(request.RequestId,request.ReviewId,request.Text,out var reason);
            Page.ResolveReply(request.RequestId,success,reason);game.tabletDesktop?.Sync();
        }
        void ListPhotos()
        {
            EnsurePhotos();try{Page.ShowPhotos(photos?.ListPhotos());}catch{Page.ShowPhotos(new SavedPhoto[0]);Page.feedback.text="相册暂时无法读取，请稍后重试喵。";}
        }
        void ChangePhoto(ShopPhotoRequest request)
        {
            EnsurePhotos();
            if(photos==null){Page.ResolvePhoto(request.RequestId,false,null,"相册暂时无法读取。");return;}
            if(!photos.PrepareCover(request.PhotoId,game.model.Business.data.runId,out var relative,out var sprite,out var reason)){Page.ResolvePhoto(request.RequestId,false,null,reason);return;}
            if(!game.CommitMailboxCover(request.RequestId,relative,out reason)){photos.Discard(relative,sprite);Page.ResolvePhoto(request.RequestId,false,null,reason);return;}
            photos.AcceptCover(relative,sprite);Page.ResolvePhoto(request.RequestId,true,sprite);coverKey=relative;
        }
        void LateUpdate()=>Sync();
        internal void CloseForReset(){if(Page)Page.Close();if(screen)screen.gameObject.SetActive(false);photos?.Dispose();photos=null;store=null;version=-1;}
        internal void Sync()
        {
            bool show=game&&game.started&&game.model.Business!=null&&!game.IsBankrupt&&!game.BusinessSaveBlocked&&!game.menuOpen&&game.tablet.IsOpen&&game.tablet.Current==TabletApp.Reviews;
            if(!show){if(Page.IsOpen||screen.gameObject.activeSelf){Page.Close();screen.gameObject.SetActive(false);photos?.ReleaseOptions();}return;}
            if(!Page.IsOpen){screen.gameObject.SetActive(true);Page.Open(Snapshot());store=game.model.reviews;version=store.Version;shop=game.model.shop.shopName;coverKey=game.model.shop.coverKey;}
            else if(store!=game.model.reviews||version!=store.Version||shop!=game.model.shop.shopName||coverKey!=game.model.shop.coverKey)
            {Page.ApplySnapshot(Snapshot());store=game.model.reviews;version=store.Version;shop=game.model.shop.shopName;coverKey=game.model.shop.coverKey;}
            var size=((RectTransform)canvas.transform).rect.size;Page.transform.localScale=Vector3.one*Mathf.Min(size.x/1920,size.y/1080);
            if(Page.Cards.Any(c=>c.Record.day==1))game.artistTutorial?.NotifyFirstReviewDisplayed();
            screen.SetAsLastSibling();if(programs.Frame)programs.Frame.gameObject.SetActive(false);
            var scrim=programs.transform.Find(TabletLayout.TabletUi.Scrim);if(scrim)scrim.gameObject.SetActive(false);
        }
        void OnDisable(){if(Page)Page.Close();if(screen)screen.gameObject.SetActive(false);}
        void OnDestroy(){photos?.Dispose();}
    }
}
