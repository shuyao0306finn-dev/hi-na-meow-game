using UnityEngine;
namespace MeowKitchen {
 public sealed class CustomerArrivalView {
 readonly KitchenGame game;readonly Vector3[] path;Transform actor;Animation motion;
 int order=-1,next;bool leaving,arrived,spawnPending;
 CapsuleCollider body;
 const float BodyRadius=.45f;
 public CapsuleCollider Body=>body;
 public bool Enabled=>path!=null && path.Length>1;
 public bool Arrived=>arrived;
 public bool Leaving=>leaving&&actor&&actor.gameObject.activeSelf;
 public Transform Actor=>actor;
 public CustomerArrivalView(KitchenGame owner,ShopEntranceBinding binding){game=owner;path=binding?binding.customerRoute:null;}
 public void Reset(){if(actor)actor.gameObject.SetActive(false);order=-1;arrived=false;leaving=false;spawnPending=false;game.model.WaitingForCustomer=false;}
 public void PreserveDepartureOrReset(){if(!Leaving)Reset();}
 public void Begin(){
 if(!Enabled)return;
 if(Leaving){game.model.WaitingForCustomer=true;return;}
 if(actor){actor.gameObject.SetActive(false);Object.Destroy(actor.gameObject);}
 {actor=Object.Instantiate(CatModels.Customer(game.model.CustomerName),game.transform).transform;actor.name="顾客 · "+game.model.CustomerName;actor.localScale=Vector3.one*.83f;
 foreach(var c in actor.GetComponentsInChildren<Collider>(true))c.enabled=false;
 foreach(var t in actor.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
 body=actor.gameObject.AddComponent<CapsuleCollider>();body.radius=BodyRadius/actor.lossyScale.x;body.height=1.55f/actor.lossyScale.y;body.center=Vector3.up*(.8f/actor.lossyScale.y);body.isTrigger=false;
 motion=actor.GetComponentInChildren<Animation>(true);game.world.customerRoot=actor;}
 actor.gameObject.SetActive(false);actor.position=path[0];var heading=path[1]-path[0];heading.y=0;if(heading.sqrMagnitude>.001f)actor.rotation=Quaternion.LookRotation(heading);spawnPending=PlayerBlocksStep(path[0],path[0]);actor.gameObject.SetActive(!spawnPending);order=game.model.book.index;next=1;leaving=arrived=false;game.model.WaitingForCustomer=true;Play("Walk");
 }
 void Play(string clip){if(motion&&motion[clip]!=null){motion[clip].wrapMode=WrapMode.Loop;motion.CrossFade(clip,.12f);}}
 bool PlayerBlocksStep(Vector3 start,Vector3 end){
 if(!game.world.cat)return false;
 var player=game.world.cat.GetComponent<CharacterController>();if(!player||!player.enabled)return false;
 Vector3 playerPoint=game.world.cat.position;start.y=end.y=playerPoint.y=0;
 Vector3 movement=end-start;float t=movement.sqrMagnitude>.00001f?Mathf.Clamp01(Vector3.Dot(playerPoint-start,movement)/movement.sqrMagnitude):0;
 float clearance=BodyRadius+player.radius+player.skinWidth+.025f;
 return Vector3.Distance(playerPoint,start+movement*t)<clearance;
 }
 public void Tick(float dt){
 if(!Enabled)return;
 if(!game.started || !game.model.DayOpen&&!Leaving){Reset();return;}
 if(spawnPending){if(dt<=0||PlayerBlocksStep(path[0],path[0]))return;spawnPending=false;actor.gameObject.SetActive(true);Physics.SyncTransforms();}
 if(game.model.DayOpen&&game.model.served){if(actor&&actor.gameObject.activeSelf&&!leaving){leaving=true;arrived=false;next=path.Length-2;Play("Walk");game.model.AdvanceCustomerAfterServing();}}
 else if(game.model.DayOpen&&!game.model.book.Done && !game.model.settled && (order!=game.model.book.index || order<0)){
 game.model.WaitingForCustomer=true;
 if(!actor || !actor.gameObject.activeSelf || !leaving)Begin();
 }
 if(!actor || !actor.gameObject.activeSelf || dt<=0 || arrived)return;
 var destination=path[next];var direction=destination-actor.position;direction.y=0;
 if(direction.sqrMagnitude>.001f)actor.rotation=Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(direction),360*dt);
 var step=Vector3.MoveTowards(actor.position,destination,1.15f*dt);
 if(PlayerBlocksStep(actor.position,step)){Play("Idle");return;}
 Play("Walk");actor.position=step;Physics.SyncTransforms();
 if(Vector3.Distance(actor.position,destination)>.025f)return;
 if(leaving){if(next>0){next--;return;}actor.gameObject.SetActive(false);leaving=false;order=-1;if(!game.model.DayOpen&&game.world.door)game.world.door.SetOpened(false);return;}
 if(++next<path.Length)return;
 arrived=true;game.model.WaitingForCustomer=false;Play("Idle");
 var counter=game.world.stations[Spot.Delivery].transform.position-actor.position;counter.y=0;if(counter.sqrMagnitude>.001f)actor.rotation=Quaternion.LookRotation(counter);
 game.RefreshVisuals(true);
 }
 }
 public partial class KitchenGame {
 internal CustomerArrivalView customerArrival;
 internal void BeginCustomerArrival(){
 if(formalWorld||!TutorialRuntimeEnabled)return;
 if(customerArrival==null)customerArrival=new CustomerArrivalView(this,GetComponent<ShopEntranceBinding>());
 model.AutoCustomerFlow=customerArrival.Enabled;
 customerArrival.Begin();
 }
 void TickCustomerArrival(float dt){customerArrival?.Tick(dt);}
 }
}
