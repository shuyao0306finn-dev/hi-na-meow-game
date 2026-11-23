using System.Collections;
using System.Linq;
using UnityEngine;
namespace MeowKitchen {
 public partial class KitchenGame {
 IEnumerator CheckCharacterIntegration(){
  if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-character-preview-only")>=0){yield return new WaitForSecondsRealtime(.6f);yield return CheckCharacterPreview();yield break;}
  yield return new WaitForSecondsRealtime(.6f);
  openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true).openBusinessButton.onClick.Invoke();yield return new WaitForSecondsRealtime(.5f);
  var root=world.cat;var movement=controller;var meshIds=new System.Collections.Generic.HashSet<int>();
  for(int card=0;card<4;card++){
   if(card>0){ReplayOpeningShift();yield return new WaitForSecondsRealtime(.3f);}
   fishOpening.Page.CardButtons[card].onClick.Invoke();
   var expected=CatModels.PlayerForCard(card);
   TutorialRequire(SelectedPlayerId==expected,"card selects core identity "+expected);
   fishOpening.Page.PlayerName.text="角色核对";fishOpening.Page.ShopName.text="小店";fishOpening.Page.Confirm.onClick.Invoke();
   yield return new WaitForSecondsRealtime(1.5f);
   TutorialRequire(started && ConfirmedPlayerId==expected && world.catVisual.GetComponent<CatIdentity>().assetKey==expected.ToString(),"actual confirm shows selected model "+expected);
   TutorialRequire(root==world.cat && movement==controller && controller.enabled,"changing cat preserves movement root and controller "+expected);
   var renderer=world.catVisual.GetComponentInChildren<SkinnedMeshRenderer>();meshIds.Add(renderer.sharedMesh.GetInstanceID());
   TutorialRequire(renderer.sharedMaterials.All(m=>m && m.shader.isSupported && m.mainTexture) && renderer.bones.All(b=>b),"delivered textures and bones bound "+expected);
   foreach(string state in new[]{"Idle","WalkStart","Walk","Run","CarryRun","Use","Chop","PanChop","AddFilling","TurnPan"})TutorialRequire(catMotion[state]!=null,"shared Biscuit action "+expected+" "+state);
   model.held=model.At(Spot.BowlShelf);RefreshVisuals(true);TriggerCatAction("Use");yield return new WaitForSecondsRealtime(.35f);
   TutorialRequire(world.heldAnchor.parent==world.catVisual.GetComponent<CatIdentity>().handGrip && world.heldAnchor.IsChildOf(world.catVisual.transform) && world.heldAnchor.childCount>0,"shared white bowl follows selected cat's calibrated paw grip "+expected);
   TutorialRequire(Vector3.Distance(world.heldAnchor.lossyScale,Vector3.one)<.02f,"changing cat preserves held-item world scale "+expected);
   catActionUntil=0;SetCatMotion("Walk");yield return new WaitForSecondsRealtime(.3f);
   TutorialRequire(catMotion.IsPlaying("Walk") && renderer.bounds.size.y<3f && renderer.bounds.size.y>.5f,"walking skin stays at kitchen scale "+expected);
   yield return CaptureOpening("player_"+expected+".png");model.held=null;
  }
  TutorialRequire(meshIds.Count==4,"four player choices use four distinct delivered geometries");
  model.held=null;
  firstDay.TryConfirmNames("角色核对","小店",out _);firstDay.ObserveMovement(.6f,20);
  typeof(ArtistTutorialBridge).GetField("openingDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(artistTutorial,true);
  TutorialSkipConfirmed();Teleport(world.SpawnPosition);TutorialRequire(TryOpenDoor(),"actual door starts customer flow with delivered models");
  string[] keys={"Monday","Chef","Hungry"};
  for(int i=0;i<3;i++){
   model.book.index=i;BeginCustomerArrival();
   TutorialRequire(model.WaitingForCustomer && customerArrival.Actor.GetComponent<CatIdentity>().assetKey==keys[i],"correct customer enters before order clock "+keys[i]);
   TutorialRequire(customerArrival.Body && customerArrival.Body.enabled && !customerArrival.Body.isTrigger,"delivered customer keeps solid body "+keys[i]);
   TickCustomerArrival(2.4f);TickCustomerArrival(2.1f);TickCustomerArrival(3.7f);
   TutorialRequire(customerArrival.Arrived && !model.WaitingForCustomer,"order starts only after actual arrival "+keys[i]);
  }
  yield return CheckCharacterPreview();
 }
 IEnumerator CheckCharacterPreview(){
  foreach(var canvas in FindObjectsOfType<Canvas>())canvas.gameObject.SetActive(false);
  // Isolate the changed art for a local visual check, outside the approved scene.
  var actors=new System.Collections.Generic.List<GameObject>();
  string[] labels={"奶牛猫","狸花猫","橘白猫","暹罗猫","周一困","甄会烙","米吃饱"};
  foreach(string key in new[]{"Cow","Tabby","OrangeWhite","Siamese","Monday","Chef","Hungry"}){
   int index=actors.Count;
   var actor=Instantiate(Resources.Load<GameObject>("Characters/"+key));actor.transform.position=new Vector3((index%4)*2, index<4 ? 32.3f : 30,0);actor.transform.localScale=Vector3.one*.83f;
   actor.GetComponentInChildren<Animation>().Play("Idle");actors.Add(actor);
   world.Label(labels[index],actor.transform.position+Vector3.down*.3f,.025f,new Color(.18f,.12f,.08f));
  }
  automated=true;world.cameraView.orthographic=true;world.cameraView.orthographicSize=2.65f;world.cameraView.transform.position=new Vector3(3,31.9f,9);world.cameraView.transform.LookAt(new Vector3(3,31.9f,0));
  yield return new WaitForSecondsRealtime(.5f);yield return CaptureOpening("lineup_idle.png");
  foreach(var actor in actors)actor.GetComponentInChildren<Animation>().Play("Walk");
  yield return new WaitForSecondsRealtime(.6f);yield return CaptureOpening("lineup_walk.png");
  foreach(var actor in actors){
   actor.GetComponentInChildren<Animation>().Play("Use");
   var hand=actor.GetComponent<CatIdentity>().handGrip;
   var anchor=new GameObject("Preview hand anchor").transform;
   anchor.position=hand.position+actor.transform.forward*.14f+Vector3.up*.065f;anchor.rotation=actor.transform.rotation;anchor.SetParent(hand,true);
   var item=world.ItemVisual(new Item(Kind.Bowl),anchor,Vector3.zero);item.transform.localScale=Vector3.one*.8f;
  }
  yield return new WaitForSecondsRealtime(.4f);yield return CaptureOpening("lineup_carry.png");
 }
 }
}
