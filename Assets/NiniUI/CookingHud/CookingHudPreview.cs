using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
namespace NiniUI.CookingHud {
 public class CookingHudPreview:MonoBehaviour {
  public CookingHudPage page;public int scenario=3;public int phoneRequests,photoRequests;public bool demoPaused;
  CookingHudSnapshot state;
  static HudPlate Plate(params HudIngredient[] ids){var n=new HudNeed[ids.Length];for(int i=0;i<ids.Length;i++)n[i]=new HudNeed(ids[i]);return new HudPlate{ingredients=n};}
  public void Show(int n){scenario=n;state=new CookingHudSnapshot{day=1,balance=300,clockText="午后12:00",completedCustomers=n<2?0:n==2?1:n==6?3:2,totalCustomers=3};
   if(n==0)state.phase=HudOrderPhase.None;
   else if(n==1){state.phase=HudOrderPhase.Waiting;state.customerName="周一困";state.customerId="monday";state.orderId="#01";state.waitLimit=180;state.plates=new[]{Plate(HudIngredient.Potato)};}
   else if(n==2){state.phase=HudOrderPhase.Waiting;state.customerName="甄会烙";state.customerId="zhen";state.orderId="#02";state.waitLimit=240;state.plates=new[]{Plate(HudIngredient.Ham,HudIngredient.Potato,HudIngredient.Floss)};}
   else if(n==3||n==4){state.phase=n==3?HudOrderPhase.Waiting:HudOrderPhase.Partial;state.customerName="米吃饱";state.customerId="mi";state.orderId="#03";state.waitLimit=300;state.plates=new[]{Plate(HudIngredient.Strawberry,HudIngredient.Cream),Plate(HudIngredient.Chocolate,HudIngredient.Cream)};state.plates[0].delivered=n==4;}
   else if(n==5){Show(3);scenario=n;state.phase=HudOrderPhase.AwaitPayment;state.elapsedWait=75;state.completedCustomers=2;foreach(var plate in state.plates)plate.delivered=true;}
   else if(n==6){state.phase=HudOrderPhase.Finished;state.balance=600;state.completedCustomers=3;}
   else {state.phase=HudOrderPhase.Waiting;state.customerName="米吃饱";state.customerId="mi";state.orderId="#重复份数测试";state.waitLimit=225;state.plates=new[]{new HudPlate{ingredients=new[]{new HudNeed(HudIngredient.Cream,2)}}};}
   page.Apply(state);
  }
  void Awake(){page.onPhoneRequested.AddListener(()=>{phoneRequests++;Debug.Log("HUD PHONE REQUEST: bind to existing tablet toggle");});page.onPhotoRequested.AddListener(()=>{photoRequests++;Debug.Log("HUD PHOTO REQUEST: bind to real photo-mode host");});Show(scenario);}
  void Update(){if(Input.GetKeyDown(KeyCode.Tab))page.onPhoneRequested.Invoke();for(int i=0;i<8;i++)if(Input.GetKeyDown(KeyCode.Alpha0+i))Show(i);if(Input.GetKeyDown(KeyCode.P)){demoPaused=!demoPaused;state.paused=demoPaused;page.Apply(state);}if(Array.IndexOf(Environment.GetCommandLineArgs(),"-cooking-hud-smoke")<0)page.AdvancePreviewClock(Time.unscaledDeltaTime);}
  void CaptureOrderDetail(string dir){
   var corners=new Vector3[4];((RectTransform)page.orderRoot.transform).GetWorldCorners(corners);
   int x=Mathf.Clamp(Mathf.FloorToInt(corners[0].x),0,Screen.width-1),y=Mathf.Clamp(Mathf.FloorToInt(corners[0].y),0,Screen.height-1);
   int width=Mathf.Min(Mathf.CeilToInt(corners[2].x)-x,Screen.width-x),height=Mathf.Min(Mathf.CeilToInt(corners[2].y)-y,Screen.height-y);
   var detail=new Texture2D(width,height,TextureFormat.RGB24,false);detail.ReadPixels(new Rect(x,y,width,height),0,0);detail.Apply();File.WriteAllBytes(Path.Combine(dir,"order-detail.png"),detail.EncodeToPNG());Destroy(detail);
  }
  IEnumerator Start(){
   var args=Environment.GetCommandLineArgs();bool smoke=Array.IndexOf(args,"-cooking-hud-smoke")>=0;
   #if UNITY_EDITOR
   string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../outputs/nini-hud-ui/checks"));
   #else
   if(!smoke)yield break;
   string dir=Path.Combine(Application.persistentDataPath,"CookingHudChecks");
   #endif
   int outputArg=Array.IndexOf(args,"-cooking-hud-output");if(outputArg>=0&&outputArg+1<args.Length)dir=args[outputArg+1];
   Directory.CreateDirectory(dir);
   #if UNITY_EDITOR
   yield return new WaitForSecondsRealtime(.8f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"editor-live.png"));
   #endif
   if(!smoke)yield break;
   int pass=0;void Check(bool b,string msg){if(!b)throw new Exception(msg);pass++;Debug.Log("HUD_PASS "+msg);}
   yield return new WaitForSecondsRealtime(.6f);Time.timeScale=0;
   Show(2);state.clockText="午后12:00";page.Apply(state);page.RefreshRealClock(true);Check(page.clockText.text==DateTime.Now.ToString("HH:mm"),"real local clock ignores old snapshot while paused");
   for(int i=1;i<=3;i++){Show(i);Check(state.waitLimit==new[]{180,240,300}[i-1],"first-day wait "+i);page.AdvancePreviewClock(30);Check(Mathf.Abs(page.RemainingRatio-(1-30/state.waitLimit))<.001,"countdown from model dt");state.paused=true;page.Apply(state);page.AdvancePreviewClock(60);Check(state.elapsedWait==30,"pause freezes "+i);state.paused=false;page.Apply(state);}
   Show(3);Check(page.rowRoots[1].activeSelf,"two plates separate");Show(4);Check(page.rowLabels[0].text.Contains("已交付"),"partial delivered row");Show(5);float elapsed=state.elapsedWait;page.AdvancePreviewClock(200);Check(state.elapsedWait==elapsed&&page.timerText.text=="待收款","stop on completed delivery");Show(0);Check(!page.orderRoot.activeSelf,"pre-open no future order");Show(6);Check(!page.orderRoot.activeSelf&&page.BusinessTarget==1,"day complete no future orders");
   state.balance=173;page.Apply(state);Check(page.balanceText.text=="173","balance gain/loss");Show(7);Check(page.counts[0].text=="×2","repeat quantity");state.elapsedWait=state.waitLimit;page.Apply(state);Check(page.timerText.text=="宽裕","at threshold not late");state.elapsedWait+=.1f;page.Apply(state);Check(page.timerText.text=="久等","after threshold late");
   Show(2);Check(page.avatar.sprite==page.customerSprites[1],"avatar by customer id");Check(page.icons[1].gameObject.activeSelf&&page.icons[1].sprite==page.ingredientSprites[(int)HudIngredient.Potato]&&!page.ingredientNames[1].gameObject.activeSelf&&page.counts[1].text=="×1","delivered potato icon replaces fallback with centered quantity");
   var potato=page.ingredientSprites[(int)HudIngredient.Potato];page.ingredientSprites[(int)HudIngredient.Potato]=null;page.Apply(state);Check(!page.icons[1].gameObject.activeSelf&&page.ingredientNames[1].gameObject.activeSelf,"missing art fallback still works");page.ingredientSprites[(int)HudIngredient.Potato]=potato;page.Apply(state);
   foreach(var b in new[]{page.phoneButton,page.photoButton}){int before=phoneRequests+photoRequests;var ev=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};ExecuteEvents.Execute(b.gameObject,ev,ExecuteEvents.pointerClickHandler);Check(phoneRequests+photoRequests==before+1,"immediate modal request");ExecuteEvents.Execute(b.gameObject,ev,ExecuteEvents.pointerClickHandler);Check(phoneRequests+photoRequests==before+1,"repeat guarded");yield return new WaitForSecondsRealtime(.10f);Check(b.transform.localScale.x>1,"button grows while paused");yield return new WaitForSecondsRealtime(.25f);Check(b.transform.localScale==Vector3.one&&!page.Busy,"button scale restored");}Check(phoneRequests==1&&photoRequests==1,"phone and photo events");
   Show(4);Check(page.BusinessTarget<1,"partial order cannot finish day bar");
   Show(2);state.elapsedWait=120;page.Apply(state);yield return new WaitForSecondsRealtime(.3f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"timer-half.png"));yield return new WaitForSecondsRealtime(.2f);
   state.elapsedWait=241;page.Apply(state);Check(page.RemainingRatio==0&&page.orderRoot.activeSelf,"late order remains available");yield return new WaitForSecondsRealtime(.3f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"timer-late.png"));yield return new WaitForSecondsRealtime(.2f);
   foreach(int i in new[]{0,1,2,3,4,5,6,7}){Show(i);yield return new WaitForSecondsRealtime(.6f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"scenario-"+i+".png"));yield return new WaitForSecondsRealtime(.2f);if(i==3){yield return new WaitForEndOfFrame();CaptureOrderDetail(dir);}}
   foreach(var s in new[]{new Vector2Int(1920,1080),new Vector2Int(1440,900),new Vector2Int(1280,720)}){
    Screen.SetResolution(s.x,s.y,false);Show(3);yield return new WaitForSecondsRealtime(.5f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"hud-"+s.x+"x"+s.y+".png"));yield return new WaitForSecondsRealtime(.3f);
    for(int label=0;label<5;label++){
     Show(label==2?5:label==4?7:2);if(label==1)state.elapsedWait=state.waitLimit+1;if(label==3)state.waitLimit=0;page.Apply(state);
     Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
     foreach(var number in new[]{page.dayText,page.clockText}){var numberVertices=number.canvasRenderer.GetMesh().vertices;var numberBounds=new Bounds(numberVertices[0],Vector3.zero);foreach(var vertex in numberVertices)numberBounds.Encapsulate(vertex);Check(Vector2.Distance(numberBounds.center,number.rectTransform.rect.center)<.1f,"top-left numeric glyph centered "+s+" "+number.name);}
     var textMesh=page.timerText.canvasRenderer.GetMesh();var vertices=textMesh.vertices;var bounds=new Bounds(vertices[0],Vector3.zero);foreach(var vertex in vertices)bounds.Encapsulate(vertex);
     var frame=(RectTransform)page.timerText.transform.parent;Vector3 actual=page.timerText.transform.TransformPoint(bounds.center),expected=frame.TransformPoint(frame.rect.center);
     Check(Vector3.Distance(actual,expected)<.1f,"glyph center "+s+" "+page.timerText.text);
     Check(bounds.extents.sqrMagnitude<55*55,"glyphs and outline fit inner circle "+s+" "+page.timerText.text);
     foreach(var quantity in page.counts){
      if(!quantity.gameObject.activeInHierarchy)continue;var quantityMesh=quantity.canvasRenderer.GetMesh();var quantityVerts=quantityMesh.vertices;var quantityBounds=new Bounds(quantityVerts[0],Vector3.zero);foreach(var vertex in quantityVerts)quantityBounds.Encapsulate(vertex);
      var quantityRect=quantity.rectTransform;Check(Vector2.Distance(quantityBounds.center,quantityRect.rect.center)<.1f,"quantity centered "+s+" "+quantity.text);
      Check(quantityBounds.min.x>=quantityRect.rect.xMin-.1f&&quantityBounds.max.x<=quantityRect.rect.xMax+.1f&&quantityBounds.min.y>=quantityRect.rect.yMin-.1f&&quantityBounds.max.y<=quantityRect.rect.yMax+.1f,"quantity fits area "+s+" "+quantity.text);
      var slot=(RectTransform)quantity.transform.parent;Vector3 quantityCenter=quantity.transform.TransformPoint(quantityBounds.center);Check(Vector3.Distance(quantityCenter,slot.TransformPoint(slot.rect.center))<.1f,"quantity at full sticker center "+s+" "+quantity.text);
      int quantityIndex=Array.IndexOf(page.counts,quantity);var icon=page.icons[quantityIndex];var ingredient=icon.gameObject.activeInHierarchy?icon.transform:page.ingredientNames[quantityIndex].transform;var ingredientVertices=ingredient.GetComponent<CanvasRenderer>().GetMesh().vertices;float right=float.NegativeInfinity;foreach(var vertex in ingredientVertices)right=Mathf.Max(right,slot.InverseTransformPoint(ingredient.TransformPoint(vertex)).x);float left=slot.InverseTransformPoint(quantity.transform.TransformPoint(quantityBounds.min)).x;Check(left-right>=4,"ingredient and centered quantity have spacing "+s+" "+quantity.text);
     }
     ScreenCapture.CaptureScreenshot(Path.Combine(dir,"center-"+s.x+"x"+s.y+"-"+label+".png"));yield return new WaitForSecondsRealtime(.15f);
    }
   }
   File.WriteAllText(Path.Combine(dir,"result.json"),"{\"passed\":"+pass+",\"failed\":0}");Time.timeScale=1;Application.Quit(0);
  }
 }
}
