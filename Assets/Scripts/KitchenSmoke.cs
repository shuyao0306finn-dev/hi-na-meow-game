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
                return i>=0 && i+1<args.Length?args[i+1]:Path.GetFullPath(Path.Combine(Application.dataPath,"../../outputs/第一单试玩_v0.2.1/验证记录"));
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
                // M2-E2：工位数从 18 变成 23（Spot 末尾追加了五张正式模式的台面）。
                // 这里不再写死 18，而是要求「枚举里的每个 Spot 都有实体工位」，
                // 否则新工位没落场景时这条断言仍会绿。
                KitchenChecks.Require(controller!=null && world.stations.Count==(int)Spot.DishSink+1,"runtime kitchen and controller created");
                KitchenChecks.Require(settings.processingSeconds==2 && settings.bakingStageSeconds==8,"scene uses updated two-second processing and unchanged eight-second baking");
                model.Reset();
                // 逐点遍历枚举而不是写死 18 个 Spot：加一个工位就自动纳入相机可达性检查。
                Spot[] route=(Spot[])System.Enum.GetValues(typeof(Spot));
                foreach(Spot stop in route) {
                    StationTarget station=world.stations[stop];
                    Teleport(station.position-station.transform.forward*1.8f);
                    AimAt(station.position+Vector3.up*1.25f); Physics.SyncTransforms(); FindFocus();
                    KitchenChecks.Require(focus!=null && focus.spot==stop,"new layout camera can select "+stop);
                }
                StationTarget bowlStation=world.stations[Spot.BowlShelf];
                Vector3 approach=bowlStation.position-bowlStation.transform.forward*1.8f;
                Teleport(approach); AimAt(bowlStation.position+Vector3.up*1.25f); Physics.SyncTransforms();
                FindFocus(); KitchenChecks.Require(focus!=null && focus.spot==Spot.BowlShelf,"camera can select bowl at its new map position");
                float distance=FlatDistance(world.cat.position,bowlStation.position);
                Vector3 toward=(bowlStation.position-world.cat.position).normalized;
                for(int n=0;n<100;n++) controller.Move(toward*.05f);
                float stopped=FlatDistance(world.cat.position,bowlStation.position);
                KitchenChecks.Require(stopped>.7f && stopped<distance-.2f,"workstation blocks player movement");
                Teleport(KitchenWorld.StartPosition); world.cat.rotation=Quaternion.identity;
                model.held=new Item(Kind.Mixer); Item dropped=model.held;
                DropToFloor(); KitchenChecks.Require(model.held==null && floorItems.Count==1 && model.onFloor.Count==1,"floor placement keeps ownership");
                AimAt(floorItems[0].transform.position+Vector3.up*.3f); Physics.SyncTransforms(); FindFocus();
                KitchenChecks.Require(floorFocus!=null,"floor item is selectable");
                PickFloor(); KitchenChecks.Require(model.held==dropped && floorItems.Count==0 && model.onFloor.Count==0,"same floor item can be recovered");
                model.Reset(); Teleport(KitchenWorld.StartPosition); yaw=0; pitch=30; MoveCamera(true); RefreshVisuals(true);
                if(!headless) CaptureLayout(Path.Combine(evidence,"00_按手绘调整后的厨房俯视.png"));
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            if(!headless) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"01_厨房与第一单.png")); yield return null; }
            try {
                KitchenChecks.Potato(model); KitchenChecks.Batter(model);
                model.Press(Spot.Pan); model.Press(Spot.BowlShelf); model.Tick(16.1f,false);
                Item cookedCake=model.pan; model.Press(Spot.Pan);
                KitchenChecks.Require(model.held==cookedCake && model.pan==null && model.At(Spot.Filling)==null,"pan output is in player's hand");
                Teleport(world.stations[Spot.Pan].position+Vector3.left*1.8f); AimAt(world.stations[Spot.Pan].position+Vector3.up*1.25f);
                RefreshVisuals(true);
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            if(!headless) { yield return new WaitForSecondsRealtime(.3f); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"02_出锅后拿在手上.png")); yield return null; }
            try {
                Item cake=model.held;
                Teleport(KitchenWorld.StartPosition); world.cat.rotation=Quaternion.identity;
                DropToFloor(); KitchenChecks.Require(floorItems.Count==1 && floorItems[0].item==cake,"loose pancake can be put on ground");
                AimAt(floorItems[0].transform.position+Vector3.up*.3f); Physics.SyncTransforms(); FindFocus();
                KitchenChecks.Require(floorFocus!=null,"loose floor pancake can be targeted");
                model.Press(Spot.Stove); model.WorkPlate(floorFocus.item,settings.processingSeconds);
                KitchenChecks.Require(cake.fillings==0 && !model.FoldPlate(floorFocus.item),"loose floor pancake rejects filling and folding");
                model.Press(Spot.Stove); PickFloor();
                KitchenChecks.Require(model.held==cake && model.onFloor.Count==0,"ground pancake can be picked up without being lost");
                model.Press(Spot.Filling); model.Press(Spot.Stove); model.Work(Spot.Filling,settings.processingSeconds);
                KitchenChecks.Require(cake.fillings==0 && !model.Fold(Spot.Filling),"loose table pancake rejects filling and folding");
                model.Press(Spot.Stove); model.Press(Spot.Filling); model.Press(Spot.PlateShelf);
                Item plate=model.At(Spot.PlateShelf);
                KitchenChecks.Require(plate.cakes.Count==1 && plate.cakes[0]==cake && cake.kind==Kind.OpenCake,"same pancake moved from ground and table into plate");
                model.Press(Spot.Stove); model.Work(Spot.PlateShelf,settings.processingSeconds); model.Press(Spot.Spare);
                KitchenChecks.Require(cake.fillings==1,"plated pancake accepts filling after two seconds");
                StationTarget plateStation=world.stations[Spot.PlateShelf];
                Teleport(plateStation.position-plateStation.transform.forward*1.8f); AimAt(plateStation.position+Vector3.up*1.25f);
                Physics.SyncTransforms(); FindFocus(); KitchenChecks.Require(focus!=null && focus.spot==Spot.PlateShelf,"plated pancake can be selected in the new layout");
                RefreshVisuals(true);
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            if(!headless) { yield return new WaitForSecondsRealtime(.3f); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"03_装进方盘后加料.png")); yield return null; }
            try {
                model.Fold(Spot.PlateShelf); model.Press(Spot.PlateShelf); model.Press(Spot.Delivery);
                KitchenChecks.Require(model.served && model.moneyOnTable==100 && model.balance==200,"plated folded cake delivered, cash stays on table");
                model.Press(Spot.Delivery);
                KitchenChecks.Require(model.Finished && model.balance==300 && model.stars==5,"first order still settles correctly without duplicate income");
                model.Press(Spot.Delivery);
                KitchenChecks.Require(model.balance==300 && model.book.index==1 && !model.settled,"cash collected once, then the next customer steps up");
                reviewOpen=true; model.reviewRead=true; RefreshVisuals(true);
                File.WriteAllText(Path.Combine(evidence,"运行检查.txt"),"PASS\nUnity "+Application.unityVersion+"\nGraphics: "+SystemInfo.graphicsDeviceType+"\nUpdated scene processing: 2 seconds\nBaking stage: 8 seconds (unchanged)\nNew layout: "+((int)Spot.DishSink+1)+" workstation camera targets PASS\nPlayer collision: PASS\nPan output in hand: PASS\nLoose floor/table cake cannot fill or fold: PASS\nGround/table/plate transfers preserve cake: PASS\nOnly plated cake accepts filling and folding: PASS\nFirst order delivery and one-time collection: PASS\nBalance: "+model.balance+"\nReview stars: "+model.stars+"\n");
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            // M1-D1b：加工管线泛化必须在真机场景里也成立，不只是纯数据层。
            try {
                model.Reset();
                float ps=settings.processingSeconds;
                string[] stages=new string[11];
                // 火腿：菜板切碎
                model.slots[Spot.Board]=new Item(Kind.Ham);
                KitchenChecks.Require(model.CanHold(Spot.Board),"counter accepts ham for chopping");
                KitchenChecks.Require(model.WorkName(Spot.Board)=="切火腿碎","ham verb comes from the ingredient table");
                model.Work(Spot.Board,ps-.01f);
                KitchenChecks.Require(model.At(Spot.Board).kind==Kind.Ham,"ham is not chopped before two seconds");
                model.Work(Spot.Board,.01f);
                KitchenChecks.Require(model.At(Spot.Board).kind==Kind.ChoppedHam,"ham becomes chopped after two seconds");
                stages[0]="ham chopped in 2s: PASS";
                // 巧克力：菜板切碎
                model.slots[Spot.Board]=new Item(Kind.Chocolate);
                model.Work(Spot.Board,ps);
                KitchenChecks.Require(model.At(Spot.Board).kind==Kind.ChoppedChocolate,"chocolate becomes chopped after two seconds");
                stages[1]="chocolate chopped in 2s: PASS";
                // 炒锅只认土豆
                model.slots[Spot.Stove]=new Item(Kind.ChoppedHam);
                KitchenChecks.Require(!model.CanHold(Spot.Stove),"stove rejects ham; only potato has a fry step");
                KitchenChecks.Require(model.At(Spot.Stove).kind==Kind.ChoppedHam,"stove leaves ham untouched");
                stages[2]="stove rejects non-potato: PASS";
                // 奶油：面糊台打发 → 装罐台装罐
                model.slots[Spot.Stove]=null;
                model.slots[Spot.Mixing]=new Item(Kind.CreamBottle); model.held=new Item(Kind.Mixer);
                KitchenChecks.Require(model.CanHold(Spot.Mixing),"mixing counter whips cream when holding the mixer");
                KitchenChecks.Require(model.WorkName(Spot.Mixing)=="打发淡奶油","cream verb comes from the ingredient table");
                model.Work(Spot.Mixing,ps);
                KitchenChecks.Require(model.At(Spot.Mixing).kind==Kind.WhippedCream,"cream becomes whipped after two seconds");
                model.held=null; model.Press(Spot.Mixing);
                KitchenChecks.Require(model.held!=null && model.held.kind==Kind.WhippedCream,"whipped cream can be picked up");
                KitchenChecks.Require(model.Press(Spot.Filling2),"jar station accepts whipped cream");
                KitchenChecks.Require(model.held.kind==Kind.CreamJar && model.held.stock==5,"cream becomes a five-serving jar");
                stages[3]="cream whipped then jarred: PASS";
                // 罐类加料递减
                model.slots[Spot.PlateShelf]=new Item(Kind.Plate);
                model.slots[Spot.PlateShelf].cakes.Add(new Item(Kind.OpenCake));
                model.Work(Spot.PlateShelf,ps);
                KitchenChecks.Require(model.slots[Spot.PlateShelf].cakes[0].contents.Count==1 && model.held.kind==Kind.CreamJar && model.held.stock==4,"jar loses one serving, stays a jar");
                stages[4]="jar serving decrements: PASS";
                // 面糊与奶油共用工位不互吞
                model.Reset();
                model.slots[Spot.Mixing]=new Item(Kind.WetBowl); model.held=new Item(Kind.CreamBottle);
                KitchenChecks.Require(!model.CanHold(Spot.Mixing),"cream cannot occupy a mixing counter already holding batter mix");
                model.held=new Item(Kind.Mixer);
                KitchenChecks.Require(model.CanHold(Spot.Mixing) && model.WorkName(Spot.Mixing)=="搅拌面糊","batter mixing still wins when the mixer is held");
                stages[5]="mixing counter does not swallow: PASS";
                // 生料不能直接上饼
                model.slots[Spot.PlateShelf]=new Item(Kind.Plate);
                model.slots[Spot.PlateShelf].cakes.Add(new Item(Kind.OpenCake));
                model.held=new Item(Kind.Potato);
                KitchenChecks.Require(!model.CanWorkPlate(model.slots[Spot.PlateShelf]),"raw potato cannot be added straight onto a cake");
                model.held=new Item(Kind.CreamBottle);
                KitchenChecks.Require(!model.CanWorkPlate(model.slots[Spot.PlateShelf]),"unwhipped cream cannot be added straight onto a cake");
                stages[6]="raw materials rejected on plate: PASS";
                // 六种食材的 ready 形态都能加料
                int ready=0;
                foreach(IngredientDef def in Ingredients.All) {
                    var item=new Item(def.readyKind); item.stock=def.jarStock;
                    model.held=item;
                    if(model.CanWorkPlate(model.slots[Spot.PlateShelf])) ready++;
                }
                KitchenChecks.Require(ready==6,"all six prepared ingredients can top a cake, got "+ready);
                stages[7]="all six prepared ingredients accepted: PASS";
                // 货架余量各算各的
                model.Reset();
                int before; model.shelfStock.TryGetValue(Ingredient.Potato,out before);
                model.Press(Spot.PotatoShelf); model.Press(Spot.Trash);
                int afterHam; model.shelfStock.TryGetValue(Ingredient.Ham,out afterHam);
                KitchenChecks.Require(model.potatoStock==before-1 && afterHam==before,"shelf stock is per ingredient");
                stages[8]="per-ingredient shelf stock: PASS";
                // M1-D1c：加料目标锁死「第一份未对折的饼」，折完一份后自动指向下一份。
                model.Reset();
                var twoCakes=new Item(Kind.Plate);
                twoCakes.cakes.Add(new Item(Kind.OpenCake)); twoCakes.cakes.Add(new Item(Kind.OpenCake));
                model.slots[Spot.PlateShelf]=twoCakes;
                KitchenChecks.Require(KitchenModel.TargetIndex(twoCakes)==1,"two-cake plate targets the first unfolded cake");
                KitchenChecks.Require(KitchenModel.TargetIndex(new Item(Kind.Plate))==0,"empty plate has no filling target");
                model.held=new Item(Kind.CookedPotato);
                model.Work(Spot.PlateShelf,ps);
                KitchenChecks.Require(twoCakes.cakes[0].contents.Count==1 && twoCakes.cakes[1].contents.Count==0,"filling lands on the first cake only");
                model.held=new Item(Kind.CookedPotato);   // 上一份料已变成空碗，重新拿一份才看得到下一份的标签
                KitchenChecks.Require(model.WorkName(Spot.PlateShelf).Contains("第 1 份"),"label keeps pointing at the first unfolded cake");
                model.held=new Item(Kind.SmallBowl);
                KitchenChecks.Require(model.Fold(Spot.PlateShelf),"first unfolded cake can fold");
                KitchenChecks.Require(twoCakes.cakes[0].kind==Kind.FoldedCake && KitchenModel.TargetIndex(twoCakes)==2,"target advances to the second cake");
                model.held=new Item(Kind.CookedPotato);
                KitchenChecks.Require(model.WorkName(Spot.PlateShelf).Contains("第 2 份"),"label advances to the second cake");
                model.held=new Item(Kind.SmallBowl);
                KitchenChecks.Require(model.Fold(Spot.PlateShelf) && twoCakes.cakes[1].kind==Kind.FoldedCake,"second cake folds after the first");
                KitchenChecks.Require(KitchenModel.TargetIndex(twoCakes)==0,"no target left once both cakes are folded");
                model.held=new Item(Kind.CookedPotato);
                KitchenChecks.Require(model.AddFillingReason(twoCakes)=="盘里的饼都折好了，不能再加料。","folded plate explains why filling is refused");
                stages[9]="filling targets first unfolded cake: PASS";
                // 重复加同一种料只提醒，不硬拦（M0 冻结断言要求同一份饼可连加两次）
                model.Reset();
                var dupPlate=new Item(Kind.Plate); dupPlate.cakes.Add(new Item(Kind.OpenCake));
                model.slots[Spot.PlateShelf]=dupPlate; model.held=new Item(Kind.CookedPotato);
                KitchenChecks.Require(model.DuplicateWarning(dupPlate)==null,"first helping has no duplicate warning");
                model.Work(Spot.PlateShelf,ps);
                KitchenChecks.Require(dupPlate.cakes[0].fillings==1,"first helping landed on the cake");
                model.held=new Item(Kind.CookedPotato);
                KitchenChecks.Require(model.CanWorkPlate(dupPlate),"duplicate filling is allowed, not blocked");
                KitchenChecks.Require(model.DuplicateWarning(dupPlate)!=null && model.DuplicateWarning(dupPlate).Contains("已经有"),"second helping warns about the duplicate");
                model.Work(Spot.PlateShelf,ps);
                KitchenChecks.Require(dupPlate.cakes[0].fillings==2,"duplicate filling still lands, M0 frozen assertions rely on it");
                stages[10]="duplicate filling warns but stays allowed: PASS";
                model.Reset();
                File.WriteAllText(Path.Combine(evidence,"加工管线检查.txt"),"PASS\n"+string.Join("\n",stages)+"\nWorkstation count: "+world.stations.Count+"\nProcessing seconds: "+ps);
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            // M1-D2a：三单串行必须在真机场景里也成立（纯数据层以外再验一次）。
            try {
                model.Reset();
                var orderStages=new System.Collections.Generic.List<string>();
                int[] pays={100,160,240};
                for(int i=0;i<Orders.All.Length;i++) {
                    OrderDef order=model.book.Current;
                    KitchenChecks.Require(order!=null && order.id==Orders.All[i].id,"scene order sequence follows the ledger");
                    Item servedPlate=KitchenChecks.Make(model,order);
                    KitchenChecks.Deliver(model,servedPlate);
                    KitchenChecks.Require(model.served && model.moneyOnTable==pays[i],"scene delivery leaves the order's own price");
                    KitchenChecks.Require(!model.book.Done,"next customer waits until the cash is collected");
                    int before=model.balance;
                    KitchenChecks.Cash(model);
                    KitchenChecks.Require(model.balance==before+pays[i] && model.moneyOnTable==0,"scene cash collected once for "+order.id);
                    KitchenChecks.Require(model.book.index==i+1 || model.book.Done,"book advances after cash");
                    orderStages.Add(order.id+" delivered and settled: PASS ("+pays[i]+" 小鱼干)");
                }
                KitchenChecks.Require(model.AllOrdersDone && model.balance==200+100+160+240,"three orders settle in sequence in the real scene");
                KitchenChecks.Require(!model.Press(Spot.Delivery) && model.book.Done,"no next-day entry after the last order");
                orderStages.Add("three-order sequence with 100/160/240: PASS");
                orderStages.Add("no next-day entry after the last order: PASS");
                model.Reset();
                File.WriteAllText(Path.Combine(evidence,"订单序列检查.txt"),"PASS\n"+string.Join("\n",orderStages));
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            // M1-D2c：评价页读的必须是「刚交付那一单」。收钱后 book 前进、served 复位，
            // 读 book.Current 就会把下一位顾客的名字挂到上一单的评语上。
            try {
                model.Reset();
                var hudStages=new System.Collections.Generic.List<string>();
                Item hudPlate=KitchenChecks.Make(model,model.book.Current);
                KitchenChecks.Deliver(model,hudPlate);
                KitchenChecks.Require(model.rated!=null && model.rated.id=="ORDER-01","review is pinned to the delivered order");
                hudStages.Add("review names the delivered customer: PASS ("+model.rated.customer+")");
                KitchenChecks.Cash(model);
                KitchenChecks.Require(model.rated!=null && model.rated.id=="ORDER-01","cash keeps the review on the delivered order");
                KitchenChecks.Require(model.book.Current!=null && model.book.Current.id=="ORDER-02" && model.rated!=model.book.Current,"the review never follows the next customer");
                hudStages.Add("next customer does not steal the review: PASS ("+model.book.Current.customer+")");
                KitchenChecks.Require(model.book.Current.RequestLine().Contains("火腿") && model.book.Current.RequestLine().Contains("肉松"),"order card request line comes from the ledger");
                hudStages.Add("order card request line: "+model.book.Current.RequestLine());
                model.Reset();
                File.WriteAllText(Path.Combine(evidence,"文案与订单卡检查.txt"),"PASS\n"+string.Join("\n",hudStages));
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            if(!headless) { yield return new WaitForSecondsRealtime(.3f); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"05_六种食材加工.png")); yield return null; }
            FinishSmoke(true,"v0.2.4 order card and review text follow the ledger");
        }
        void Teleport(Vector3 position) { controller.enabled=false; world.cat.position=position; controller.enabled=true; }
        void AimAt(Vector3 point)
        {
            Vector3 forward=point-(world.cat.position+Vector3.up*1.3f); forward.y=0;
            yaw=Quaternion.LookRotation(forward).eulerAngles.y; pitch=32; world.cat.rotation=Quaternion.Euler(0,yaw,0); MoveCamera(true);
            world.cameraView.transform.LookAt(point);
        }
        void CaptureLayout(string path)
        {
            var cameraObject=new GameObject("Layout evidence camera"); var overhead=cameraObject.AddComponent<Camera>();
            overhead.orthographic=true; overhead.orthographicSize=6.5f; overhead.aspect=1.5f;
            overhead.transform.position=new Vector3(.5f,20,0); overhead.transform.rotation=Quaternion.Euler(90,0,0);
            overhead.clearFlags=CameraClearFlags.SolidColor; overhead.backgroundColor=world.cream; overhead.farClipPlane=50;
            var labels=UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None);
            var rotations=new Quaternion[labels.Length]; var scales=new Vector3[labels.Length];
            var visible=new bool[labels.Length];
            RenderTexture previous=RenderTexture.active;
            var target=new RenderTexture(1800,1200,24); var image=new Texture2D(1800,1200,TextureFormat.RGB24,false);
            try {
                for(int i=0;i<labels.Length;i++) {
                    rotations[i]=labels[i].transform.rotation; scales[i]=labels[i].transform.localScale;
                    visible[i]=labels[i].GetComponent<Renderer>().enabled;
                    if(!labels[i].GetComponent<FaceCamera>()) labels[i].GetComponent<Renderer>().enabled=false;
                    labels[i].transform.rotation=overhead.transform.rotation; labels[i].transform.localScale=Vector3.one*2;
                }
                overhead.targetTexture=target; overhead.Render(); RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1800,1200),0,0); image.Apply(); File.WriteAllBytes(path,image.EncodeToPNG());
            } finally {
                for(int i=0;i<labels.Length;i++) { labels[i].transform.rotation=rotations[i]; labels[i].transform.localScale=scales[i]; labels[i].GetComponent<Renderer>().enabled=visible[i]; }
                RenderTexture.active=previous; overhead.targetTexture=null; target.Release(); Destroy(target); Destroy(image); Destroy(cameraObject);
            }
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
