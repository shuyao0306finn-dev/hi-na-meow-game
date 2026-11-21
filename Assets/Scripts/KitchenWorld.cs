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
        public void Label(string text,Vector3 pos,float size,Color color,bool billboard=true,bool orderSign=false)
        {
            var o=new GameObject(text); o.transform.position=pos;
            var tm=o.AddComponent<TextMesh>(); tm.text=text; tm.font=chineseFont; tm.fontSize=50; tm.characterSize=size*.25f; tm.anchor=TextAnchor.MiddleCenter; tm.alignment=TextAlignment.Center; tm.color=color;
            o.GetComponent<MeshRenderer>().sharedMaterial=chineseFont.material;
            if(billboard) o.AddComponent<FaceCamera>();
            if(orderSign) orderSignText=tm;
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
        GameObject bowlArtSource;
        GameObject whiskArt;
        GameObject extinguisherArt;
        bool bowlArtChecked;
        GameObject BowlVisual(Transform parent, bool small, out float rimHeight)
        {
            if (!bowlArtChecked) {
                bowlArtChecked = true;
                GameObject sceneArt = Resources.Load<GameObject>("Art/KitchenScene");
                Transform pot = sceneArt ? sceneArt.transform.Find("pot_B (2)") : null;
                if (pot) bowlArtSource = pot.gameObject;
            }
            MeshFilter sourceMesh = bowlArtSource ? bowlArtSource.GetComponent<MeshFilter>() : null;
            if (sourceMesh && sourceMesh.sharedMesh && bowlArtSource.GetComponent<MeshRenderer>()) {
                Bounds bounds = sourceMesh.sharedMesh.bounds;
                float diameter = Mathf.Max(bounds.size.x, bounds.size.z);
                if (diameter > .001f) {
                    GameObject bowl = new GameObject("Bowl");
                    bowl.transform.SetParent(parent, false);
                    bowl.AddComponent<MeshFilter>().sharedMesh = sourceMesh.sharedMesh;
                    bowl.AddComponent<MeshRenderer>().sharedMaterials = bowlArtSource.GetComponent<MeshRenderer>().sharedMaterials;
                    float scale = (small ? .55f : .72f) / diameter;
                    bowl.transform.localRotation = Quaternion.identity;
                    bowl.transform.localScale = Vector3.one * scale;
                    bowl.transform.localPosition = new Vector3(
                        -bounds.center.x * scale, -bounds.min.y * scale, -bounds.center.z * scale);
                    rimHeight = bounds.size.y * scale;
                    
                    return bowl;
                }
            }
            throw new System.InvalidOperationException("The authored iron bowl mesh is missing.");
        }
        public GameObject ItemVisual(Item item,Transform parent,Vector3 position, Spot? station = null)
        {
            if(formalAssets!=null || formalReady) return null;
            var root=new GameObject(item.Name); root.transform.SetParent(parent,false); root.transform.localPosition=position;
            switch(item.kind) {
                case Kind.Bowl: case Kind.SmallBowl:
                case Kind.FlourBowl: case Kind.WetBowl: case Kind.Batter:
                    if (item.kind == Kind.SmallBowl) { DrawFood("SmallBowl", root.transform, .43f, Vector3.zero); break; }
                    BowlVisual(root.transform, false, out float rim);
                    if(item.kind!=Kind.Bowl)
                        DrawArtProp(doughArt.transform,root.transform,.31f,Vector3.up*(rim*.7f),Vector3.one);
                    break;
                case Kind.CutPotato: case Kind.CookedPotato:
                    bool cut = item.kind == Kind.CutPotato;
                    bool onFixture = station == Spot.Board || station == Spot.Stove || station == Spot.Stove2;
                    string potato = cut ? "RawPotato" : "CookedPotato";
                    DrawFood(potato + (onFixture ? "Pieces" : "Bowl"), root.transform, onFixture ? .30f : .43f,
                        onFixture && station != Spot.Board ? Vector3.down * .05f : Vector3.zero);
                    break;
                case Kind.ChoppedHam: case Kind.Chocolate: case Kind.ChoppedChocolate:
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
                case Kind.StrawberryJar: DrawFood("StrawberryBowl",root.transform,.43f,Vector3.zero); break;
                case Kind.CreamBottle: DrawFood("LiquidCreamBowl",root.transform,.43f,Vector3.zero); break;
                case Kind.CreamJar: case Kind.WhippedCream: DrawFood("WhippedCreamBowl",root.transform,.43f,Vector3.zero); break;
                case Kind.Plate:
                    GameObject plate = Instantiate(RoundPlateArt, root.transform, false);
                    plate.name = "White round plate";
                    for (int i=0;i<item.cakes.Count;i++) {
                        var cake=ItemVisual(item.cakes[i], root.transform, new Vector3(item.cakes.Count==1?0f:(i-.5f)*.1456f,.027f,0f));
                        cake.transform.localScale=Vector3.one*(item.cakes.Count>1?.2016f:.28f);
                    }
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


