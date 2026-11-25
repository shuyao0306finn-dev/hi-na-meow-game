using NiniUI.BasicMotion;
using UnityEngine;
using UnityEngine.UI;
namespace NiniUI.Ordering
{
    public sealed class OrderingRow:MonoBehaviour
    {
        public Text nameText,stockText,priceText,quantityText,statusText,placeholderText;
        public Image icon,stockFill;
        public Sprite stockGreen,stockOrange,stockRed;
        public BasicButtonInteraction minus,plus;
        public BasicHoverDisplay iconHover;
        public string IngredientId {get;private set;}
        OrderingPage page;OrderingIngredient ingredient;
        public void Bind(OrderingPage owner,OrderingIngredient item)
        {
            page=owner;ingredient=item;IngredientId=item.id;
            minus.onActivated.AddListener(()=>page.Change(IngredientId,-1));plus.onActivated.AddListener(()=>page.Change(IngredientId,1));
            plus.onUnavailable.AddListener(()=>page.ShowHint(page.Cart.PlusReason(ingredient,page.Data.Find(IngredientId))));
            minus.onUnavailable.AddListener(()=>page.ShowHint("还没有选择这项原料喵"));
        }
        public void Render()
        {
            var s=page.Data.Find(IngredientId);int count=page.Cart.Quantity(IngredientId);
            nameText.text=ingredient.displayName;
            icon.sprite=ingredient.icon;icon.gameObject.SetActive(ingredient.icon);placeholderText.gameObject.SetActive(!ingredient.icon);
            placeholderText.text="原料图\n待补";
            bool unlocked=ingredient.alwaysAvailable||(s!=null&&s.unlocked);
            if(icon)icon.color=unlocked?Color.white:new Color(.6f,.56f,.48f,.65f);
            stockText.text=s==null?"库存待接入":s.capacity>=0?s.units+"/"+s.capacity:s.units+"份";
            stockFill.fillAmount=s==null?0:s.capacity>0?Mathf.Clamp01((float)s.units/s.capacity):s.units>0?1:0;
            stockFill.sprite=stockFill.fillAmount>=.5f?stockGreen:stockFill.fillAmount>=.35f?stockOrange:stockRed;
            priceText.text=s!=null&&s.priceConfigured?s.unitPrice.ToString():"待定";
            quantityText.text=count+"份";
            statusText.text=!unlocked?"尚未学会":s==null?"库存待接入":s.reservedUnits>0?"待收货 "+s.reservedUnits+"份":ingredient.missingRawIcon?"原料图待补":"";
            plus.GetComponent<Button>().interactable=!page.AwaitingHost&&page.Cart.PlusReason(ingredient,s)=="";
            minus.GetComponent<Button>().interactable=!page.AwaitingHost&&count>0;
            plus.visualTarget.GetComponent<Image>().color=plus.GetComponent<Button>().interactable?Color.white:new Color(.75f,.75f,.75f,.6f);
            minus.visualTarget.GetComponent<Image>().color=minus.GetComponent<Button>().interactable?Color.white:new Color(.75f,.75f,.75f,.6f);
        }
        public void CancelMotion(){minus.CancelPending();plus.CancelPending();iconHover.ResetVisual();}
    }
}

