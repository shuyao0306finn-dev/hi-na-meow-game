using System;
using System.Collections;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
 public partial class KitchenGame
 {
  static NiniUI.Cookbook.CookbookSnapshot CookbookDiagnosticSnapshot(CookbookRecipe recipe)=>new NiniUI.Cookbook.CookbookSnapshot{
   runId="diagnostic",orderId="diagnostic-order",selectedOrderLineId="diagnostic-line",
   lines=new System.Collections.Generic.List<NiniUI.Cookbook.CookbookOrderLine>{new NiniUI.Cookbook.CookbookOrderLine{orderLineId="diagnostic-line",recipeId=recipe?.Id??"missing"}}};
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [StructLayout(LayoutKind.Explicit,Size=40)] struct CookbookKeyInput
  {
   [FieldOffset(0)] public uint type;
   [FieldOffset(10)] public ushort scan;
   [FieldOffset(12)] public uint flags;
  }
  [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,CookbookKeyInput[] inputs,int size);
  static void CookKey(ushort scan,bool up)
  {
   if(SendInput(1,new[]{new CookbookKeyInput{type=1,scan=scan,flags=8u|(up?2u:0u)}},40)!=1)
    throw new InvalidOperationException("Physical test input was refused: "+Marshal.GetLastWin32Error());
  }
#endif
  IEnumerator CheckCookbookProgramGuards()
  {
   yield return null;
   var field=Instantiate(fishOpening.Page.PlayerName,cookingHud.Page.transform.parent,false);
   field.gameObject.SetActive(true);EventSystem.current.SetSelectedGameObject(field.gameObject);field.ActivateInputField();
   yield return null;
   TutorialRequire(field.isFocused&&CookbookTextFocused()&&!TryToggleCookbook(),"actual name input focus gates both keyboard and callback entry");
   field.DeactivateInputField();EventSystem.current.SetSelectedGameObject(null);Destroy(field.gameObject);yield return null;
   tablet.Open();TutorialRequire(!TryToggleCookbook(),"tablet cannot be bypassed by cookbook entry");tablet.Close();
   settingsUi.page.gameObject.SetActive(true);TutorialRequire(!TryToggleCookbook(),"settings cannot be bypassed by cookbook entry");settingsUi.page.gameObject.SetActive(false);
   yield return CheckCookbookPhysicalKey();
   yield return null;
   TutorialRequire(TryToggleCookbook(),"open cookbook to test covered pause and pure reading");
   var before=JsonUtility.ToJson(model.CaptureBusiness(SelectedPlayerId,"Opening"));
   RefreshCookbook();cookbook.Present(CookbookDiagnosticSnapshot(null));
   TutorialRequire(cookbook.GetComponentInChildren<Text>(true)!=null&&CookbookRecipes.Find(new[]{(Ingredient)999})==null,"unknown recipe has no accidental fallback mapping");
   cookbook.Present(CookbookDiagnosticSnapshot(new CookbookRecipe(99,"missing mapping fixture",(Ingredient)999)));
   TutorialRequire(cookbook.GetComponentsInChildren<Text>(true).Any(t=>t.text==CookbookRecipes.Missing)&&!CookbookRecipes.RawIconKeys(new CookbookRecipe(99,"invalid",(Ingredient)999)).Any(),"missing preparation mapping renders a readable missing page and no leftover ingredient icons");
   RefreshCookbook();
   TutorialRequire(before==JsonUtility.ToJson(model.CaptureBusiness(SelectedPlayerId,"Opening")),"reading and refreshing do not change inventory, cash, orders, reviews or saved rules");
   model.held=new Item(Kind.Potato);TutorialRequire(model.Press(Spot.Board),"prepare real cutting work for pause test");model.Work(Spot.Board,.7f);
   float cut=model.At(Spot.Board).progress;model.Work(Spot.Board,PauseGate.BusinessDelta(6,Inputs));
   TutorialRequire(model.At(Spot.Board).progress==cut&&AudioManager.ScenePaused,"processing and scene audio freeze with cookbook while using the same pause gate");
   menuOpen=true;HandleCookbookInput();CloseCookbook();
   TutorialRequire(Paused&&menuOpen&&!CookbookOpen,"releasing cookbook preserves an independent pause menu");menuOpen=false;RefreshCursor();
   yield return null;
   for(int i=0;i<6;i++){TutorialRequire(TryToggleCookbook(),"rapid single-frame-separated cookbook toggle "+i);yield return null;}
   TutorialRequire(!CookbookOpen&&FindObjectsOfType<CookbookView>(true).Length==1,"rapid toggles leave one view and no leaked page pause");
   yield return null;TutorialRequire(TryToggleCookbook(),"open before component lifecycle cleanup");enabled=false;
   TutorialRequire(!CookbookOpen&&cookbookOrder==null,"disabling owner cancels old page and selection");enabled=true;
   yield return null;
  }
  IEnumerator CheckCookbookPhysicalKey()
  {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"-cookbook-no-key-injection")>=0)
   {
    System.IO.File.WriteAllText(System.IO.Path.Combine(EvidenceDirectory,"物理键待人工确认.txt"),"BLOCKED: the first program run received the physical-key test successfully, but subsequent synthetic-input runs did not observe BackQuote. Do not count this as stable physical-key verification. Repeat with real hardware input when reviewing the final UI. Other program checks run independently.");
    Debug.LogWarning("COOKBOOK_KEY_BLOCKED Synthetic keyboard input is not stable; final physical-key verification remains manual.");yield break;
   }
   var process=System.Diagnostics.Process.GetCurrentProcess();process.Refresh();SetForegroundWindow(process.MainWindowHandle);
   for(int i=0;i<60&&GetForegroundWindow()!=process.MainWindowHandle;i++){SetForegroundWindow(process.MainWindowHandle);yield return null;}
   if(GetForegroundWindow()!=process.MainWindowHandle)throw new InvalidOperationException("Physical input test blocked: game is not the foreground window. No keys were injected.");
   yield return new WaitForSecondsRealtime(.15f);
   CookKey(0x29,true);yield return null;yield return null;
   bool seen=false;
   try
   {
    CookKey(0x29,false);
    for(int i=0;i<10;i++){yield return null;seen|=Input.GetKeyDown(KeyCode.BackQuote);HandleCookbookInput();}
    Debug.Log("COOKBOOK_KEY_PROBE focused="+Application.isFocused+" downSeen="+seen+" open="+CookbookOpen+" window="+process.MainWindowHandle);
    TutorialRequire(seen&&CookbookOpen,"physical unshifted backquote key opens once and holding does not flash");
   }
   finally{CookKey(0x29,true);}
   yield return null;HandleCookbookInput();seen=false;
   try
   {
    CookKey(0x29,false);
    for(int i=0;i<3;i++){yield return null;seen|=Input.GetKeyDown(KeyCode.BackQuote);HandleCookbookInput();}
    TutorialRequire(seen&&!CookbookOpen,"same physical key closes without Shift");
   }
   finally{CookKey(0x29,true);}
   yield return null;HandleCookbookInput();yield return null;TutorialRequire(TryToggleCookbook(),"open before physical Escape");
   try
   {
    CookKey(0x01,false);
    for(int i=0;i<3;i++){yield return null;HandleCookbookInput();}
    TutorialRequire(!CookbookOpen&&!menuOpen,"physical Escape consumes cookbook only without opening pause menu");
   }
   finally{CookKey(0x01,true);}
   yield return null;
#else
   Debug.Log("COOKBOOK_PROGRAM Physical Windows key checks require standalone player.");yield return null;
#endif
  }
  IEnumerator BuyCookbookFirstRoundIngredients()
  {
   tablet.Open();tablet.OpenApp(TabletApp.Unlocks);newItemsUi.Sync();artistTutorial.Sync();
   artistTutorial.ContinueApplicationTeaching();yield return null;artistTutorial.ContinueApplicationTeaching();yield return null;
   TutorialRequire(SupplyGuideState.AllFiveUnlocked(model),"real new-items tutorial learns five ingredients before paid purchasing");
   tablet.Close();newItemsUi.Sync();artistTutorial.Sync();
   string reason;
   TutorialRequire(model.commerce.TrySubmitOrder(new[]{new CartLine(SupplySku.Ham,1),new CartLine(SupplySku.Floss,1),new CartLine(SupplySku.Strawberry,1),new CartLine(SupplySku.Cream,2),new CartLine(SupplySku.Chocolate,1)},out reason),"buy only six required filling portions through actual commerce: "+reason);
   TutorialRequire(model.Press(Spot.SupplyWindow),"F receives actual paid stock box");
  }
  void CPress(Spot spot){TutorialRequire(model.Press(spot),"production F "+spot+": "+model.message);}
  void ProduceCookbookCheckPlate(Ingredient[] fillings)
  {
   CPress(Spot.BatterShelf);CPress(Spot.Flour);model.Work(Spot.Water,2.01f);CPress(Spot.Mixing);
   var clay=model.At(Spot.Mixing);CPress(Spot.ToolShelf);model.WorkMix(clay,2.01f);CPress(Spot.ToolShelf);CPress(Spot.Mixing);
   CPress(Spot.Pan);CPress(Spot.BatterShelf);model.Tick(10.01f,false);CPress(Spot.Pan);CPress(Spot.Spare);
   TutorialRequire(model.StartWash(),"real dirty plate wash starts before production plating");model.Tick(2.01f,false);CPress(Spot.Spare);CPress(Spot.Filling);
   foreach(var filling in fillings)
   {
    if(filling==Ingredient.Potato)
    {
     CPress(Spot.PotatoShelf);CPress(Spot.Board);model.Work(Spot.Board,2.01f);CPress(Spot.BowlShelf);CPress(Spot.Board);CPress(Spot.Stove);CPress(Spot.BowlShelf);
     model.Work(Spot.Stove,2.01f);CPress(Spot.BowlShelf);CPress(Spot.Stove);
    }
    else if(filling==Ingredient.Ham||filling==Ingredient.Chocolate)
    {
     TutorialRequire(model.commerce.TryTakeCold(filling,out var reason),"real cold raw pickup: "+reason);CPress(Spot.Board);model.Work(Spot.Board,2.01f);CPress(Spot.BowlShelf);CPress(Spot.Board);
    }
    else if(filling==Ingredient.Floss){CPress(Spot.BowlShelf);CPress(Spot.FlossShelf);}
    else if(filling==Ingredient.Strawberry)
    {
     CPress(KitchenModel.StrawberryStockSpot);CPress(Spot.StrawberryShelf);model.Work(Spot.StrawberryShelf,2.01f);CPress(Spot.BowlShelf);CPress(Spot.StrawberryShelf);
    }
    else if(filling==Ingredient.Cream)
    {
     CPress(Spot.BowlShelf);TutorialRequire(model.commerce.TryTakeCold(filling,out var reason),"real cream goes into original white bowl: "+reason);CPress(Spot.Mixing);
     var bowl=model.At(Spot.Mixing);CPress(Spot.ToolShelf);model.WorkMix(bowl,2.01f);CPress(Spot.ToolShelf);CPress(Spot.Mixing);
    }
    CPress(Spot.Filling);CPress(Spot.BowlShelf);
   }
   TutorialRequire(model.Fold(Spot.Filling),"real produced cake folds only on plate");CPress(Spot.Filling);
  }
 }
}
