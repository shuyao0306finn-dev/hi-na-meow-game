using System;
using UnityEngine;
using UnityEngine.UI;
namespace NiniUI.Freezer
{
    public sealed class FreezerCard : MonoBehaviour
    {
        public Image icon, takeImage, putImage;
        public Text title, description, stockValue, status;
        public Button takeButton, putButton;
        public Sprite enabledButton, disabledButton;
        public string ItemId {get;private set;}
        public float Height {get;private set;}=226;
        public void Bind(FreezerFood food,Action<FreezerCard,FreezerAction> request,Action<FreezerCard,FreezerAction> blocked=null)
        {
            ItemId=food.id;icon.sprite=food.icon;title.text=food.displayName;description.text=food.description;
            takeButton.onClick.RemoveAllListeners();putButton.onClick.RemoveAllListeners();
            takeButton.onClick.AddListener(()=>request(this,FreezerAction.Take));putButton.onClick.AddListener(()=>request(this,FreezerAction.Put));
            var takeMotion=takeButton.GetComponent<FreezerButtonMotion>();var putMotion=putButton.GetComponent<FreezerButtonMotion>();
            takeMotion.onBlockedClick.RemoveAllListeners();putMotion.onBlockedClick.RemoveAllListeners();
            takeMotion.onBlockedClick.AddListener(()=>blocked?.Invoke(this,FreezerAction.Take));
            putMotion.onBlockedClick.AddListener(()=>blocked?.Invoke(this,FreezerAction.Put));
            Layout();
        }
        public void Layout()
        {
            Canvas.ForceUpdateCanvases();
            float heading=Mathf.Max(45,title.preferredHeight);
            title.rectTransform.sizeDelta=new Vector2(300,heading);
            float descTop=Mathf.Max(78,26+heading+6);
            float descHeight=Mathf.Max(46,description.preferredHeight+2);
            description.rectTransform.anchoredPosition=new Vector2(136,-descTop);
            description.rectTransform.sizeDelta=new Vector2(491,descHeight);
            Height=Mathf.Max(226,descTop+descHeight+85);
            ((RectTransform)transform).sizeDelta=new Vector2(677,Height);
            foreach(var button in new[]{takeButton,putButton})
            {var rect=(RectTransform)button.transform;rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-(Height-52));}
            status.rectTransform.anchoredPosition=new Vector2(136,-(Height-74));
        }
        public void Apply(FreezerFood food,FreezerStock stock,FreezerHand hand,bool busy)
        {
            stockValue.text="<color=#F07676>"+stock.amount+"</color>/"+food.capacity;
            string takeError=FreezerPolicy.TakeError(food,stock,hand),putError=FreezerPolicy.PutError(food,stock,hand);
            takeButton.interactable=!busy&&takeError.Length==0;putButton.interactable=!busy&&putError.Length==0;
            takeImage.sprite=takeButton.interactable?enabledButton:disabledButton;putImage.sprite=putButton.interactable?enabledButton:disabledButton;
            status.text=stock.amount==0?FreezerPolicy.OutOfStock:putError==FreezerPolicy.Full?putError:takeError;
        }
    }
}
