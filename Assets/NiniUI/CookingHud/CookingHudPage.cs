using System;
using MeowKitchen;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
namespace NiniUI.CookingHud {
 public class CookingHudPage:MonoBehaviour {
  public Text dayText,clockText,balanceText,customerText,visitText,orderText,timerText,phaseText;
  public Image businessFill,avatar;
  public HudTimerArc timerArc;
  public GameObject orderRoot;
  public Button phoneButton,photoButton;
  public GameObject[] rowRoots;
  public Text[] rowLabels,counts,ingredientNames;
  public Image[] icons;
  public GameObject[] slots;
  public Sprite[] ingredientSprites;
  public string[] customerIds;
  public Sprite[] customerSprites;
  public UnityEvent onPhoneRequested=new UnityEvent(),onPhotoRequested=new UnityEvent();
  public float BusinessTarget {get;private set;}
  public float RemainingRatio {get;private set;}
  public bool Busy {get;private set;}
  CookingHudSnapshot snapshot;
  long displayedMinute=long.MinValue;
  void Awake(){
   orderText.resizeTextForBestFit=true;orderText.resizeTextMinSize=10;orderText.resizeTextMaxSize=16;
   balanceText.resizeTextForBestFit=true;balanceText.resizeTextMinSize=16;balanceText.resizeTextMaxSize=38;
   phoneButton.onClick.AddListener(()=>Request(phoneButton,onPhoneRequested));photoButton.onClick.AddListener(()=>Request(photoButton,onPhotoRequested));
  }
  void Request(Button button,UnityEvent request){if(Busy||!button.interactable)return;StartCoroutine(Press(button));request.Invoke();KitchenAudioUi.ObserveOpen();}
  // Request immediately: opening a modal must pause the model on the click,
  // rather than waiting for the decorative scale animation to finish.
  System.Collections.IEnumerator Press(Button b){Busy=true;var r=b.transform;float t=0;while(t<.24f){t+=Time.unscaledDeltaTime;r.localScale=Vector3.one*(1+.06f*Mathf.Sin(Mathf.Clamp01(t/.24f)*Mathf.PI));yield return null;}r.localScale=Vector3.one;Busy=false;}
  void OnDisable(){StopAllCoroutines();Busy=false;if(phoneButton)phoneButton.transform.localScale=Vector3.one;if(photoButton)photoButton.transform.localScale=Vector3.one;}
  void OnEnable(){RefreshRealClock(true);}
  void Update(){RefreshRealClock(false);if(businessFill!=null)businessFill.fillAmount=Mathf.MoveTowards(businessFill.fillAmount,BusinessTarget,Time.unscaledDeltaTime*2);}
  public void RefreshRealClock(bool force){if(clockText==null)return;var now=DateTime.Now;long minute=now.Ticks/TimeSpan.TicksPerMinute;if(!force&&minute==displayedMinute)return;displayedMinute=minute;clockText.text=now.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture);}
  public void Apply(CookingHudSnapshot value){
   if(value==null)throw new ArgumentNullException(nameof(value));snapshot=value;
   dayText.text=Mathf.Max(1,value.day).ToString();RefreshRealClock(false);balanceText.text=value.balance.ToString();
   BusinessTarget=value.totalCustomers>0?Mathf.Clamp01((float)value.completedCustomers/value.totalCustomers):0;
   phoneButton.interactable=value.phoneAvailable;photoButton.interactable=value.photoAvailable;
   bool visible=value.phase==HudOrderPhase.Waiting||value.phase==HudOrderPhase.Partial||value.phase==HudOrderPhase.AwaitPayment;
   orderRoot.SetActive(visible);if(!visible)return;
   customerText.text=value.customerName??"";visitText.text="第"+Mathf.Max(1,value.visitCount)+"次来";orderText.text="单号"+(value.orderId??"");
   int id=Array.IndexOf(customerIds,value.customerId);avatar.sprite=id>=0&&id<customerSprites.Length?customerSprites[id]:null;avatar.gameObject.SetActive(avatar.sprite!=null);
   bool awaiting=value.phase==HudOrderPhase.AwaitPayment;RemainingRatio=value.waitLimit>0?Mathf.Clamp01(1-value.elapsedWait/value.waitLimit):0;
   timerArc.SetRemaining(RemainingRatio);timerArc.color=RemainingRatio>0?new Color(.38f,.75f,.62f):new Color(.83f,.35f,.26f);
   timerText.text=awaiting?"待收款":value.waitLimit<=0?"—":value.elapsedWait>value.waitLimit?"久等":"宽裕";
   timerText.color=awaiting?new Color(.95f,.85f,.64f):value.elapsedWait>value.waitLimit?new Color(.94f,.47f,.33f):new Color(.38f,.75f,.62f);
   int seconds=Mathf.CeilToInt(Mathf.Max(0,value.waitLimit-value.elapsedWait));
   phaseText.text=awaiting?"交齐了 · 等待收款":value.paused?"已暂停":value.waitLimit>0?seconds/60+":"+(seconds%60).ToString("00"):"";
   for(int row=0;row<2;row++){
    bool exists=value.plates!=null&&row<value.plates.Length;rowRoots[row].SetActive(exists);if(!exists)continue;
    var plate=value.plates[row];rowLabels[row].text=(value.plates.Length>1?"第"+(row+1)+"盘 ":"")+(plate.delivered?"已交付":"");
    var needs=plate.ingredients??Array.Empty<HudNeed>();
    for(int col=0;col<3;col++){int n=row*3+col;bool show=col<needs.Length;slots[n].SetActive(show);if(!show)continue;var need=needs[col];int k=(int)need.ingredient;var sprite=k>=0&&k<ingredientSprites.Length?ingredientSprites[k]:null;icons[n].sprite=sprite;icons[n].gameObject.SetActive(sprite!=null);ingredientNames[n].text=Label(need.ingredient);ingredientNames[n].gameObject.SetActive(sprite==null);counts[n].text="×"+Mathf.Max(1,need.count);
     var quantityRect=counts[n].rectTransform;quantityRect.anchorMin=quantityRect.anchorMax=quantityRect.pivot=new Vector2(.5f,.5f);quantityRect.anchoredPosition=Vector2.zero;quantityRect.sizeDelta=new Vector2(40,49);
    }
   }
  }
  // Called by a model/demo host only. The HUD never owns a second live business clock.
  public void AdvancePreviewClock(float businessSeconds){if(snapshot==null||snapshot.paused||snapshot.phase==HudOrderPhase.AwaitPayment)return;if(snapshot.phase!=HudOrderPhase.Waiting&&snapshot.phase!=HudOrderPhase.Partial)return;snapshot.elapsedWait+=Mathf.Max(0,businessSeconds);Apply(snapshot);}
  public static string Label(HudIngredient i){switch(i){case HudIngredient.Potato:return "土豆丝";case HudIngredient.Ham:return "火腿";case HudIngredient.Floss:return "肉松";case HudIngredient.Strawberry:return "草莓酱";case HudIngredient.Cream:return "奶油";default:return "巧克力";}}
 }
}
