using NiniUI.BasicMotion;
using NiniUI.Cookbook;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    // Host bridge only. The delivered artist page owns all book layout and visual motion.
    public sealed class CookbookView : MonoBehaviour
    {
        CookbookPage page;
        KitchenGame game;
        RectTransform canvas;
        Font font;
        Button entry;
        string signature;
        internal CookbookPage ArtistPage => page;
        internal Transform EntryTarget => entry ? entry.transform : null;

        internal void Bind(KitchenGame owner, RectTransform parent, Font chineseFont)
        {
            game=owner;canvas=parent;font=chineseFont;page=GetComponent<CookbookPage>();
            page.onCloseRequested.AddListener(RequestClose);
            page.onPlateRequested.AddListener(RequestPlate);
            page.onUiClickRequested.AddListener(PageSound);
            page.SetVisible(false);
        }
        void RequestClose(){if(game.CookbookOpen)game.TryToggleCookbook();}
        void RequestPlate(CookbookRequest request){game.TrySelectCookbookLine(request);}
        void PageSound(){KitchenAudioUi.Play("cookbook.page");}
        void OnDestroy()
        {
            if(page){page.onCloseRequested.RemoveListener(RequestClose);page.onPlateRequested.RemoveListener(RequestPlate);page.onUiClickRequested.RemoveListener(PageSound);}
            if(entry)Destroy(entry.gameObject);
        }
        internal void InstallEntry(RectTransform parent,RectTransform photo=null)
        {
            var rect=Node(parent,"Cookbook entry");
            if(photo){rect.anchorMin=photo.anchorMin;rect.anchorMax=photo.anchorMax;rect.pivot=photo.pivot;rect.sizeDelta=photo.sizeDelta;rect.anchoredPosition=photo.anchoredPosition-Vector2.up*(photo.rect.height+10);}
            else{rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one;rect.sizeDelta=new Vector2(66,66);rect.anchoredPosition=new Vector2(-28,-168);}
            var icon=rect.gameObject.AddComponent<Image>();icon.sprite=Resources.Load<Sprite>("UI/CookbookEntryArt");icon.preserveAspect=true;icon.raycastTarget=true;
            entry=rect.gameObject.AddComponent<Button>();entry.transition=Selectable.Transition.None;entry.navigation=new Navigation{mode=Navigation.Mode.None};
            var text=Node(rect,"菜谱文字 · 留白居中").gameObject.AddComponent<Text>();
            var label=text.rectTransform;label.anchorMin=label.anchorMax=new Vector2(.5f,.25f);label.pivot=Vector2.one*.5f;label.anchoredPosition=Vector2.zero;label.sizeDelta=new Vector2(rect.sizeDelta.x*.70f,rect.sizeDelta.y*.24f);
            text.font=font;text.fontSize=Mathf.RoundToInt(Mathf.Min(rect.sizeDelta.x,rect.sizeDelta.y)*.21f);text.text="菜谱";text.alignment=TextAnchor.MiddleCenter;text.color=new Color(.27f,.16f,.11f);text.raycastTarget=false;text.horizontalOverflow=HorizontalWrapMode.Overflow;text.verticalOverflow=VerticalWrapMode.Overflow;
            var motion=PageButtonMotion.Bind(entry,()=>{if(!game.CookbookOpen&&game.TryToggleCookbook())KitchenAudioUi.PlayAccepted(entry,"cookbook-open");});motion.activateImmediately=true;
            SetEntryAvailable(false);
        }
        internal void SetEntryAvailable(bool available){if(entry&&entry.gameObject.activeSelf!=available)entry.gameObject.SetActive(available);}
        internal void SetOpen(bool open)
        {
            if(open){page.SetPresentationScale(Mathf.Min(canvas.rect.width/1920f,canvas.rect.height/1080f));if(!page.Visible)transform.SetAsLastSibling();}
            if(page.Visible!=open)page.SetVisible(open);
        }
        internal void Present(CookbookSnapshot snapshot)
        {
            string current=snapshot==null?"empty":JsonUtility.ToJson(snapshot);
            if(signature==current)return;signature=current;page.ApplySnapshot(snapshot);
        }
        static RectTransform Node(Transform parent,string name){var go=new GameObject(name,typeof(RectTransform)){layer=parent.gameObject.layer};var rect=(RectTransform)go.transform;rect.SetParent(parent,false);return rect;}
    }
}
