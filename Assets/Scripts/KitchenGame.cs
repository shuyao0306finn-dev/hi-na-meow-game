using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame : MonoBehaviour
    {
        public PrototypeConfig settings = new PrototypeConfig();
        public KitchenModel model;
        public KitchenWorld world;
        public bool started, menuOpen, reviewOpen, automated;
        bool confirmRestart;
        CharacterController controller;
        StationTarget focus;
        FloorTarget floorFocus;
        readonly List<FloorTarget> floorItems = new List<FloorTarget>();
        float yaw, pitch=30, verticalSpeed;
        bool blockHeldKey;
        string visualKey="";
        Transform highlight;
        AudioSource audioSource;
        AudioClip clickClip, finishClip, warningClip;
        int lastPanStage;
        public bool Paused => !started || menuOpen || reviewOpen || (!Application.isFocused && !automated);
        void Awake()
        {
            Application.targetFrameRate=60; Application.runInBackground=true;
            model=new KitchenModel(settings);
            world=gameObject.AddComponent<KitchenWorld>(); world.Build();
            controller=world.cat.GetComponent<CharacterController>();
            audioSource=gameObject.AddComponent<AudioSource>(); audioSource.volume=.25f;
            clickClip=Tone(620,.07f); finishClip=Tone(860,.17f); warningClip=Tone(340,.24f);
            highlight=new GameObject("Selected workstation outline").transform;
            for(int i=0;i<4;i++) world.Shape("Edge",PrimitiveType.Cube,new Vector3(i<2?0:(i==2?-.88f:.88f),0,i<2?(i==0?-.57f:.57f):0),new Vector3(i<2?1.8f:.035f,.024f,i<2?.035f:1.16f),new Color(.92f,.7f,.25f),highlight);
            RefreshVisuals(); MoveCamera(true);
            automated=Array.IndexOf(Environment.GetCommandLineArgs(),"-prototype-smoke")>=0;
#if UNITY_EDITOR
            automated |= UnityEditor.SessionState.GetBool("MeowKitchen.PlaySmoke",false);
#endif
            if(automated) { started=true; StartCoroutine(RunSmoke()); }
            else SetCursor(false);
        }
        void Update()
        {
            if(automated) return;
            if(Input.GetKeyDown(KeyCode.Escape)) {
                if(confirmRestart) confirmRestart=false;
                else if(reviewOpen) reviewOpen=false;
                else if(started) menuOpen=!menuOpen;
                SetCursor(started && !menuOpen && !reviewOpen);
            }
            if(started && !menuOpen && Input.GetKeyDown(KeyCode.Tab)) { reviewOpen=!reviewOpen; if(reviewOpen && model.rated!=null) model.reviewRead=true; SetCursor(!reviewOpen); }
            if(Paused) { highlight.gameObject.SetActive(false); return; }
            bool pointer=Input.GetMouseButton(1);
            SetCursor(!pointer);
            if(!pointer && Cursor.lockState==CursorLockMode.Locked) { yaw+=Input.GetAxis("Mouse X")*2.1f; pitch=Mathf.Clamp(pitch-Input.GetAxis("Mouse Y")*1.6f,8,58); }
            float dt=Time.deltaTime;
            FindFocus();
            bool f=Input.GetKey(KeyCode.F), down=Input.GetKeyDown(KeyCode.F);
            if(!f) blockHeldKey=false;
            bool working=false;
            if(!pointer && !model.Pouring) {
                if(down && !blockHeldKey) {
                    if(focus!=null) {
                        if(!model.CanHold(focus.spot)) { if(model.Press(focus.spot)) Sound(clickClip); blockHeldKey=true; }
                    } else if(floorFocus!=null) {
                        if(!model.CanWorkPlate(floorFocus.item)) {
                            if(model.held==null) PickFloor();
                            else if(model.PutInPlate(floorFocus.item)) Sound(clickClip);
                            else model.message="先空出手，或把饼放进方盘；散饼不能直接加料。";
                            blockHeldKey=true;
                        }
                    } else if(model.held!=null) { DropToFloor(); blockHeldKey=true; }
                }
                if(f && !blockHeldKey && focus!=null && model.CanHold(focus.spot)) {
                    string before=model.held!=null?model.held.Name:""; bool can=model.CanHold(focus.spot);
                    model.Work(focus.spot,dt); working=can;
                    if(!model.CanHold(focus.spot) || (model.held!=null && before!=model.held.Name)) { blockHeldKey=true; Sound(finishClip); }
                }
                if(f && !blockHeldKey && floorFocus!=null && model.CanWorkPlate(floorFocus.item)) {
                    model.WorkPlate(floorFocus.item,dt); working=true;
                    if(!model.CanWorkPlate(floorFocus.item)) { blockHeldKey=true; Sound(finishClip); }
                }
                if(Input.GetKeyDown(KeyCode.E)) {
                    bool folded=focus!=null ? model.Fold(focus.spot) : model.FoldPlate(floorFocus!=null ? floorFocus.item : model.held);
                    if(folded) Sound(clickClip);
                }
                if(!working) MovePlayer(dt);
            }
            model.Tick(dt,false);
            int panStage=model.pan==null?0:Math.Min(4,(int)(model.bakeTime/settings.bakingStageSeconds));
            if(panStage>=2 && panStage!=lastPanStage) Sound(panStage>=3?warningClip:finishClip);
            lastPanStage=panStage;
            RefreshVisuals();
        }
        void LateUpdate() { if(world!=null && !automated) MoveCamera(false); }
        void MovePlayer(float dt)
        {
            Vector3 input=new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical")); input=Vector3.ClampMagnitude(input,1);
            Vector3 move=Quaternion.Euler(0,yaw,0)*input;
            if(move.sqrMagnitude>.01f) world.cat.rotation=Quaternion.Slerp(world.cat.rotation,Quaternion.LookRotation(move),12*dt);
            verticalSpeed=controller.isGrounded?-2:verticalSpeed-20*dt;
            controller.Move((move*3.1f+Vector3.up*verticalSpeed)*dt);
        }
        void MoveCamera(bool immediate)
        {
            Vector3 pivot=world.cat.position+Vector3.up*1.3f;
            Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
            Vector3 offset=rotation*new Vector3(.85f,.15f,-3.7f);
            float length=offset.magnitude;
            if(Physics.SphereCast(pivot,.18f,offset.normalized,out RaycastHit hit,length,~(1<<2),QueryTriggerInteraction.Ignore)) length=Mathf.Max(.5f,hit.distance-.1f);
            Vector3 desired=pivot+offset.normalized*length;
            world.cameraView.transform.position=immediate?desired:Vector3.Lerp(world.cameraView.transform.position,desired,16*Time.unscaledDeltaTime);
            world.cameraView.transform.rotation=rotation;
        }
        void FindFocus()
        {
            focus=null; floorFocus=null;
            Ray ray=world.cameraView.ViewportPointToRay(new Vector3(.5f,.5f));
            if(Physics.Raycast(ray,out RaycastHit hit,9,~(1<<2),QueryTriggerInteraction.Collide)) {
                StationTarget candidate=hit.collider.GetComponentInParent<StationTarget>();
                if(candidate && FlatDistance(candidate.position,world.cat.position)<2.6f) focus=candidate;
                FloorTarget floor=hit.collider.GetComponentInParent<FloorTarget>();
                if(floor && FlatDistance(floor.transform.position,world.cat.position)<2.3f) floorFocus=floor;
            }
            highlight.gameObject.SetActive(focus!=null);
            if(focus) { highlight.position=focus.position+Vector3.up*1.115f; highlight.rotation=focus.transform.rotation; highlight.localScale=new Vector3(focus.spot==Spot.Trash || focus.spot==Spot.ExtinguisherShelf?.5f:1,1,1); }
        }
        static float FlatDistance(Vector3 a,Vector3 b) { a.y=b.y=0; return Vector3.Distance(a,b); }
        public void DropToFloor()
        {
            Vector3 p=world.cat.position+world.cat.forward*.85f; p.y=.03f;
            if(Physics.CheckSphere(p+Vector3.up*.4f,.28f,~(1<<2),QueryTriggerInteraction.Ignore)) { model.message="脚前没有安全空位，请换一处放下。"; return; }
            foreach(var other in floorItems) if(FlatDistance(other.transform.position,p)<.65f) { model.message="这里已有物件，换个空位。"; return; }
            GameObject visual=world.ItemVisual(model.held,null,p); var floor=visual.AddComponent<FloorTarget>(); floor.item=model.held;
            var box=visual.AddComponent<BoxCollider>(); box.center=Vector3.up*.3f; box.size=new Vector3(.65f,.7f,.65f); box.isTrigger=true;
            floorItems.Add(floor); model.onFloor.Add(model.held); model.held=null; model.message="已放到脚前地面，低头对准后按 F 可拿回；散饼要先装盘才能加料和对折。"; Sound(clickClip);
        }
        void PickFloor()
        {
            model.held=floorFocus.item; model.onFloor.Remove(model.held); floorItems.Remove(floorFocus); floorFocus.gameObject.SetActive(false); Destroy(floorFocus.gameObject); floorFocus=null; Sound(clickClip);
        }
        void Clear(Transform t) { foreach(Transform c in t) { c.gameObject.SetActive(false); Destroy(c.gameObject); } }
        public void RefreshVisuals(bool force=false)
        {
            string key=ItemKey(model.held)+"|"+model.PanStage+"|"+model.moneyOnTable+"|order:"+model.book.index+":"+model.served+":"+model.settled;
            foreach(var s in model.slots) key+="|"+s.Key+":"+ItemKey(s.Value);
            foreach(var f in floorItems) key+="|floor:"+ItemKey(f.item);
            if(!force && key==visualKey) return; visualKey=key;
            world.ShowOrder(model.book.Current);
            Clear(world.viewRoot); Clear(world.heldAnchor); Clear(world.foodRoot);
            foreach(var pair in model.slots) if(pair.Value!=null) world.ItemVisual(pair.Value,world.viewRoot,world.stations[pair.Key].position+Vector3.up*1.13f);
            foreach(var f in floorItems) { Clear(f.transform); world.ItemVisual(f.item,f.transform,Vector3.zero); f.name=f.item.Name; }
            if(model.held!=null) { var obj=world.ItemVisual(model.held,world.heldAnchor,Vector3.zero); obj.transform.localScale=Vector3.one*.8f; }
            if(model.pan!=null) {
                Vector3 p=world.stations[Spot.Pan].position+Vector3.up*1.35f;
                world.ItemVisual(model.pan,world.foodRoot,p);
                if(model.IsFire) for(int i=0;i<7;i++) world.Shape("Fire placeholder",PrimitiveType.Sphere,p+new Vector3(Mathf.Sin(i*2)*.2f,.2f+i*.05f,Mathf.Cos(i*2)*.2f),new Vector3(.2f,.4f,.2f),i%2==0?new Color(1,.43f,.09f):new Color(1,.77f,.2f),world.foodRoot);
            }
            if(model.moneyOnTable>0) {
                Vector3 p=world.stations[Spot.Delivery].position+Vector3.up*1.18f;
                for(int i=0;i<5;i++) world.Shape("Golden fish payment",PrimitiveType.Sphere,p+new Vector3((i%3-1)*.23f,(i/3)*.1f,0),new Vector3(.25f,.07f,.12f),new Color(.95f,.67f,.21f),world.viewRoot);
            }
        }
        static string ItemKey(Item item)
        {
            if(item==null) return "-";
            string key=item.kind+":"+item.burnt+":"+item.contents.Count;
            // 加料外观按食材区分，不同食材同样份数也算不同外观
            foreach(Ingredient added in item.contents) key+="+"+added;
            foreach(Item cake in item.cakes) key+="["+ItemKey(cake)+"]";
            return key;
        }
        public void Restart()
        {
            model.Reset(); foreach(var f in floorItems) if(f) Destroy(f.gameObject); floorItems.Clear();
            controller.enabled=false; world.cat.position=KitchenWorld.StartPosition; world.cat.rotation=Quaternion.identity; controller.enabled=true;
            yaw=0; pitch=30; verticalSpeed=0; lastPanStage=0; started=true; menuOpen=reviewOpen=confirmRestart=false; blockHeldKey=true;
            RefreshVisuals(true); MoveCamera(true); SetCursor(true);
        }
        void SetCursor(bool locked) { Cursor.lockState=locked?CursorLockMode.Locked:CursorLockMode.None; Cursor.visible=!locked; }
        void OnApplicationFocus(bool focused) { if(!focused) SetCursor(false); }
        void OnDestroy() { Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
        void Sound(AudioClip clip) { if(audioSource && clip) audioSource.PlayOneShot(clip); }
        AudioClip Tone(float frequency,float duration)
        {
            int count=(int)(22050*duration); float[] data=new float[count];
            for(int i=0;i<count;i++) data[i]=Mathf.Sin(2*Mathf.PI*frequency*i/22050f)*Mathf.Sin(Mathf.PI*i/count)*.22f;
            AudioClip clip=AudioClip.Create("Generated feedback",count,1,22050,false); clip.SetData(data,0); return clip;
        }
    }
}
