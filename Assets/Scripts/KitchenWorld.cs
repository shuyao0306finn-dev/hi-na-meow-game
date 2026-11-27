using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    public class StationTarget : MonoBehaviour
    {
        public Spot spot;
        public string title;
        /// <summary>场景里可检查的工位标记；旧程序化工位为 null。</summary>
        public SceneStationBinding sceneBinding;
        /// <summary>正式模式按美术资产绑定的工位，位置与高度来自场景配置。</summary>
        public bool formalBinding;
        public Vector3 approachPosition;
        public Vector3 stationForward;
        public float counterHeight;
        public float counterDepth;
        public float approachDistance;
        public KitchenStationBinding binding;
        public Vector3 position => transform.position;
        public Vector3 AimPosition => binding ? position : position + Vector3.up * 1.25f;
        public Vector3 ApproachPosition => binding ? binding.approach.position : formalBinding ? approachPosition : position - transform.forward * 1.8f;
        public Vector3 Placement(float fallbackHeight = 1.13f) => binding ? binding.placement.position : position + Vector3.up * fallbackHeight;
    }
    public class FloorTarget : MonoBehaviour { public Item item; public bool onCountertop; }
    public class FaceCamera : MonoBehaviour
    {
        void LateUpdate() {
            if (!Camera.main) return;
            transform.rotation = Camera.main.transform.rotation;
            float distance=Vector3.Distance(transform.position,Camera.main.transform.position);
            transform.localScale=Vector3.one*Mathf.Clamp(distance*.38f,.45f,3.5f);
        }
    }

    public partial class KitchenWorld : MonoBehaviour
    {
        public static readonly Vector3 StartPosition=new Vector3(-1.7f,0,0);
        public readonly Dictionary<Spot, StationTarget> stations = new Dictionary<Spot, StationTarget>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        public Vector3 SpawnPosition { get; private set; } = StartPosition;
        public Quaternion SpawnRotation { get; private set; } = Quaternion.identity;
        GameObject kitchenArt;
        public bool usingKitchenArt => kitchenArt != null;
        public Transform kitchenArtRoot => kitchenArt ? kitchenArt.transform : null;
        public Transform cat, heldAnchor, viewRoot, foodRoot, customerRoot;
        /// <summary>M4-D2：独立店门命中体；不占 Spot，也不参与任何工位绑定。</summary>
        public DoorInteractable door;
        /// <summary>M2-W1：洗碗烟雾的父节点；演出结束整段清掉，不留在场景里。</summary>
        public Transform washRoot;
        /// <summary>玩家猫用的新场景模型预制体。缺失时退回旧模型。</summary>
        public const string CatPrefabPath = "Cat/SceneCat";
        const float PlayerCatScale = .83f;
        public GameObject catVisual;
        public TextMesh orderSignText;
        public Camera cameraView;
        /// <summary>U1：店灯开关要能改这盏主光的强度，所以从局部变量提成字段。</summary>
        public Light sunLight;
        public const float SunIntensityOn = 1.15f;
        public const float SunIntensityOff = .18f;
        public const float AmbientOn = .7f, AmbientOff = .16f;
        public Font chineseFont;
        public Color cream = new Color(.94f,.89f,.79f), wood = new Color(.57f,.36f,.23f), sage = new Color(.48f,.64f,.54f);
        public Material Mat(Color color)
        {
            string key = ColorUtility.ToHtmlStringRGBA(color);
            if (!materials.TryGetValue(key, out Material m)) {
                Material template=Resources.Load<Material>("KitchenSurface");
                m=template ? new Material(template) : new Material(Shader.Find("Standard"));
                m.color = color; m.SetFloat("_Glossiness", .18f); materials[key] = m;
            }
            return m;
        }
        public GameObject Shape(string name, PrimitiveType type, Vector3 position, Vector3 size, Color color, Transform parent = null, bool solid = false)
        {
            GameObject o = GameObject.CreatePrimitive(type); o.name = name;
            if (parent) o.transform.SetParent(parent, false);
            o.transform.localPosition = position; o.transform.localScale = size;
            o.GetComponent<Renderer>().sharedMaterial = Mat(color);
            if (!solid) { var c = o.GetComponent<Collider>(); c.enabled = false; Destroy(c); }

            return o;
        }
        public void Build()
        {

            chineseFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 30);
            // The generated scene has no skybox bake; use the same ambient fill in every editor version.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.7f,.74f,.72f);
            RenderSettings.fog = true; RenderSettings.fogColor = new Color(.88f,.88f,.79f); RenderSettings.fogDensity = .013f;
            var sun = new GameObject("Warm morning light").AddComponent<Light>(); sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48,-30,0); sun.intensity = SunIntensityOn; sun.shadows = LightShadows.Soft;
            sun.color = new Color(1,.94f,.83f);
            sunLight = sun;
            BindIntegratedKitchen();
            Countertops = new KitchenCountertops(kitchenArtRoot);
            cat = new GameObject("Player").transform;
            cat.SetPositionAndRotation(SpawnPosition, SpawnRotation);
            ReplacePlayerCatVisual(cat);
            LinkClothToPlayer();
            heldAnchor = new GameObject("Hand anchor").transform;
            Transform hand = System.Array.Find(catVisual.GetComponentsInChildren<Transform>(true), t => t.name == "hand.R_end");
            if (!hand) throw new System.InvalidOperationException("The animated cat has no right hand marker.");
            heldAnchor.position = hand.position + cat.forward * .14f + Vector3.up * .065f;
            heldAnchor.rotation = cat.rotation;
            heldAnchor.SetParent(hand,true);
            var cc = cat.gameObject.AddComponent<CharacterController>(); cc.height=1.55f; cc.center=Vector3.up*.8f; cc.radius=.28f; cc.stepOffset=.22f;
            cat.gameObject.layer=2; foreach(Transform t in cat.GetComponentsInChildren<Transform>()) t.gameObject.layer=2;
            cameraView = new GameObject("Main Camera").AddComponent<Camera>(); cameraView.tag="MainCamera";
            cameraView.fieldOfView=usingKitchenArt ? 72 : 58;
            cameraView.backgroundColor=new Color(.79f,.84f,.79f); cameraView.clearFlags=CameraClearFlags.SolidColor;
            cameraView.gameObject.AddComponent<AudioListener>();
            viewRoot=new GameObject("Runtime item visuals").transform; foodRoot=new GameObject("Runtime pan content").transform;
            // M2-W1：洗碗烟雾单独挂一个 root，整段演出结束后只需清这一个节点。
            washRoot=new GameObject("Runtime wash effect").transform;
            BuildDoorInteractable(transform);
        }
        void LinkClothToPlayer()
        {
            if (!kitchenArt || !catVisual) return;
            SphereCollider[] spheres = catVisual.GetComponentsInChildren<SphereCollider>(true);
            if (spheres.Length == 0) return;
            var pairs = new ClothSphereColliderPair[spheres.Length];
            for (int i = 0; i < spheres.Length; i++) pairs[i] = new ClothSphereColliderPair(spheres[i]);
            foreach (Cloth cloth in kitchenArt.GetComponentsInChildren<Cloth>(true)) cloth.sphereColliders = pairs;
        }
        public void UpdateHeldAnchorPose()
        {
            Transform hand = heldAnchor.parent;
            heldAnchor.SetPositionAndRotation(hand.position + cat.forward * .14f + Vector3.up * .065f, cat.rotation);
        }
        /// <summary>
        /// 把玩家猫换成新场景模型。根节点 cat 保持不变 —— 位置、朝向、CharacterController、
        /// layer=2 与 HandAnchor 都挂在它上面，换的只是它下面的可见几何。
        /// 预制体缺失时保留占位猫，游戏照常能跑。
        /// </summary>
        void ReplacePlayerCatVisual(Transform root)
        {
            GameObject prefab = Resources.Load<GameObject>(CatPrefabPath);
            if (!prefab) throw new System.InvalidOperationException("The animated scene cat is missing.");
            for (int i = root.childCount - 1; i >= 0; i--) root.GetChild(i).gameObject.SetActive(false);
            catVisual = Instantiate(prefab, root, false);
            catVisual.name = "Scene cat model";
            catVisual.transform.localPosition = Vector3.zero;
            catVisual.transform.localRotation = Quaternion.identity;
            catVisual.transform.localScale = Vector3.one * PlayerCatScale;
            // 模型挂在 layer=2（IgnoreRaycast），否则相机 SphereCast 会撞到自己。
            foreach (Transform t in catVisual.GetComponentsInChildren<Transform>())
                t.gameObject.layer = 2;
        }
        public bool TryReplacePlayerCat(PlayerId id)
        {
            GameObject prefab=CatModels.Player(id);
            if(!prefab || !prefab.GetComponentInChildren<Animation>(true))return false;
            var replacement=Instantiate(prefab,cat,false);
            replacement.name="玩家 · "+id;
            replacement.transform.localPosition=Vector3.zero;
            replacement.transform.localRotation=Quaternion.identity;
            replacement.transform.localScale=Vector3.one*PlayerCatScale;
            var identity=replacement.GetComponent<CatIdentity>();
            Transform hand=identity && identity.handGrip ? identity.handGrip : System.Array.Find(replacement.GetComponentsInChildren<Transform>(true),t=>t.name=="hand.R_end");
            if(!hand){Destroy(replacement);return false;}
            foreach(var t in replacement.GetComponentsInChildren<Transform>(true))t.gameObject.layer=2;
            var previous=catVisual;
            catVisual=replacement;
            if(heldAnchor){heldAnchor.SetParent(hand,true);UpdateHeldAnchorPose();}
            LinkClothToPlayer();
            if(previous){previous.SetActive(false);Destroy(previous);}
            return true;
        }
        public void Label(string text,Vector3 pos,float size,Color color,bool billboard=true,bool orderSign=false)
        {
            var o=new GameObject(text); o.transform.position=pos;
            var tm=o.AddComponent<TextMesh>(); tm.text=text; tm.font=chineseFont; tm.fontSize=50; tm.characterSize=size*.25f; tm.anchor=TextAnchor.MiddleCenter; tm.alignment=TextAlignment.Center; tm.color=color;
            o.GetComponent<MeshRenderer>().sharedMaterial=chineseFont.material;
            if(billboard) o.AddComponent<FaceCamera>();
            if(orderSign) orderSignText=tm;
        }
        /// <summary>M4-D1：旧世界有占位顾客时才切换显隐；正式世界走 formalCustomerRoot。</summary>
        public void SetCustomerVisible(bool visible)
        {
            if (customerRoot != null && customerRoot.gameObject.activeSelf != visible)
                customerRoot.gameObject.SetActive(visible);
        }

        /// <summary>
        /// M4-D2：在出生点附近选一个视线无遮挡的位置生成程序占位店门。
        /// 正式门模型/动画不在本期；这里只提供可瞄准的碰撞体、可见占位板和文字提示。
        /// </summary>
        void BuildDoorInteractable(Transform parent)
        {
            var entry = GetComponent<ShopEntranceBinding>();
            if (entry && entry.leftDoor && entry.rightDoor) {
                var left = entry.leftDoor.GetComponentInChildren<Renderer>().bounds;
                var right = entry.rightDoor.GetComponentInChildren<Renderer>().bounds;
                var entrance = new GameObject("实际店门 · F 开店");
                entrance.transform.SetParent(parent, false);
                entrance.transform.position = new Vector3((left.center.x + right.center.x)*.5f, 0f, (left.center.z+right.center.z)*.5f);
                var trigger = entrance.AddComponent<BoxCollider>(); trigger.isTrigger = true;
                trigger.center = Vector3.up*1.2f; trigger.size = new Vector3(right.max.x-left.min.x,2.4f,.28f);
                door = entrance.AddComponent<DoorInteractable>();
                door.BindDoors(entry.leftDoor, entry.rightDoor);
                return;
            }
            if (door != null)
            {
                Destroy(door.gameObject);
                door = null;
            }

            // 门模型是程序占位；先在出生点周围选一个视线无遮挡的落点，
            // 避免出生点背后正好是墙体时准星永远打不到门。
            Physics.SyncTransforms();
            Vector3 eye = SpawnPosition + Vector3.up * 1.05f;
            Vector3[] offsets =
            {
                new Vector3(.9f, 0f, -1.2f),
                new Vector3(0f, 0f, -1.2f),
                new Vector3(-1.2f, 0f, 0f),
                new Vector3(1.2f, 0f, 0f),
                new Vector3(0f, 0f, -1.8f),
                new Vector3(-1.8f, 0f, 0f),
                new Vector3(1.8f, 0f, 0f),
                new Vector3(-1.4f, 0f, 1.4f),
                new Vector3(1.4f, 0f, 1.4f),
                new Vector3(0f, 0f, 1.8f),
            };
            Vector3 doorPosition = SpawnPosition - SpawnRotation * Vector3.forward * 1.8f;
            string chosen = "fallback-back";
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 candidate = SpawnPosition + SpawnRotation * offsets[i];
                Vector3 aim = candidate + Vector3.up * 1.2f;
                Vector3 delta = aim - eye;
                if (delta.sqrMagnitude < .01f) continue;
                if (Physics.Raycast(eye, delta.normalized, delta.magnitude - .05f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    continue;
                doorPosition = candidate;
                chosen = "offset-" + i;
                break;
            }
            Debug.Log("[MeowKitchen][M4-D2] door placement " + chosen + " at " + doorPosition);

            GameObject root = new GameObject("M4 store door");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(doorPosition, SpawnRotation);

            // 程序占位只做一块小立牌，不做整面门板；避免挡住厨房视野。
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Door post";
            post.transform.SetParent(root.transform, false);
            post.transform.localPosition = new Vector3(0f, .55f, 0f);
            post.transform.localScale = new Vector3(.08f, 1.1f, .08f);
            Collider postCollider = post.GetComponent<Collider>();
            if (postCollider) Destroy(postCollider);
            post.GetComponent<Renderer>().sharedMaterial = Mat(new Color(.52f, .34f, .20f));

            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Door sign board";
            panel.transform.SetParent(root.transform, false);
            panel.transform.localPosition = new Vector3(0f, 1.22f, 0f);
            panel.transform.localScale = new Vector3(.74f, .50f, .06f);
            Collider panelCollider = panel.GetComponent<Collider>();
            if (panelCollider) Destroy(panelCollider);
            panel.GetComponent<Renderer>().sharedMaterial = Mat(new Color(.82f, .67f, .44f));

            BoxCollider hit = root.AddComponent<BoxCollider>();
            hit.isTrigger = true;
            hit.center = new Vector3(0f, 1.05f, 0f);
            hit.size = new Vector3(.9f, 1.9f, .3f);
            door = root.AddComponent<DoorInteractable>();

            GameObject sign = new GameObject("Door sign");
            sign.transform.SetParent(root.transform, false);
            sign.transform.localPosition = new Vector3(0f, 1.22f, -.045f);
            TextMesh label = sign.AddComponent<TextMesh>();
            label.font = chineseFont;
            label.text = "F · 开门营业";
            label.fontSize = 36;
            label.characterSize = .023f;
            label.anchor = TextAnchor.MiddleCenter;
            label.color = new Color(.24f, .14f, .06f);
            sign.GetComponent<MeshRenderer>().sharedMaterial = chineseFont.material;
            sign.AddComponent<FaceCamera>();
            door.BindLabel(label);
        }

        /// <summary>M1-D2a：门口那只占位猫和它头上的订单牌跟着当前订单走，不再写死第一单。</summary>
        public void ShowOrder(OrderDef order)
        {
            if(formalAssets!=null || formalReady) return;
            string who=order==null?"今天没有客人":order.customer;
            string line=order==null?"":order.RequestLine();
            if(orderSignText!=null) orderSignText.text=who+(line==""?"":"\n"+line);
            if(customerRoot!=null) customerRoot.name=who+" · 占位猫";
        }
        GameObject whiskArt;
        GameObject extinguisherArt;
        public GameObject ItemVisual(Item item,Transform parent,Vector3 position, Spot? station = null)
        {
            if(formalAssets!=null || formalReady) return null;
            var root=new GameObject(item.Name); root.transform.SetParent(parent,false); root.transform.localPosition=position;
            if(item.bowlType==BowlType.Terracotta)
            {
                DrawFood("TerracottaBowl",root.transform,.39f,Vector3.zero);
                if(item.kind!=Kind.Bowl){DrawArtProp(doughArt.transform,root.transform,.28f,Vector3.up*.07f,new Vector3(1f,item.kind==Kind.FlourBowl?.4f:.15f,1f));var surface=root.transform.GetChild(root.transform.childCount-1).GetComponent<Renderer>();if(surface)surface.sharedMaterial=Mat(item.kind==Kind.FlourBowl?new Color(.96f,.93f,.83f):item.kind==Kind.WetBowl?new Color(.9f,.82f,.57f):new Color(.98f,.87f,.53f));}
                return root;
            }
            if (item.sharedBowl)
            {
                DrawSharedBowl(item.kind, root.transform);
                return root;
            }
            switch(item.kind) {
                case Kind.Bowl: case Kind.SmallBowl:
                case Kind.FlourBowl: case Kind.WetBowl: case Kind.Batter:
                    DrawSharedBowl(item.kind, root.transform);
                    break;
                case Kind.CutPotato: case Kind.CookedPotato:
                    bool cut = item.kind == Kind.CutPotato;
                    bool onFixture = station == Spot.Board || station == Spot.Stove || station == Spot.Stove2;
                    string potato = cut ? "RawPotato" : "CookedPotato";
                    Transform strips = DrawFood(potato + (onFixture ? "Pieces" : "Bowl"), root.transform,
                        onFixture ? .30f : .43f, Vector3.zero);
                    if (cut && (station == Spot.Stove || station == Spot.Stove2))
                        strips.localScale = Vector3.Scale(strips.localScale, new Vector3(1f, .65f, 1f));
                    break;
                case Kind.Chocolate: DrawFood("RawChocolate",root.transform,.25f,Vector3.zero); break;
                case Kind.ChoppedHam: case Kind.ChoppedChocolate:
                    bool ham = item.kind == Kind.ChoppedHam;
                    if (station == Spot.Board) DrawFood(ham ? "HamPieces" : "ChocolatePieces", root.transform, .25f, Vector3.zero);
                    else
                    {
                        DrawFood("SmallBowl", root.transform, .43f, Vector3.zero);
                        DrawFood(ham ? "HamPieces" : "ChocolatePieces", root.transform, .24f, Vector3.up * .075f);
                    }
                    break;
                case Kind.Mixer:
                    if (!whiskArt) whiskArt = Resources.Load<GameObject>("Art/HandWhisk");
                    Transform whisk = Instantiate(whiskArt, root.transform, false).transform;
                    whisk.localScale *= 1.25f;
                    whisk.localPosition *= 1.25f;
                    if (parent == heldAnchor)
                        whisk.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(66f, -18f, 0f));
                    break;
                case Kind.Extinguisher:
                    if (!extinguisherArt) extinguisherArt = Resources.Load<GameObject>("Art/FireExtinguisher");
                    Instantiate(extinguisherArt, root.transform, false);
                    break;
                case Kind.Potato:
                    DrawFood("WholePotato",root.transform,.31f,Vector3.zero); break;
                case Kind.Ham:
                    DrawFood("WholeHam",root.transform,.36f,Vector3.zero); break;
                case Kind.FlossJar: DrawFood("PorkFlossBowl",root.transform,.43f,Vector3.zero); break;
                case Kind.Strawberry: DrawFood("StrawberryPieces",root.transform,.25f,Vector3.zero); break;
                case Kind.StrawberryJar: DrawFood("StrawberryBowl",root.transform,.43f,Vector3.zero); break;
                case Kind.CreamBottle: DrawFood("LiquidCreamBowl",root.transform,.43f,Vector3.zero); break;
                case Kind.CreamJar: case Kind.WhippedCream: DrawFood("WhippedCreamBowl",root.transform,.43f,Vector3.zero); break;
                case Kind.Plate:
                    GameObject plate = Instantiate(RoundPlateArt, root.transform, false);
                    plate.name = "White round plate";
                    DrawPlatedCakes(item, root.transform, plate.GetComponentInChildren<MeshRenderer>());
                    break;
                case Kind.OpenCake: case Kind.FoldedCake:
                    if (DrawFinishedCake(item, root.transform)) break;
                    DrawArtProp(doughArt.transform,root.transform,.7f,Vector3.zero,
                        item.kind==Kind.OpenCake?Vector3.one:new Vector3(.55f,1f,1f));
                    if (item.burnt)
                        foreach (var renderer in root.GetComponentsInChildren<Renderer>()) {
                            var tint=new MaterialPropertyBlock();
                            tint.SetColor("_Color",new Color(.31f,.17f,.09f));
                            renderer.SetPropertyBlock(tint);
                        }
                    DrawCakeFillings(item, root.transform);
                    break;
                default:
                    StatusMarker(item.Name,root.transform,Vector3.up*.13f);
                    break;
            }
            return root;
        }
    }
}


