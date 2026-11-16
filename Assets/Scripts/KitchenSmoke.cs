using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        string EvidenceDirectory {
            get {
                string[] args=Environment.GetCommandLineArgs(); int i=Array.IndexOf(args,"-evidence-dir");
                return i>=0 && i+1<args.Length?args[i+1]:Path.GetFullPath(Path.Combine(Application.dataPath,"../../outputs/第一单试玩_v0.1/验证记录"));
            }
        }
        IEnumerator RunSmoke()
        {
            yield return null;
            bool headless=SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null;
            if(!headless) {
                while(!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
                yield return new WaitForSecondsRealtime(.6f);
            }
            string evidence=EvidenceDirectory; Directory.CreateDirectory(evidence);
            string failure=null;
            try {
                var checks=KitchenChecks.Run();
                File.WriteAllText(Path.Combine(evidence,"规则检查.txt"),"PASS\n"+string.Join("\n",checks));
                KitchenChecks.Require(controller!=null && world.stations.Count==16,"runtime kitchen and controller created");
                model.Reset();
                // Test an actual camera ray and the same world target component used by player input.
                Teleport(new Vector3(-3,0,2));
                AimAt(world.stations[Spot.BowlShelf].position+Vector3.up*1.25f);
                FindFocus(); KitchenChecks.Require(focus!=null && focus.spot==Spot.BowlShelf,"camera can select the bowl station");
                float z=world.cat.position.z;
                for(int n=0;n<100;n++) controller.Move(Vector3.forward*.05f);
                KitchenChecks.Require(world.cat.position.z < 3.3f && world.cat.position.z>z,"player collides with workstation instead of walking through it");
                Teleport(new Vector3(-.2f,0,.1f)); yaw=0; pitch=30; MoveCamera(true);
                world.cat.rotation=Quaternion.identity;
                model.held=new Item(Kind.Mixer); Item dropped=model.held;
                DropToFloor(); KitchenChecks.Require(model.held==null && floorItems.Count==1,"floor placement preserves the item");
                AimAt(floorItems[0].transform.position+Vector3.up*.3f); FindFocus();
                KitchenChecks.Require(floorFocus!=null,"floor item can be selected by camera");
                PickFloor(); KitchenChecks.Require(model.held==dropped && floorItems.Count==0,"floor pickup returns the same item");
                model.Reset(); yaw=0; pitch=30; MoveCamera(true);
                RefreshVisuals(true);
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            if(!headless) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"01_厨房与第一单.png")); yield return null; }
            try {
                KitchenChecks.Potato(model); KitchenChecks.Batter(model);
                model.Press(Spot.Pan); model.Press(Spot.BowlShelf);
                model.Tick(16.1f,false); model.Press(Spot.Pan); model.Press(Spot.Stove); model.Work(Spot.Filling,5); model.Press(Spot.Spare);
                RefreshVisuals(true); Teleport(new Vector3(.1f,0,-1.1f)); AimAt(world.stations[Spot.Filling].position+Vector3.up*1.25f);
                FindFocus(); KitchenChecks.Require(focus!=null && focus.spot==Spot.Filling,"camera can select filled pancake");
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            if(!headless) { yield return new WaitForSecondsRealtime(.3f); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"02_实际制作与加料.png")); yield return null; }
            try {
                model.Fold(Spot.Filling); model.Press(Spot.Filling); model.Press(Spot.PlateShelf); model.Press(Spot.PlateShelf); model.Press(Spot.Delivery);
                KitchenChecks.Require(model.served && model.moneyOnTable==100 && model.balance==200,"runtime order delivered with cash still on table");
                model.Press(Spot.Delivery); model.Press(Spot.Delivery);
                KitchenChecks.Require(model.Finished && model.balance==300 && model.stars==5,"runtime first order finished with no duplicate cash");
                reviewOpen=true; model.reviewRead=true; RefreshVisuals(true);
                File.WriteAllText(Path.Combine(evidence,"运行检查.txt"),"PASS\nUnity "+Application.unityVersion+"\nGraphics: "+SystemInfo.graphicsDeviceType+"\nCamera target selection: PASS\nCharacter collision: PASS\nFloor drop and pickup: PASS\nFirst potato pancake: PASS\nDelivered once, collected once: PASS\nBalance: "+model.balance+"\nReview stars: "+model.stars+"\n");
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            if(!headless) { yield return new WaitForSecondsRealtime(.3f); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"03_收款与真实评价.png")); yield return new WaitForSecondsRealtime(.3f); }
            FinishSmoke(true,"Runtime first order smoke passed");
        }
        void Teleport(Vector3 position) { controller.enabled=false; world.cat.position=position; controller.enabled=true; }
        void AimAt(Vector3 point)
        {
            Vector3 forward=point-(world.cat.position+Vector3.up*1.25f); forward.y=0;
            yaw=Quaternion.LookRotation(forward).eulerAngles.y; pitch=12; world.cat.rotation=Quaternion.Euler(0,yaw,0); MoveCamera(true);
            world.cameraView.transform.LookAt(point);
        }
        void FinishSmoke(bool success,string message)
        {
            File.WriteAllText(Path.Combine(EvidenceDirectory,"结果.txt"),(success?"PASS":"FAIL")+"\n"+message);
            if(success) Debug.Log("PROTOTYPE_SMOKE_PASS "+message); else Debug.LogError("PROTOTYPE_SMOKE_FAIL "+message);
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("MeowKitchen.PlaySmoke",false)) {
                UnityEditor.SessionState.SetBool("MeowKitchen.SmokePassed",success);
                UnityEditor.SessionState.SetBool("MeowKitchen.SmokeFinished",true);
                UnityEditor.EditorApplication.isPlaying=false;
                return;
            }
#endif
            Application.Quit(success?0:1);
        }
    }
}
