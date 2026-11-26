using System;
using System.Collections.Generic;
using System.Linq;
using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NiniUI.Reviews
{
    public sealed class ReviewsPage:MonoBehaviour
    {
        public ReviewCatalog catalog;
        public event Action<ReplyRequest> ReplyRequested;
        public event Action PhotosRequested;
        public event Action<ShopPhotoRequest> ShopPhotoRequested;
        public UnityEvent onBack=new UnityEvent();
        public ReviewChannel Channel {get;private set;}=ReviewChannel.DineIn;
        public bool IsOpen {get;private set;}
        public int TotalWaiting=>records.Count(r=>string.IsNullOrEmpty(r.reply));
        public int ChannelWaiting=>records.Count(r=>r.channel==Channel&&string.IsNullOrEmpty(r.reply));
        public IReadOnlyList<ReviewCardView> Cards=>cards;
        public Text waitingText,meanText,feedback,empty;
        public ScrollRect scroll;
        public Image shopPhoto;
        public BasicButtonInteraction dineTab,takeawayTab,back,photoEntry;
        public ReviewChannelSwitch channelSwitch;
        public Text scoreLabel;
        float? displayRating;
        public BasicButtonInteraction photoConfirm,photoCancel;
        public GameObject photoPanel;
        public string ExpandedId {get;private set;}
        public string SelectedPhotoId {get;private set;}
        readonly List<ReviewRecord> records=new List<ReviewRecord>();
        readonly List<ReviewCardView> cards=new List<ReviewCardView>();
        readonly Dictionary<string,string> drafts=new Dictionary<string,string>();
        readonly Dictionary<string,ReplyRequest> pending=new Dictionary<string,ReplyRequest>();
        readonly List<SavedPhoto> photos=new List<SavedPhoto>();
        readonly List<Image> photoSelections=new List<Image>();
        RectTransform root,content,viewport,photoContent;
        Text shopName,photoMessage,photoPrompt;
        Transform labelRoot;
        GameObject hint;
        string photoPending;
        bool built;
        public void Open(ReviewSnapshot snapshot)
        {
            gameObject.SetActive(true);EnsureBuilt();IsOpen=true;Channel=ReviewChannel.DineIn;
            ExpandedId=null;drafts.Clear();pending.Clear();photoPending=null;photoPanel.SetActive(false);
            ApplySnapshot(snapshot);channelSwitch.Show(Channel,true);scroll.verticalNormalizedPosition=1;feedback.text="";
        }
        public void ApplySnapshot(ReviewSnapshot snapshot)
        {
            EnsureBuilt();records.Clear();records.AddRange(ReviewRules.Valid(snapshot.reviews).Select(r=>r.Clone()));
            shopName.text=snapshot.shopName??"";shopPhoto.sprite=snapshot.shopPhoto?snapshot.shopPhoto:catalog.defaultPhoto;
            displayRating=snapshot.shopRating;
            photoPrompt.text="给"+shopName.text+"\n换张照片喵！";photoPrompt.gameObject.SetActive(shopPhoto.sprite==catalog.defaultPhoto);
            ReviewUi.Clear(labelRoot);
            int index=0;foreach(var value in (snapshot.shopLabels??new string[0]).Take(2))
            {
                var image=ReviewUi.Pic("ShopLabel",labelRoot,catalog.button,index++*144,0,136,50);image.type=Image.Type.Sliced;
                ReviewUi.Text(catalog,"Label",image.transform,value,0,0,136,50,22,TextAnchor.MiddleCenter);
                var hover=image.gameObject.AddComponent<BasicHoverDisplay>();image.raycastTarget=true;hover.visualTarget=image.rectTransform;hover.CaptureOriginalScale();
            }
            if(ExpandedId!=null&&!records.Any(r=>r.id==ExpandedId))ExpandedId=null;
            RefreshHeader();RenderList();
        }
        public void SelectChannel(ReviewChannel value)
        {
            if(!IsOpen||value==Channel)return;Channel=value;ExpandedId=null;
            RefreshHeader();RenderList();scroll.StopMovement();scroll.verticalNormalizedPosition=1;
        }
        public void ToggleReply(string id)
        {
            if(pending.Values.Any(r=>r.ReviewId==id))return;
            ExpandedId=ExpandedId==id?null:id;RenderList();
        }
        public void SetDraft(string id,string value){drafts[id]=value;}
        public string Draft(string id)=>drafts.TryGetValue(id,out var value)?value:"";
        public void SendReply(string id)
        {
            if(!IsOpen||!string.IsNullOrEmpty(Input.compositionString)||pending.Values.Any(r=>r.ReviewId==id))return;
            var record=records.Find(r=>r.id==id);if(record==null||!string.IsNullOrEmpty(record.reply))return;
            if(!ReviewRules.ValidateReply(Draft(id),out var text,out var reason)){feedback.text=reason;return;}
            if(ReplyRequested==null){feedback.text="暂时无法保存回复，请稍后重试喵。";return;}
            var request=new ReplyRequest(id,text);pending.Add(request.RequestId,request);RenderList();feedback.text="";
            try{ReplyRequested.Invoke(request);}catch(Exception e){ResolveReply(request.RequestId,false,"回复保存失败，请重试喵。");Debug.LogException(e);}
        }
        public bool ResolveReply(string requestId,bool success,string reason="")
        {
            if(!IsOpen||requestId==null||!pending.TryGetValue(requestId,out var request))return false;
            pending.Remove(requestId);var record=records.Find(r=>r.id==request.ReviewId);
            if(success&&record!=null){record.reply=request.Text;drafts.Remove(record.id);feedback.text="回复保存成功喵。";}
            else feedback.text=string.IsNullOrEmpty(reason)?"回复保存失败，请重试喵。":reason;
            RefreshHeader();RenderList();return true;
        }
        public void Close(){IsOpen=false;pending.Clear();photoPending=null;drafts.Clear();gameObject.SetActive(false);}
        void OnDisable(){IsOpen=false;pending.Clear();photoPending=null;}
        public void Back(){Close();onBack.Invoke();}
        void RefreshHeader()
        {
            waitingText.text="待回复"+ChannelWaiting;
            waitingText.color=ChannelWaiting>0?new Color(.85f,.24f,.16f):ReviewUi.Ink;
            meanText.text=displayRating.HasValue&&!float.IsNaN(displayRating.Value)?Mathf.Clamp(displayRating.Value,-5,5).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture):"暂无评分";
            float width=meanText.preferredWidth;meanText.rectTransform.sizeDelta=new Vector2(width+4,64);
            float nameHeight=ReviewUi.Height(catalog,shopName.text,shopName.rectTransform.rect.width,shopName.fontSize);
            float scoreY=280+Mathf.Max(54,nameHeight)+14;
            shopName.rectTransform.sizeDelta=new Vector2(640,Mathf.Max(54,nameHeight));
            meanText.rectTransform.anchoredPosition=new Vector2(815,-scoreY);
            scoreLabel.rectTransform.anchoredPosition=new Vector2(815+width+16,-scoreY);
            channelSwitch.Show(Channel);
        }
        void RenderList()
        {
            float offset=content.anchoredPosition.y;ReviewUi.Clear(content);cards.Clear();float y=0;
            var list=records.Where(r=>r.channel==Channel).OrderByDescending(r=>r.sequence).ThenByDescending(r=>r.day).ThenByDescending(r=>r.minuteOfDay).ThenBy(r=>r.id,StringComparer.Ordinal).ToList();
            foreach(var record in list)
            {
                var rect=ReviewUi.Node("Review_"+record.id,content,0,y,1050,160);var card=rect.gameObject.AddComponent<ReviewCardView>();
                card.Build(this,record,ExpandedId==record.id,Draft(record.id),pending.Values.Any(r=>r.ReviewId==record.id));cards.Add(card);y+=card.Height+20;
            }
            content.sizeDelta=new Vector2(1050,Mathf.Max(viewport.rect.height,y));empty.gameObject.SetActive(list.Count==0);
            Canvas.ForceUpdateCanvases();content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,content.rect.height-viewport.rect.height));UpdateHint();
        }
        void UpdateHint(){if(hint)hint.SetActive(content.rect.height>viewport.rect.height+1&&scroll.verticalNormalizedPosition>.015f);}
        void EnsureBuilt()
        {
            if(built)return;built=true;root=(RectTransform)transform;
            var blocker=ReviewUi.Pic("InputBlocker",root,null,0,0,1920,1080,true);blocker.color=Color.clear;
            ReviewUi.Pic("Shell",root,catalog.shell,370,81,1185,941);
            ReviewUi.Pic("Title",root,catalog.title,494,131,211,78);
            back=ReviewUi.Button(catalog,root,"Back","",catalog.back,429,134,65,70,Back);
            waitingText=ReviewUi.Text(catalog,"WaitingCount",root,"",1380,151,112,40,20,TextAnchor.MiddleCenter);waitingText.alignByGeometry=true;
            ReviewUi.Pic("ShopInfo",root,catalog.shopCard,429,246,1061,320);
            photoEntry=ReviewUi.Button(catalog,root,"ShopPhotoButton","",catalog.defaultPhoto,440,255,340,288,OpenPhotoPicker);
            shopPhoto=photoEntry.visualTarget.GetComponent<Image>();shopPhoto.preserveAspect=true;
            photoPrompt=ReviewUi.Text(catalog,"PhotoPrompt",photoEntry.visualTarget,"",20,175,300,75,23,TextAnchor.MiddleCenter);
            shopName=ReviewUi.Text(catalog,"ShopName",root,"",815,280,640,102,44,TextAnchor.UpperLeft);
            meanText=ReviewUi.Text(catalog,"ShopMean",root,"",815,375,100,64,48,TextAnchor.MiddleLeft);meanText.color=new Color(.8f,.39f,.15f);
            scoreLabel=ReviewUi.Text(catalog,"ScoreLabel",root,"店铺评分",910,375,210,64,32,TextAnchor.MiddleLeft);
            var switchRoot=ReviewUi.Pic("ChannelSwitch",root,catalog.channelTrack,1189,485,278,46);
            channelSwitch=switchRoot.gameObject.AddComponent<ReviewChannelSwitch>();
            var selected=ReviewUi.Pic("Selection",switchRoot.transform,catalog.channelSelection,0,0,149,46);channelSwitch.selection=selected.rectTransform;
            var left=ReviewUi.Pic("TakeawayHit",switchRoot.transform,null,0,0,139,46,true);left.color=Color.clear;channelSwitch.takeaway=left.gameObject.AddComponent<Button>();channelSwitch.takeaway.transition=Selectable.Transition.None;
            var right=ReviewUi.Pic("DineInHit",switchRoot.transform,null,139,0,139,46,true);right.color=Color.clear;channelSwitch.dineIn=right.gameObject.AddComponent<Button>();channelSwitch.dineIn.transition=Selectable.Transition.None;
            ReviewUi.Text(catalog,"TakeawayCaption",switchRoot.transform,"外卖",0,0,139,46,23,TextAnchor.MiddleCenter);
            ReviewUi.Text(catalog,"DineInCaption",switchRoot.transform,"堂食自取",139,0,139,46,23,TextAnchor.MiddleCenter);channelSwitch.Bind(SelectChannel);
            labelRoot=ReviewUi.Node("ShopLabels",root,1189,415,280,50);
            viewport=ReviewUi.Node("ReviewsViewport",root,438,583,1050,305);viewport.gameObject.AddComponent<RectMask2D>();var surface=viewport.gameObject.AddComponent<Image>();surface.color=Color.clear;
            content=ReviewUi.Node("Content",viewport,0,0,1050,305);
            scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.content=content;scroll.viewport=viewport;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=35;
            scroll.onValueChanged.AddListener(_=>UpdateHint());
            empty=ReviewUi.Text(catalog,"Empty",viewport,"这里还没有客人留言喵，\n第一条夸夸或吐槽，会是谁先送来呢？",70,65,910,155,28,TextAnchor.MiddleCenter);
            // This heading intentionally has no tags or statistics in the current scope.
            ReviewUi.Text(catalog,"SummaryHeading",root,"总结词条",456,904,180,36,22,TextAnchor.MiddleLeft);
            hint=ReviewUi.Node("More",root,1175,902,290,55).gameObject;
            ReviewUi.Text(catalog,"Hint",hint.transform,"向下滑动查看更多更早评论",0,0,230,40,18,TextAnchor.MiddleRight);ReviewUi.Pic("Arrow",hint.transform,catalog.down,242,0,40,48);
            feedback=ReviewUi.Text(catalog,"Feedback",root,"",450,950,1030,34,20,TextAnchor.MiddleCenter);
            BuildPhotoPicker();
        }
        void BuildPhotoPicker()
        {
            var blocker=ReviewUi.Pic("PhotoPicker",root,null,0,0,1920,1080,true);blocker.color=new Color(0,0,0,.4f);photoPanel=blocker.gameObject;
            var panel=ReviewUi.Pic("Panel",blocker.transform,catalog.reviewCard,420,230,1080,670,true);panel.type=Image.Type.Sliced;
            ReviewUi.Text(catalog,"Heading",panel.transform,"选择一张已保存的店铺照片",35,25,1010,55,32,TextAnchor.MiddleCenter);
            var v=ReviewUi.Node("Viewport",panel.transform,40,100,1000,430);v.gameObject.AddComponent<RectMask2D>();var image=v.gameObject.AddComponent<Image>();image.color=Color.clear;
            photoContent=ReviewUi.Node("Content",v,0,0,1000,430);var s=v.gameObject.AddComponent<ScrollRect>();s.viewport=v;s.content=photoContent;s.horizontal=false;s.movementType=ScrollRect.MovementType.Clamped;s.scrollSensitivity=35;
            photoMessage=ReviewUi.Text(catalog,"Message",panel.transform,"",40,535,1000,40,22,TextAnchor.MiddleCenter);
            photoConfirm=ReviewUi.Button(catalog,panel.transform,"ConfirmPhoto","确认",catalog.button,600,592,170,50,ConfirmPhoto);
            photoCancel=ReviewUi.Button(catalog,panel.transform,"CancelPhoto","取消",catalog.button,795,592,170,50,()=>photoPanel.SetActive(false));
            photoPanel.SetActive(false);
        }
        public void OpenPhotoPicker()
        {
            if(!IsOpen)return;SelectedPhotoId=null;photos.Clear();ReviewUi.Clear(photoContent);photoSelections.Clear();photoPending=null;
            photoPanel.SetActive(true);photoConfirm.Button.interactable=false;photoCancel.Button.interactable=true;photoMessage.text="正在读取已保存照片…";
            if(PhotosRequested==null)ShowPhotos(new SavedPhoto[0]);else PhotosRequested.Invoke();
        }
        public void ShowPhotos(IEnumerable<SavedPhoto> source)
        {
            if(!IsOpen||!photoPanel.activeSelf)return;
            photos.Clear();photos.AddRange((source??new SavedPhoto[0]).Where(p=>p!=null&&!string.IsNullOrEmpty(p.id)).GroupBy(p=>p.id).Select(g=>g.First()));
            SelectedPhotoId=null;photoConfirm.Button.interactable=false;
            ReviewUi.Clear(photoContent);photoSelections.Clear();int index=0;
            foreach(var photo in photos)
            {
                int i=index++;float x=(i%3)*330,y=(i/3)*200;
                var option=ReviewUi.Button(catalog,photoContent,"Photo_"+photo.id,"",catalog.reviewCard,x,y,310,185,()=>SelectPhoto(photo.id));
                var frame=option.visualTarget.GetComponent<Image>();photoSelections.Add(frame);
                var pic=ReviewUi.Pic("Thumbnail",option.visualTarget,photo.preview,15,12,280,130);pic.preserveAspect=true;pic.rectTransform.pivot=new Vector2(.5f,.5f);pic.rectTransform.anchoredPosition+=new Vector2(140,-65);
                ReviewUi.Text(catalog,"Label",option.visualTarget,photo.available&&photo.preview?photo.label:"照片已不可用",12,145,286,30,20,TextAnchor.MiddleCenter);
                option.Button.interactable=photo.available&&photo.preview;
            }
            photoContent.sizeDelta=new Vector2(1000,Mathf.Max(430,Mathf.CeilToInt(photos.Count/3f)*200));
            photoContent.anchoredPosition=Vector2.zero;photoMessage.text=photos.Count==0?"还没有保存成功的照片，先去拍一张喵！":"请选择照片后确认，原照片会保留。";
        }
        public void SelectPhoto(string id)
        {
            var photo=photos.Find(p=>p.id==id);if(photoPending!=null||photo==null||!photo.available||!photo.preview)return;
            SelectedPhotoId=id;for(int i=0;i<photos.Count;i++)photoSelections[i].color=photos[i].id==id?new Color(1,.85f,.56f):Color.white;
            photoConfirm.Button.interactable=true;
        }
        public void ConfirmPhoto()
        {
            if(!IsOpen||photoPending!=null||SelectedPhotoId==null||ShopPhotoRequested==null)return;
            var photo=photos.Find(p=>p.id==SelectedPhotoId);if(photo==null||!photo.available||!photo.preview){photoMessage.text="照片已不可用，请重新选择。";return;}
            var request=new ShopPhotoRequest(SelectedPhotoId);photoPending=request.RequestId;photoConfirm.Button.interactable=false;photoCancel.Button.interactable=false;
            try{ShopPhotoRequested.Invoke(request);}catch(Exception e){ResolvePhoto(request.RequestId,false,null,"店照保存失败，请重试喵。");Debug.LogException(e);}
        }
        public bool ResolvePhoto(string requestId,bool success,Sprite savedCopy,string reason="")
        {
            if(!IsOpen||photoPending!=requestId||requestId==null)return false;photoPending=null;
            if(success&&savedCopy){shopPhoto.sprite=savedCopy;photoPrompt.gameObject.SetActive(savedCopy==catalog.defaultPhoto);photoPanel.SetActive(false);feedback.text="店照已更新喵。";}
            else{photoMessage.text=string.IsNullOrEmpty(reason)?"照片不可用或保存失败，现有店照已保留。":reason;photoCancel.Button.interactable=true;photoConfirm.Button.interactable=SelectedPhotoId!=null;}
            return true;
        }
    }
}
