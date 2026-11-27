using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NiniUI.NewItems
{
    // The hit area and layout stay fixed; only the icon grows and bounces.
    public sealed class NewItemCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public RectTransform iconVisual;
        public Image iconGray, iconColor, background, check;
        public Text title, description;
        public Sprite learnedBackground;
        public Button button;
        public NewItemDefinition Definition {get; private set;}
        public bool Revealed {get; private set;}
        public bool Pending {get; private set;}
        public bool Hovered {get; private set;}
        public float RevealAmount {get; private set;}
        public bool Bouncing {get; private set;}
        NewItemsPage page;
        bool known, revealAnimating;
        float bounceTime;
        const float ClickDuration=.24f, HoverScale=1.06f;

        public void Bind(NewItemsPage owner,NewItemDefinition item,bool learned)
        {
            page=owner;Definition=item;known=learned;Revealed=learned;Pending=false;
            iconColor.sprite=item.icon;iconGray.sprite=item.grayIcon;
            title.text=item.displayName;description.text=item.description;
            RevealAmount=learned?1:0;revealAnimating=false;ApplyVisual();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(()=>{if(Click())MeowKitchen.KitchenAudioUi.PlayAccepted(button,"newitem."+(Definition!=null?Definition.key:"unknown"));});
        }
        public bool Click()
        {
            // 合并 92a909d 的「已学会/待定不可再点」与本地音频反馈需要的 bool 返回值：
            // known 与 Revealed 是同一件事的两个观察面，取并集后仍然只在真正学会前返回 true。
            if(!page || !page.IsOpen || Bouncing || Pending || Revealed || known || Definition==null) return false;
            Bouncing=true;bounceTime=0;
            page.RequestLearn(this);
            return true;
        }
        public void SetPending(bool value) {Pending=value;}
        public void SetKnown(bool value,bool animate)
        {
            Pending=false;
            if(value==known && (Revealed||revealAnimating)) return;
            known=value;
            if(!animate || !value)
            {RevealAmount=value?1:0;Revealed=value;revealAnimating=false;ApplyVisual();}
            else {revealAnimating=true;}
        }
        void Update()
        {
            float dt=Time.unscaledDeltaTime;
            if(Bouncing)
            {
                bounceTime+=dt;float t=Mathf.Clamp01(bounceTime/ClickDuration);
                iconVisual.localScale=Vector3.one*((Hovered?HoverScale:1)+.06f*Mathf.Sin(t*Mathf.PI));
                if(t>=1) Bouncing=false;
            }
            else
            {
                var target=Vector3.one*(Hovered?HoverScale:1);
                iconVisual.localScale=Vector3.Lerp(iconVisual.localScale,target,1-Mathf.Exp(-22*dt));
                if((iconVisual.localScale-target).sqrMagnitude<.000001f) iconVisual.localScale=target;
            }
            // Reveal during the return half of the bounce, and only after the game acknowledges learning.
            if(revealAnimating && (!Bouncing || bounceTime>=ClickDuration*.5f))
            {
                RevealAmount=Mathf.MoveTowards(RevealAmount,1,dt/.12f);
                if(RevealAmount>=1) {Revealed=known;revealAnimating=false;}
                ApplyVisual();
            }
        }
        void ApplyVisual()
        {
            iconGray.enabled=RevealAmount<1;
            iconColor.color=new Color(1,1,1,RevealAmount);
            title.gameObject.SetActive(true);
            description.gameObject.SetActive(true);
            title.color=Color.Lerp(new Color(.52f,.50f,.46f),new Color(.27f,.20f,.15f),RevealAmount);
            description.color=Color.Lerp(new Color(.56f,.54f,.50f),new Color(.39f,.33f,.27f),RevealAmount);
            check.gameObject.SetActive(RevealAmount>0);check.color=new Color(1,1,1,RevealAmount);
            background.sprite=learnedBackground;
        }
        public void OnPointerEnter(PointerEventData _) {Hovered=true;}
        public void OnPointerExit(PointerEventData _) {Hovered=false;}
        void OnDisable() {Hovered=false;Pending=false;Bouncing=false;if(iconVisual)iconVisual.localScale=Vector3.one;}
    }
}
