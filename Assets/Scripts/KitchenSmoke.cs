using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
            var captureRecords=new List<SmokeCaptureRecord>();
            var ingredientFixtures=new List<SmokeIngredientFixture>();
            try {
                var checks=KitchenChecks.Run();
                File.WriteAllText(Path.Combine(evidence,"规则检查.txt"),"PASS\n"+string.Join("\n",checks));
                // M2-E2：工位数从 18 变成 23（Spot 末尾追加了五张正式模式的台面）。
                // 这里不再写死 18，而是要求「枚举里的每个 Spot 都有实体工位」，
                // 否则新工位没落场景时这条断言仍会绿。
                KitchenChecks.Require(controller!=null && world.stations.Count==(int)Spot.DishSink+1,"runtime kitchen and controller created");
                SceneStationBinding[] sceneBindings=FindObjectsOfType<SceneStationBinding>();
                KitchenChecks.Require(sceneBindings.Length==(int)Spot.DishSink+1,"FirstOrder lists every station binding");
                int identifiedBindings=0;
                foreach(SceneStationBinding binding in sceneBindings) {
                    if(!binding.identified) continue;
                    identifiedBindings++;
                    StationTarget target=world.stations[binding.spot];
                    KitchenChecks.Require(Vector3.Distance(target.position,binding.transform.position)<.01f,
                        "scene position applied to "+binding.spot);
                    KitchenChecks.Require(Vector3.Distance(target.GetComponent<BoxCollider>().size,binding.interactionSize)<.01f,
                        "scene interaction size applied to "+binding.spot);
                }
                KitchenChecks.Require(identifiedBindings==8,"eight verified art stations, others pending");
                KitchenChecks.Require(world.catVisual && world.catVisual.GetComponentsInChildren<SphereCollider>().Length==3,
                    "new scene cat and its three cloth colliders are present");
                GameObject art=GameObject.Find("Artist kitchen scene");
                KitchenChecks.Require(art!=null,"new kitchen art is present");
                int artWalls=0;
                foreach(Transform child in art.transform) if(child.name.StartsWith("wall")) artWalls++;
                KitchenChecks.Require(artWalls>=30 && art.transform.Find("wall (33)"),
                    "artist walls and ceiling remain in FirstOrder");
                Cloth[] cloths=art.GetComponentsInChildren<Cloth>();
                KitchenChecks.Require(cloths.Length==15,"all fifteen kitchen cloth panels are present");
                foreach(Cloth cloth in cloths)
                    KitchenChecks.Require(cloth.sphereColliders.Length==3,"cloth is linked to the player cat");
                KitchenChecks.Require(settings.processingSeconds==2 && settings.bakingStageSeconds==8,"scene uses updated two-second processing and unchanged eight-second baking");
                model.Reset();
                // 逐点遍历枚举而不是写死 18 个 Spot：加一个工位就自动纳入相机可达性检查。
                Spot[] route=(Spot[])System.Enum.GetValues(typeof(Spot));
                foreach(Spot stop in route) {
                    StationTarget station=world.stations[stop];
                    // Pending stations still use graybox positions. Try each open
                    // aisle instead of assuming their old facing fits the art.
                    Vector3[] approaches={-station.transform.forward, station.transform.forward,
                        -station.transform.right, station.transform.right};
                    foreach(Vector3 direction in approaches) {
                        Teleport(station.position+direction*1.8f);
                        AimAt(station.position+Vector3.up*1.25f); Physics.SyncTransforms(); FindFocus();
                        if(focus!=null && focus.spot==stop) break;
                    }
                    if(focus==null || focus.spot!=stop) {
                        Ray debugRay=world.cameraView.ViewportPointToRay(new Vector3(.5f,.5f));
                        string hitName=Physics.Raycast(debugRay,out RaycastHit debugHit,9,~(1<<2),QueryTriggerInteraction.Collide)
                            ? debugHit.collider.name : "none";
                        KitchenChecks.Require(false,"new layout camera can select "+stop+
                            " hit="+hitName+" camera="+world.cameraView.transform.position+
                            " station="+station.position);
                    }
                }
                StationTarget bowlStation=world.stations[Spot.BowlShelf];
                Vector3 approach=bowlStation.position-bowlStation.transform.forward*1.8f;
                Teleport(approach); AimAt(bowlStation.position+Vector3.up*1.25f); Physics.SyncTransforms();
                FindFocus(); KitchenChecks.Require(focus!=null && focus.spot==Spot.BowlShelf,"camera can select bowl at its new map position");
                Transform replacementPot=world.kitchenArtRoot.Find("pot_B (2)");
                Transform oldBowl=world.kitchenArtRoot.Find("bowl");
                KitchenChecks.Require(replacementPot && !replacementPot.gameObject.activeSelf &&
                    oldBowl && !oldBowl.gameObject.activeSelf,
                    "the imported display bowls are hidden so the playable bowl can disappear when picked up");
                Transform playableBowl=null;
                foreach(Transform visual in world.viewRoot)
                    if(visual.Find("Bowl") && Vector3.Distance(visual.position,bowlStation.position)<.01f)
                        playableBowl=visual;
                KitchenChecks.Require(playableBowl && selectedModelRenderers.Count==0 && highlight.gameObject.activeSelf,
                    "the playable bowl sits in the BowlShelf outline");
                if(!headless) CaptureFocusedArt(Path.Combine(evidence,"00_铁盆模型高亮.png"),
                    playableBowl.position+new Vector3(-1.3f,1.15f,1.8f),
                    playableBowl.position+Vector3.up*.12f);
                float distance=FlatDistance(world.cat.position,bowlStation.position);
                Vector3 toward=(bowlStation.position-world.cat.position).normalized;
                for(int n=0;n<100;n++) controller.Move(toward*.05f);
                float stopped=FlatDistance(world.cat.position,bowlStation.position);
                KitchenChecks.Require(stopped>.5f && stopped<distance-.2f,
                    "workstation blocks player movement distance="+distance+" stopped="+stopped+
                    " cat="+world.cat.position);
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
            if(!headless) {
                string path=Path.Combine(evidence,"ui-01_厨房与第一单.png");
                var capture=new SmokeCaptureAttempt();
                yield return CaptureSmokeScreenshotGuarded(path,capture);
                captureRecords.Add(capture.Record("ui-01_厨房与第一单.png","初始厨房全景；第一单待接待，真实 3D 厨房状态，无屏幕 UI"));
                if(capture.error!=null) {
                    string manifestError;
                    TryWriteSmokeEvidenceManifest(evidence,captureRecords,ingredientFixtures,false,out manifestError);
                    FinishSmoke(false,CaptureFailure(capture,manifestError)); yield break;
                }
            }
            try {
                KitchenChecks.Potato(model); KitchenChecks.Batter(model);
                model.Press(Spot.Pan); model.Press(Spot.BowlShelf); model.Tick(16.1f,false);
                Item cookedCake=model.pan; model.Press(Spot.Pan);
                KitchenChecks.Require(model.held==cookedCake && model.pan==null && model.At(Spot.Filling)==null,"pan output is in player's hand");
                Teleport(world.stations[Spot.Pan].position+Vector3.left*1.8f); AimAt(world.stations[Spot.Pan].position+Vector3.up*1.25f);
                Physics.SyncTransforms(); FindFocus();
                KitchenChecks.Require(focus!=null && focus.spot==Spot.Pan,"pan remains selectable from the aisle");
                KitchenChecks.Require(selectedModelRenderers.Count==6 && !highlight.gameObject.activeSelf,
                    "both pan models and both burners are highlighted as whole meshes");
                KitchenChecks.Require(!world.kitchenArtRoot.Find("pot_B (2)").GetComponent<Renderer>()
                    .sharedMaterial.name.Contains("selected"),"the pot returns to its original material after focus moves");
                if(!headless) CaptureFocusedArt(Path.Combine(evidence,"02_蛋烘糕双锅模型高亮.png"),
                    world.stations[Spot.Pan].position+new Vector3(-1.5f,1.5f,2.2f),
                    world.stations[Spot.Pan].position+Vector3.up*.75f);
                RefreshVisuals(true);
            } catch(Exception e) { failure=e.ToString(); }
            if(failure!=null) { FinishSmoke(false,failure); yield break; }
            if(!headless) {
                string path=Path.Combine(evidence,"ui-02_出锅后拿在手上.png");
                var capture=new SmokeCaptureAttempt();
                yield return new WaitForSecondsRealtime(.3f);
                yield return CaptureSmokeScreenshotGuarded(path,capture);
                captureRecords.Add(capture.Record("ui-02_出锅后拿在手上.png","熟饼已出锅并位于玩家手持锚点；镜头对准烘饼锅，无屏幕 UI"));
                if(capture.error!=null) {
                    string manifestError;
                    TryWriteSmokeEvidenceManifest(evidence,captureRecords,ingredientFixtures,false,out manifestError);
                    FinishSmoke(false,CaptureFailure(capture,manifestError)); yield break;
                }
            }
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
            if(!headless) {
                string path=Path.Combine(evidence,"ui-03_装进方盘后加料.png");
                var capture=new SmokeCaptureAttempt();
                yield return new WaitForSecondsRealtime(.3f);
                yield return CaptureSmokeScreenshotGuarded(path,capture);
                captureRecords.Add(capture.Record("ui-03_装进方盘后加料.png","同一份饼进入白色方盘并完成加料；镜头对准装盘台，无屏幕 UI"));
                if(capture.error!=null) {
                    string manifestError;
                    TryWriteSmokeEvidenceManifest(evidence,captureRecords,ingredientFixtures,false,out manifestError);
                    FinishSmoke(false,CaptureFailure(capture,manifestError)); yield break;
                }
            }
            try {
                model.Fold(Spot.PlateShelf); model.Press(Spot.PlateShelf); model.Press(Spot.Delivery);
                KitchenChecks.Require(model.served && model.moneyOnTable==100 && model.balance==200,"plated folded cake delivered, cash stays on table");
                model.Press(Spot.Delivery);
                KitchenChecks.Require(model.Finished && model.balance==300 && model.stars==5,"first order still settles correctly without duplicate income");
                model.Press(Spot.Delivery);
                KitchenChecks.Require(model.balance==300 && model.book.index==1 && !model.settled,"cash collected once, then the next customer steps up");
                // V3 黑盒豁免（ADR-001 I-03）：旧烟测直接打开平板「评价」页，再置 model.reviewRead=true，
                // 为 05 取证保留；不得改写成“UI 可见才清未读”，也不得据此声称 V3 已被 UI 层覆盖。
                tablet.OpenApp(TabletApp.Reviews); model.reviewRead=true; RefreshVisuals(true);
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
            if(!headless) {
                CameraViewSnapshot cameraBefore=null; GameObject fixtureLabels=null; SmokeLabelVisibility labelsBefore=null;
                Vector3 catBefore=world.cat.position;
                try {
                    cameraBefore=CaptureCameraViewSnapshot();
                    labelsBefore=HideExistingWorldLabels();
                    fixtureLabels=PrepareIngredientEvidenceFixture(ingredientFixtures);
                } catch(Exception e) { failure="ui-05 fixture: "+e; }
                if(failure!=null) {
                    Teleport(catBefore);
                    RestoreCameraViewSnapshot(cameraBefore);
                    if(fixtureLabels!=null) Destroy(fixtureLabels);
                    RestoreWorldLabelVisibility(labelsBefore);
                    string manifestError;
                    TryWriteSmokeEvidenceManifest(evidence,captureRecords,ingredientFixtures,false,out manifestError);
                    FinishSmoke(false,CaptureFailureWithManifest(failure,manifestError)); yield break;
                }
                string path=Path.Combine(evidence,"ui-05_六种食材加工.png");
                var capture=new SmokeCaptureAttempt();
                yield return new WaitForSecondsRealtime(.3f);
                // 等字形网格生成后检查完整边界；共享捕获还会跨一帧，因此捕获后再次检查。
                try {
                    AlignIngredientEvidenceLabels(ingredientFixtures);
                    FitIngredientEvidenceCameraToBounds(ingredientFixtures);
                    AssertIngredientEvidenceCanSeeAll(ingredientFixtures);
                }
                catch(Exception e) { capture.error=e; }
                if(capture.error==null) yield return CaptureSmokeScreenshotGuarded(path,capture);
                if(capture.error==null) {
                    try { AssertIngredientEvidenceCanSeeAll(ingredientFixtures); }
                    catch(Exception e) { capture.error=e; }
                }
                captureRecords.Add(capture.Record("ui-05_六种食材加工.png","南侧六个真实旧台面集中展示六种 readyKind 成品；成品名称与实际份数正向标注，无屏幕 UI"));
                Teleport(catBefore);
                RestoreCameraViewSnapshot(cameraBefore);
                if(fixtureLabels!=null) Destroy(fixtureLabels);
                RestoreWorldLabelVisibility(labelsBefore);
                if(capture.error!=null) {
                    string manifestError;
                    TryWriteSmokeEvidenceManifest(evidence,captureRecords,ingredientFixtures,false,out manifestError);
                    FinishSmoke(false,CaptureFailure(capture,manifestError)); yield break;
                }
                string writeError;
                if(!TryWriteSmokeEvidenceManifest(evidence,captureRecords,ingredientFixtures,true,out writeError)) {
                    FinishSmoke(false,"ui evidence manifest: "+writeError); yield break;
                }
            }
            FinishSmoke(true,"v0.2.4 order card and review text follow the ledger");
        }
        void Teleport(Vector3 position) { controller.enabled=false; world.cat.position=position; controller.enabled=true; }
        void AimAt(Vector3 point)
        {
            Vector3 forward=point-(world.cat.position+Vector3.up*1.3f); forward.y=0;
            yaw=Quaternion.LookRotation(forward).eulerAngles.y; pitch=32; world.cat.rotation=Quaternion.Euler(0,yaw,0); MoveCamera(true);
            world.cameraView.transform.LookAt(point);
        }

        sealed class SmokeCaptureAttempt
        {
            public Exception error;
            public int canvasCount, width, height;
            public bool canvasesRestored;
            public SmokeCaptureRecord Record(string filename,string semantic)
            {
                return new SmokeCaptureRecord {
                    filename=filename, semantic=semantic, width=width, height=height,
                    canvasCount=canvasCount, canvasesRestored=canvasesRestored, error=error
                };
            }
        }

        sealed class SmokeCaptureRecord
        {
            public string filename, semantic;
            public int width, height, canvasCount;
            public bool canvasesRestored;
            public Exception error;
        }

        sealed class SmokeIngredientFixture
        {
            public IngredientDef def;
            public Item item;
            public Spot spot;
            public int servings;
            public string generationMode;
            public Transform visual;
            public TextMesh label;
            public string labelText;
            public Rect itemViewport, labelViewport;
            public bool framingChecked;
        }

        sealed class CameraViewSnapshot
        {
            public Vector3 position;
            public Quaternion rotation;
            public bool orthographic;
            public float orthographicSize, farClipPlane;
        }

        sealed class SmokeLabelVisibility
        {
            public TextMesh[] labels;
            public bool[] enabled;
        }

        IEnumerator CaptureSmokeScreenshotGuarded(string path,SmokeCaptureAttempt outcome)
        {
            Canvas[] canvases=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            bool[] enabledBefore=new bool[canvases.Length];
            for(int i=0;i<canvases.Length;i++) enabledBefore[i]=canvases[i].enabled;
            outcome.canvasCount=canvases.Length;

            // 手动推进内层 IEnumerator，避开 C# 不允许在带 catch 的 try 中 yield 的限制。
            IEnumerator capture=CaptureWorldScreenshot(path);
            while(true) {
                bool moved;
                try { moved=capture.MoveNext(); }
                catch(Exception e) { outcome.error=e; break; }
                if(!moved) break;
                yield return capture.Current;
            }

            outcome.canvasesRestored=canvases.Length>0;
            for(int i=0;i<canvases.Length;i++) {
                if(canvases[i]==null || canvases[i].enabled!=enabledBefore[i]) outcome.canvasesRestored=false;
            }
            if(outcome.error==null && canvases.Length==0) outcome.error=new InvalidOperationException("no Canvas was present to verify screenshot UI isolation");
            if(outcome.error==null && !outcome.canvasesRestored) outcome.error=new InvalidOperationException("Canvas enabled states were not restored after screenshot: "+path);
            if(outcome.error!=null) yield break;

            try {
                if(!File.Exists(path)) throw new InvalidOperationException("screenshot file missing: "+path);
                byte[] png=File.ReadAllBytes(path);
                if(png.Length==0) throw new InvalidOperationException("screenshot file is empty: "+path);
                var decoded=new Texture2D(2,2,TextureFormat.RGBA32,false);
                try {
                    if(!decoded.LoadImage(png,true)) throw new InvalidOperationException("cannot decode screenshot PNG: "+path);
                    outcome.width=decoded.width; outcome.height=decoded.height;
                    if(outcome.width<=0 || outcome.height<=0) throw new InvalidOperationException("invalid screenshot dimensions: "+path);
                } finally { Destroy(decoded); }
            } catch(Exception e) { outcome.error=e; }
        }

        GameObject PrepareIngredientEvidenceFixture(List<SmokeIngredientFixture> fixtures)
        {
            fixtures.Clear();
            foreach(IngredientDef def in Ingredients.All) {
                Item item=KitchenChecks.Prepared(model,def.id);
                Ingredient mapped;
                KitchenChecks.Require(item!=null && Ingredients.TryFromKind(item.kind,out mapped) && mapped==def.id,
                    "ui-05 item maps back to "+def.id);
                KitchenChecks.Require(item.kind==def.readyKind,"ui-05 reaches readyKind "+def.readyKind+" for "+def.id);
                if(KitchenModel.IsJar(item.kind)) KitchenChecks.Require(item.stock==def.jarStock,"ui-05 full jar stock for "+def.id);
                else KitchenChecks.Require(item.stock==0 && def.jarStock==1,"ui-05 one-serving bowl for "+def.id);
                fixtures.Add(new SmokeIngredientFixture {
                    def=def, item=item, spot=IngredientEvidenceSpot(def.id), servings=def.jarStock,
                    generationMode=IngredientGenerationMode(def)
                });
                model.held=null;
            }
            KitchenChecks.Require(fixtures.Count==6,"ui-05 creates exactly six prepared ingredient instances, got "+fixtures.Count);
            for(int i=0;i<fixtures.Count;i++) for(int j=i+1;j<fixtures.Count;j++)
                KitchenChecks.Require(fixtures[i].def.id!=fixtures[j].def.id && fixtures[i].spot!=fixtures[j].spot,
                    "ui-05 ingredient and placement are unique: "+fixtures[i].def.id+"/"+fixtures[j].def.id);

            foreach(SmokeIngredientFixture fixture in fixtures) {
                // 只清烟测夹具占用的台面；加工已结束，空碗/空盘不参与这张成品展示。
                model.slots[fixture.spot]=null;
                model.held=fixture.item;
                KitchenChecks.Require(model.Press(fixture.spot),"ui-05 places "+fixture.def.id+" through Press("+fixture.spot+")");
                KitchenChecks.Require(model.held==null && model.At(fixture.spot)==fixture.item,
                    "ui-05 keeps "+fixture.def.id+" at "+fixture.spot);
            }

            tablet.Close(); menuOpen=confirmRestart=false; started=true;
            KitchenChecks.Require(!tablet.IsOpen && !menuOpen && !confirmRestart,"ui-05 tablet, menu and confirmation are closed");
            Teleport(KitchenWorld.StartPosition); // 玩家移出展示区域，结束取图后恢复。
            RefreshVisuals(true);
            ApplyIngredientEvidenceCamera(fixtures); // 最终镜头先确定，标签随后按该姿态创建。

            var labelRoot=new GameObject("ui-05 ingredient evidence labels");
            foreach(SmokeIngredientFixture fixture in fixtures) {
                Transform visual=FindActiveIngredientVisual(fixture.item);
                fixture.visual=visual;
                KitchenChecks.Require(visual!=null,"ui-05 renders world item visual for "+fixture.def.id);
                Vector3 expected=world.stations[fixture.spot].position+Vector3.up*1.13f;
                KitchenChecks.Require(Vector3.Distance(visual.position,expected)<.01f,
                    "ui-05 world visual position matches "+fixture.spot);
                AddIngredientEvidenceLabel(labelRoot.transform,fixture);
            }
            return labelRoot;
        }

        Spot IngredientEvidenceSpot(Ingredient id)
        {
            switch(id) {
                case Ingredient.Potato: return Spot.Stove;
                case Ingredient.Ham: return Spot.Board;
                case Ingredient.Floss: return Spot.BowlShelf;
                case Ingredient.Strawberry: return Spot.PlateShelf;
                case Ingredient.Chocolate: return Spot.Spare;
                case Ingredient.Cream: return Spot.Filling;
                default: throw new ArgumentOutOfRangeException("ingredient","no ui-05 placement for "+id);
            }
        }

        string IngredientGenerationMode(IngredientDef def)
        {
            if(def.prepPath.Length==0) return "KitchenChecks.Prepared; zero-step ready container from KitchenModel.NewJar";
            var path=new StringBuilder("KitchenChecks.Prepared; ");
            for(int i=0;i<def.prepPath.Length;i++) {
                if(i>0) path.Append(" -> ");
                path.Append(def.prepPath[i]).Append('(').Append(def.stepKinds[i]).Append(')');
            }
            return path.Append(" via model.Press/model.Work").ToString();
        }

        Transform FindActiveIngredientVisual(Item item)
        {
            foreach(Transform child in world.viewRoot.GetComponentsInChildren<Transform>(false))
                if(child!=world.viewRoot && child.name==item.Name && child.gameObject.activeInHierarchy) return child;
            return null;
        }

        void AddIngredientEvidenceLabel(Transform parent,SmokeIngredientFixture fixture)
        {
            var go=new GameObject("ui-05 label "+fixture.def.id);
            go.transform.SetParent(parent,false);
            go.transform.position=world.stations[fixture.spot].position+Vector3.up*1.85f-world.cameraView.transform.up*.68f;
            go.transform.rotation=world.cameraView.transform.rotation;
            var text=go.AddComponent<TextMesh>();
            fixture.labelText=fixture.def.readyName+" "+fixture.servings+"份";
            text.text=fixture.labelText;
            text.font=world.chineseFont; text.fontSize=50; text.characterSize=.08f;
            text.anchor=TextAnchor.MiddleCenter; text.alignment=TextAlignment.Center;
            text.color=new Color(.10f,.14f,.11f);
            world.chineseFont.RequestCharactersInTexture(text.text,text.fontSize,FontStyle.Normal);
            go.GetComponent<MeshRenderer>().sharedMaterial=world.chineseFont.material;
            fixture.label=text;
        }

        CameraViewSnapshot CaptureCameraViewSnapshot()
        {
            return new CameraViewSnapshot {
                position=world.cameraView.transform.position, rotation=world.cameraView.transform.rotation,
                orthographic=world.cameraView.orthographic, orthographicSize=world.cameraView.orthographicSize,
                farClipPlane=world.cameraView.farClipPlane
            };
        }

        void RestoreCameraViewSnapshot(CameraViewSnapshot snapshot)
        {
            if(snapshot==null || world==null || world.cameraView==null) return;
            world.cameraView.transform.position=snapshot.position; world.cameraView.transform.rotation=snapshot.rotation;
            world.cameraView.orthographic=snapshot.orthographic; world.cameraView.orthographicSize=snapshot.orthographicSize;
            world.cameraView.farClipPlane=snapshot.farClipPlane;
        }

        SmokeLabelVisibility HideExistingWorldLabels()
        {
            TextMesh[] labels=UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var state=new SmokeLabelVisibility { labels=labels, enabled=new bool[labels.Length] };
            for(int i=0;i<labels.Length;i++) {
                var renderer=labels[i].GetComponent<Renderer>();
                state.enabled[i]=renderer!=null && renderer.enabled;
                if(renderer!=null) renderer.enabled=false;
            }
            return state;
        }

        void RestoreWorldLabelVisibility(SmokeLabelVisibility state)
        {
            if(state==null) return;
            for(int i=0;i<state.labels.Length;i++) {
                if(state.labels[i]!=null) {
                    var renderer=state.labels[i].GetComponent<Renderer>();
                    if(renderer!=null) renderer.enabled=state.enabled[i];
                }
            }
        }

        void ApplyIngredientEvidenceCamera(List<SmokeIngredientFixture> fixtures)
        {
            float minX=float.MaxValue,maxX=float.MinValue,minZ=float.MaxValue,maxZ=float.MinValue;
            foreach(SmokeIngredientFixture fixture in fixtures) {
                Vector3 p=world.stations[fixture.spot].position;
                minX=Mathf.Min(minX,p.x); maxX=Mathf.Max(maxX,p.x);
                minZ=Mathf.Min(minZ,p.z); maxZ=Mathf.Max(maxZ,p.z);
            }
            // 下缘留给紧凑名称，聚焦南侧台面，避免原全厨房镜头把成品缩得过小。
            minX-=.85f; maxX+=.85f; minZ-=1.05f; maxZ+=.65f;
            Vector3 center=new Vector3((minX+maxX)*.5f,14f,(minZ+maxZ)*.5f);
            float aspect=Screen.height>0 ? (float)Screen.width/Screen.height : 16f/9f;
            float sizeForDepth=(maxZ-minZ)*.5f;
            float sizeForWidth=(maxX-minX)/(2f*Mathf.Max(.1f,aspect));
            world.cameraView.orthographic=true;
            world.cameraView.orthographicSize=Mathf.Max(sizeForDepth,sizeForWidth);
            world.cameraView.transform.position=center;
            world.cameraView.transform.rotation=Quaternion.Euler(90f,0f,0f);
            world.cameraView.farClipPlane=70f;
        }

        void AlignIngredientEvidenceLabels(List<SmokeIngredientFixture> fixtures)
        {
            foreach(SmokeIngredientFixture fixture in fixtures) {
                // 最终相机姿态已确定，等字形生成后只在拍前对齐/缩放；拍后校验不修正画面。
                fixture.label.transform.rotation=world.cameraView.transform.rotation;
                Renderer caption=fixture.label.GetComponent<Renderer>();
                Vector3 size=caption.bounds.size;
                KitchenChecks.Require(size.x>0 && size.z>0,"ui-05 label mesh has area: "+fixture.def.id);
                float fit=Mathf.Min(1f,Mathf.Min(1.35f/size.x,.28f/size.z));
                fixture.label.transform.localScale*=fit;
            }
        }

        void FitIngredientEvidenceCameraToBounds(List<SmokeIngredientFixture> fixtures)
        {
            Camera camera=world.cameraView;
            KitchenChecks.Require(camera.orthographic,"ui-05 complete bounds fitting uses the orthographic camera");
            float minX=float.MaxValue,minY=float.MaxValue,maxX=float.MinValue,maxY=float.MinValue;
            foreach(SmokeIngredientFixture fixture in fixtures) {
                var renderers=new List<Renderer>(fixture.visual.GetComponentsInChildren<Renderer>(false));
                renderers.Add(fixture.label.GetComponent<Renderer>());
                foreach(Renderer renderer in renderers) {
                    // 初次收集允许越过屏幕边缘；最终严格边界检查仍在 Assert 中执行。
                    Rect part=IngredientEvidenceRendererRect(renderer,"fit "+fixture.def.id+"/"+renderer.name,false);
                    minX=Mathf.Min(minX,part.xMin); maxX=Mathf.Max(maxX,part.xMax);
                    minY=Mathf.Min(minY,part.yMin); maxY=Mathf.Max(maxY,part.yMax);
                }
            }
            Rect complete=Rect.MinMaxRect(minX,minY,maxX,maxY);
            KitchenChecks.Require(complete.width>0 && complete.height>0,"ui-05 complete food/caption bounds have area");
            float oldSize=camera.orthographicSize;
            Vector2 offset=complete.center-new Vector2(.5f,.5f);
            camera.transform.position+=camera.transform.right*(offset.x*2f*oldSize*camera.aspect)
                +camera.transform.up*(offset.y*2f*oldSize);
            // 正交投影是仿射变换：完整包围矩形居中后，两轴均拟合到 0.03..0.97。
            // 额外 0.5% 余量仅抵消浮点误差，不放宽最终 3% 边界或可辨认尺寸检查。
            camera.orthographicSize=oldSize*Mathf.Max(complete.width,complete.height)/.94f*1.005f;
            Debug.Log("UI05_CAMERA_FIT full_food_and_caption_viewport="+complete.ToString("F4")
                +" position="+camera.transform.position.ToString("F4")+" orthographicSize="+camera.orthographicSize.ToString("F4"));
        }

        void AssertIngredientEvidenceCanSeeAll(List<SmokeIngredientFixture> fixtures)
        {
            Camera camera=world.cameraView;
            KitchenChecks.Require(!tablet.IsOpen && !menuOpen && !confirmRestart,"ui-05 tablet, menu and confirmation remain closed");
            foreach(SmokeIngredientFixture fixture in fixtures) {
                fixture.framingChecked=false;
                KitchenChecks.Require(model.At(fixture.spot)==fixture.item && fixture.item.kind==fixture.def.readyKind &&
                    (KitchenModel.IsJar(fixture.item.kind)?fixture.item.stock:1)==fixture.servings,
                    "ui-05 prepared item and actual servings remain at "+fixture.spot);
                KitchenChecks.Require(fixture.visual!=null && fixture.visual.gameObject.activeInHierarchy && fixture.label!=null,
                    "ui-05 actual food visual and label exist: "+fixture.def.id);
                KitchenChecks.Require(Vector3.Distance(fixture.visual.position,world.stations[fixture.spot].position+Vector3.up*1.13f)<.01f,
                    "ui-05 food visual stays at model station: "+fixture.def.id);

                Renderer caption=fixture.label.GetComponent<Renderer>();
                KitchenChecks.Require(fixture.label.text==fixture.labelText &&
                    Quaternion.Angle(fixture.label.transform.rotation,camera.transform.rotation)<.01f,
                    "ui-05 compact caption faces final camera: "+fixture.def.id);
                fixture.labelViewport=IngredientEvidenceRendererRect(caption,"label "+fixture.def.id);

                Renderer[] renderers=fixture.visual.GetComponentsInChildren<Renderer>(false);
                KitchenChecks.Require(renderers.Length>0,"ui-05 food has actual rendered meshes: "+fixture.def.id);
                Rect foodRect=new Rect();
                for(int i=0;i<renderers.Length;i++) {
                    Rect part=IngredientEvidenceRendererRect(renderers[i],"food "+fixture.def.id+"/"+renderers[i].name);
                    foodRect=i==0?part:Rect.MinMaxRect(Mathf.Min(foodRect.xMin,part.xMin),Mathf.Min(foodRect.yMin,part.yMin),
                        Mathf.Max(foodRect.xMax,part.xMax),Mathf.Max(foodRect.yMax,part.yMax));
                }
                fixture.itemViewport=foodRect;
                KitchenChecks.Require(foodRect.width*Screen.width>=32 && foodRect.height*Screen.height>=32,
                    "ui-05 actual food is at least 32px in both dimensions: "+fixture.def.id);
                KitchenChecks.Require(fixture.labelViewport.height*Screen.height>=18,
                    "ui-05 caption is at least 18px high: "+fixture.def.id);
            }
            for(int i=0;i<fixtures.Count;i++) {
                for(int j=0;j<fixtures.Count;j++) {
                    KitchenChecks.Require(!PaddedEvidenceRect(fixtures[i].labelViewport).Overlaps(fixtures[j].itemViewport),
                        "ui-05 caption does not cover food: "+fixtures[i].def.id+"/"+fixtures[j].def.id);
                    if(i>=j) continue;
                    KitchenChecks.Require(!PaddedEvidenceRect(fixtures[i].labelViewport).Overlaps(fixtures[j].labelViewport),
                        "ui-05 caption rectangles do not overlap: "+fixtures[i].def.id+"/"+fixtures[j].def.id);
                    KitchenChecks.Require(!PaddedEvidenceRect(fixtures[i].itemViewport).Overlaps(fixtures[j].itemViewport),
                        "ui-05 six food silhouettes are separate: "+fixtures[i].def.id+"/"+fixtures[j].def.id);
                }
            }
            foreach(SmokeIngredientFixture fixture in fixtures) fixture.framingChecked=true;
        }

        Rect IngredientEvidenceRendererRect(Renderer renderer,string description,bool requireViewportMargin=true)
        {
            Camera camera=world.cameraView;
            KitchenChecks.Require(renderer!=null && renderer.enabled && renderer.gameObject.activeInHierarchy &&
                (camera.cullingMask&(1<<renderer.gameObject.layer))!=0,"ui-05 renderer is enabled in capture camera: "+description);
            Bounds bounds=renderer.bounds;
            float minX=float.MaxValue,minY=float.MaxValue,maxX=float.MinValue,maxY=float.MinValue;
            // 世界 AABB 的八角投影包住文字实际四角和食品全部网格，不以中心点冒充完整可见。
            for(int corner=0;corner<8;corner++) {
                Vector3 point=bounds.center+Vector3.Scale(bounds.extents,
                    new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                Vector3 viewport=camera.WorldToViewportPoint(point);
                KitchenChecks.Require(viewport.z>=camera.nearClipPlane && viewport.z<=camera.farClipPlane &&
                    (!requireViewportMargin || InsideEvidenceViewport(viewport)),
                    "ui-05 full renderer bounds stay inside 3% viewport margin: "+description);
                minX=Mathf.Min(minX,viewport.x); maxX=Mathf.Max(maxX,viewport.x);
                minY=Mathf.Min(minY,viewport.y); maxY=Mathf.Max(maxY,viewport.y);
            }
            return Rect.MinMaxRect(minX,minY,maxX,maxY);
        }

        static Rect PaddedEvidenceRect(Rect rect)
        {
            return Rect.MinMaxRect(rect.xMin-.01f,rect.yMin-.01f,rect.xMax+.01f,rect.yMax+.01f);
        }

        static bool InsideEvidenceViewport(Vector3 viewport)
        {
            return viewport.x>=.03f && viewport.x<=.97f && viewport.y>=.03f && viewport.y<=.97f;
        }

        string CaptureFailure(SmokeCaptureAttempt capture,string manifestError)
        {
            string message="ui screenshot failed: "+(capture.error==null?"unknown error":capture.error.ToString());
            if(!string.IsNullOrEmpty(manifestError)) message+="\nmanifest write failed: "+manifestError;
            return message;
        }

        string CaptureFailureWithManifest(string failure,string manifestError)
        {
            if(string.IsNullOrEmpty(manifestError)) return failure;
            return failure+"\nmanifest write failed: "+manifestError;
        }

        bool TryWriteSmokeEvidenceManifest(string evidence,List<SmokeCaptureRecord> captures,
            List<SmokeIngredientFixture> ingredients,bool completed,out string error)
        {
            try {
                var text=new StringBuilder();
                text.AppendLine(completed?"CAPTURE_PASS":"CAPTURE_FAIL");
                text.AppendLine("scope=legacy smoke graphical evidence; owner visual review remains pending");
                text.AppendLine("generated="+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
                text.AppendLine("unity="+Application.unityVersion);
                text.AppendLine("graphics="+SystemInfo.graphicsDeviceType);
                text.AppendLine("capture_method=KitchenGame.CaptureWorldScreenshot; world.cameraView.Render -> Screen.width/height ARGB32/sRGB RenderTexture -> ReadPixels -> PNG; RGB non-solid required; all Canvas.enabled states isolated and restored");
                text.AppendLine("00_按手绘调整后的厨房俯视.png=retained; CaptureLayout is pure 3D and unchanged by S6");
                text.AppendLine("review_read_compatibility=legacy smoke directly sets model.reviewRead=true; this is not V3 human/UI-read evidence");
                foreach(SmokeCaptureRecord capture in captures) {
                    text.AppendLine(capture.filename+"|semantic="+capture.semantic+
                        "|actual_size="+capture.width+"x"+capture.height+
                        "|canvas_count="+capture.canvasCount+
                        "|canvas_states_restored="+capture.canvasesRestored+
                        "|error="+(capture.error==null?"none":capture.error.Message));
                }
                text.AppendLine("05.ui_state=tablet_closed;menu_closed;confirm_restart_closed");
                text.AppendLine("05.labeling=engine TextMesh in world; no image post-processing");
                text.AppendLine("05.caption=readyName + actual servings; rotation matches final camera; readyKind recorded only in manifest");
                text.AppendLine("05.camera_fit=complete food and caption Renderer.bounds projected union; orthographic center and size fitted to 3% margin before strict validation; 0.5% numerical guard");
                text.AppendLine("05.fixture=existing south counters BowlShelf/PlateShelf/Board/Stove/Spare/Filling; occupied empty bowl/plate cleared after preparation; all six placements via model.Press; player temporarily outside frame");
                text.AppendLine("05.visibility=all food and caption Renderer.bounds corners inside 3% viewport margin; no caption/caption, caption/food or food/food rectangle overlap with 1% padding; food >=32px each axis; caption >=18px high; checked before and after capture; owner visual review pending");
                text.AppendLine("05.existing_world_labels=temporarily hidden for framing and restored afterward");
                foreach(SmokeIngredientFixture fixture in ingredients) {
                    Vector3 position=world!=null && world.stations.ContainsKey(fixture.spot) ? world.stations[fixture.spot].position : Vector3.zero;
                    text.AppendLine("05.instance"+
                        "|ingredient="+fixture.def.id+
                        "|ready_kind="+fixture.item.kind+
                        "|instances=1"+
                        "|stock_field="+fixture.item.stock+
                        "|effective_servings="+fixture.servings+
                        "|caption="+fixture.labelText+
                        "|framing_checked="+fixture.framingChecked+
                        "|food_viewport_rect="+fixture.itemViewport+
                        "|caption_viewport_rect="+fixture.labelViewport+
                        "|spot="+fixture.spot+
                        "|position="+position.x.ToString("0.00")+","+position.y.ToString("0.00")+","+position.z.ToString("0.00")+
                        "|generation="+fixture.generationMode);
                }
                File.WriteAllText(Path.Combine(evidence,"ui-截图清单.txt"),text.ToString(),new UTF8Encoding(false));
                error=null; return true;
            } catch(Exception e) { error=e.ToString(); return false; }
        }

        void CaptureFocusedArt(string path,Vector3 cameraPosition,Vector3 lookAt)
        {
            Camera camera=world.cameraView;
            Vector3 previousPosition=camera.transform.position;
            Quaternion previousRotation=camera.transform.rotation;
            RenderTexture previousTarget=camera.targetTexture;
            RenderTexture previousActive=RenderTexture.active;
            RenderTexture target=RenderTexture.GetTemporary(1280,720,24);
            Texture2D image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try {
                camera.transform.position=cameraPosition;
                camera.transform.LookAt(lookAt);
                camera.targetTexture=target;
                camera.Render();
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1280,720),0,0);
                image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            } finally {
                camera.targetTexture=previousTarget;
                camera.transform.position=previousPosition;
                camera.transform.rotation=previousRotation;
                RenderTexture.active=previousActive;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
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
