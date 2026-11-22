using System;
namespace NiniUI.CookingHud {
 public enum HudIngredient { Potato,Ham,Floss,Strawberry,Cream,Chocolate }
 public enum HudOrderPhase { None,Waiting,Partial,AwaitPayment,Finished }
 [Serializable] public struct HudNeed { public HudIngredient ingredient;public int count;public HudNeed(HudIngredient i,int n=1){ingredient=i;count=n;} }
 [Serializable] public class HudPlate {public HudNeed[] ingredients=Array.Empty<HudNeed>();public bool delivered;}
 [Serializable] public class CookingHudSnapshot {
  public int day=1,balance,completedCustomers,totalCustomers,visitCount=1;
  // clockText retained for existing callers; the HUD now renders local real time.
  public string clockText="",customerName="",customerId="",orderId="";
  public HudOrderPhase phase;
  public float elapsedWait,waitLimit;
  public bool paused,phoneAvailable=true,photoAvailable=true;
  public HudPlate[] plates=Array.Empty<HudPlate>();
 }
}
