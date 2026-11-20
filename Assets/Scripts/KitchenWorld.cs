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
        public Vector3 position => transform.position;
    }
    public class FloorTarget : MonoBehaviour { public Item item; }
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
        readonly List<GameObject> generatedKitchenShapes = new List<GameObject>();
        bool collectingKitchenShapes;
        GameObject kitchenArt;
        public bool usingKitchenArt => kitchenArt != null;
        public Transform kitchenArtRoot => kitchenArt ? kitchenArt.transform : null;
        public Transform cat, heldAnchor, viewRoot, foodRoot, customerRoot;
        /// <summary>M2-W1：洗碗烟雾的父节点；演出结束整段清掉，不留在场景里。</summary>
        public Transform washRoot;
        /// <summary>玩家猫用的新场景模型预制体。缺失时退回旧模型。</summary>
        public const string CatPrefabPath = "Cat/SceneCat";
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
            if (collectingKitchenShapes) generatedKitchenShapes.Add(o);
            return o;
        }
        public void Build()
        {
            collectingKitchenShapes = Resources.Load<GameObject>("Art/KitchenScene") != null;
            chineseFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 30);
            // The generated scene has no skybox bake; use the same ambient fill in every editor version.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.7f,.74f,.72f);
            RenderSettings.fog = true; RenderSettings.fogColor = new Color(.88f,.88f,.79f); RenderSettings.fogDensity = .013f;
            var sun = new GameObject("Warm morning light").AddComponent<Light>(); sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48,-30,0); sun.intensity = SunIntensityOn; sun.shadows = LightShadows.Soft;
            sun.color = new Color(1,.94f,.83f);
            sunLight = sun;
            Shape("Floor",PrimitiveType.Cube,new Vector3(0,-.15f,0),new Vector3(17,.3f,12),cream,null,true);
            for (int x=-7;x<8;x++) for (int z=-5;z<5;z++)
                Shape("Tile",PrimitiveType.Cube,new Vector3(x+.5f,.004f,z+.5f),new Vector3(.976f,.014f,.976f), (x+z)%2==0 ? new Color(.86f,.72f,.53f) : new Color(.89f,.76f,.58f));
            Shape("Back wall",PrimitiveType.Cube,new Vector3(0,1.7f,5.3f),new Vector3(17,3.4f,.24f),cream,null,true);
            Shape("West wall",PrimitiveType.Cube,new Vector3(-7.3f,1.7f,0),new Vector3(.24f,3.4f,11),cream,null,true);
            Shape("Front wall",PrimitiveType.Cube,new Vector3(0,.3f,-5.3f),new Vector3(17,.6f,.24f),sage,null,true);
            Shape("East wall",PrimitiveType.Cube,new Vector3(8.3f,1.7f,0),new Vector3(.24f,3.4f,11),cream,null,true);
            Shape("Back skirting",PrimitiveType.Cube,new Vector3(0,.43f,5.13f),new Vector3(17,.13f,.08f),wood);
            Shape("Side skirting",PrimitiveType.Cube,new Vector3(-7.13f,.43f,0),new Vector3(.08f,.13f,11),wood);
            Shape("East window",PrimitiveType.Cube,new Vector3(8.13f,2,.1f),new Vector3(.08f,1.5f,5.7f),new Color(.68f,.82f,.83f));
            for(int i=0;i<4;i++) Shape("Window mullion",PrimitiveType.Cube,new Vector3(8.04f,2,-2.7f+i*1.85f),new Vector3(.1f,1.65f,.08f),Color.white);
            Shape("Window sill",PrimitiveType.Cube,new Vector3(8.02f,1.2f,.1f),new Vector3(.35f,.13f,5.9f),wood);
            Label("喵不是蛋烘糕手吗！",new Vector3(-1.8f,2.95f,4.95f),.12f,new Color(.25f,.35f,.29f),false);
            Label("厨房试作 02 · 按手绘图调整布局",new Vector3(-1.8f,2.55f,4.95f),.055f,wood,false);
            // Perimeter workflow follows the owner's sketch; the centre stays open.
            Counter(Spot.Flour,"01  面粉架",new Vector3(-6.4f,0,2.7f),new Color(.83f,.66f,.45f),1.65f,-90);
            // M1-D2c：货架名从食材表取，新增一种料不用再回来改场景代码。
            Counter(Spot.PotatoShelf,Ingredients.RawName(Ingredient.Potato)+" / 原料架",new Vector3(-6.4f,0,.9f),new Color(.83f,.66f,.45f),1.65f,-90);
            // D3 前置：火腿架与巧克力架补在背墙西段（垃圾桶左侧空档），与土豆架同属原料区，玩家不用绕到收银台一侧。
            Counter(Spot.HamShelf,Ingredients.RawName(Ingredient.Ham)+"架",new Vector3(-4.55f,0,4.3f),new Color(.83f,.66f,.45f),.8f);
            Counter(Spot.ChocolateShelf,Ingredients.RawName(Ingredient.Chocolate)+"架",new Vector3(-5.35f,0,4.3f),new Color(.83f,.66f,.45f),.8f);
            Shape("Ham shelf stock",PrimitiveType.Cylinder,new Vector3(-4.55f,1.1f,4.3f),new Vector3(.34f,.12f,.34f),new Color(.83f,.5f,.45f));
            Shape("Chocolate shelf stock",PrimitiveType.Cube,new Vector3(-5.35f,1.14f,4.3f),new Vector3(.36f,.16f,.36f),new Color(.4f,.28f,.22f));
            Counter(Spot.ToolShelf,"搅拌器",new Vector3(-6.4f,0,-1),sage,1.65f,-90);
            Counter(Spot.Mixing,"03  面糊 / 搅拌台",new Vector3(-6.4f,0,-3),sage,1.65f,-90);
            Counter(Spot.BowlShelf,"小铁盆",new Vector3(-4.6f,0,-3.9f),sage,1.65f,180);
            Counter(Spot.PlateShelf,"白色方盘 / 装盘台",new Vector3(-2.9f,0,-3.9f),sage,1.65f,180);
            Counter(Spot.Board,"04  切菜台",new Vector3(-1.2f,0,-3.9f),sage,1.65f,180);
            Counter(Spot.Stove,"05  配菜炒锅",new Vector3(.5f,0,-3.9f),sage,1.65f,180);
            Counter(Spot.Spare,"准备 / 放置台",new Vector3(2.2f,0,-3.9f),sage,1.65f,180);
            Counter(Spot.Filling,"装盘 / 放置台",new Vector3(2.2f,0,-2.2f),sage,1.65f,90);
            Counter(Spot.Pan,"06  烘饼锅",new Vector3(2.2f,0,-.4f),new Color(.76f,.48f,.31f),1.65f,90);
            Counter(Spot.Delivery,"08  取餐口 / 收钱",new Vector3(2.2f,0,1.4f),new Color(.76f,.48f,.31f),1.65f,90);
            Counter(Spot.Trash,"垃圾桶",new Vector3(-3.6f,0,4.3f),new Color(.48f,.53f,.45f),.8f);
            Counter(Spot.ExtinguisherShelf,"灭火器",new Vector3(-2.2f,0,4.3f),new Color(.73f,.38f,.32f),.8f);
            Counter(Spot.Water,"02  接水池",new Vector3(-.2f,0,4.3f),new Color(.52f,.68f,.72f));
            Counter(Spot.Filling2,"07  装罐台",new Vector3(1.5f,0,4.3f),sage);
            // M2-E2：正式模式的三张 active shelf。位置取自灰盒墙面实测空档 ——
            // 背墙西段（肉松 / 草莓酱）与南排最西（淡奶油），都不与既有 18 个工位重叠。
            Counter(Spot.FlossShelf,"09  菜架 · "+Ingredients.RawName(Ingredient.Floss),new Vector3(-6.85f,0,4.3f),new Color(.78f,.68f,.5f),.6f);
            Counter(Spot.StrawberryShelf,"10  冰箱 · "+Ingredients.RawName(Ingredient.Strawberry),new Vector3(-6.15f,0,4.3f),new Color(.8f,.55f,.6f),.6f);
            Shape("Floss sack",PrimitiveType.Cube,new Vector3(-6.85f,1.2f,4.3f),new Vector3(.42f,.2f,.34f),new Color(.66f,.55f,.38f));
            Shape("Strawberry bowl",PrimitiveType.Cylinder,new Vector3(-6.15f,1.18f,4.3f),new Vector3(.34f,.1f,.34f),new Color(.85f,.42f,.48f));
            // 奶油原先放在西南角，接近位正好被「面糊 / 搅拌台」的碰撞挡在射线上（独立播放器冒烟实测选不中），
            // 改到后墙装罐台与补货窗之间的空档：x 2.35–3.175 是灰盒实测空位，射线上没有别的台面。
            Counter(Spot.CreamShelf,"11  冰箱 · "+Ingredients.RawName(Ingredient.Cream),new Vector3(2.76f,0,4.3f),new Color(.8f,.84f,.86f),.6f);
            Shape("Cream bottle",PrimitiveType.Cylinder,new Vector3(2.76f,1.26f,4.3f),new Vector3(.26f,.22f,.26f),new Color(.95f,.93f,.88f));
            // M2-E2：补货窗（订货箱落点）。放在厨房门旁，箱子就出现在这张台面上。
            Counter(Spot.SupplyWindow,"12  补货窗 / 订货箱",new Vector3(3.6f,0,4.3f),new Color(.62f,.7f,.62f),.8f);
            // M2-E2：洗碗水槽。接水池左边一格，短按 F 洗碗（演出逻辑归 M2-W1）。
            // 洗碗池放在灭火器与接水池之间的空档（x -1.775–-1.05），避免与两个既有工位的碰撞盒重叠。
            Counter(Spot.DishSink,"13  洗碗池",new Vector3(-1.41f,0,4.3f),new Color(.5f,.62f,.66f),.55f);
            Shape("Dish sink basin",PrimitiveType.Cube,new Vector3(-1.41f,1.11f,4.3f),new Vector3(.42f,.1f,.4f),new Color(.4f,.5f,.53f));
            // 水槽里 4 个脏盘是固定摆设（V14 要求 20 次洗碗后数量 / 外观 / 位置都不变）。
            for(int i=0;i<4;i++) Shape("Dirty plate "+(i+1),PrimitiveType.Cylinder,new Vector3(-1.56f+(i%2)*.26f,1.16f+(i/2)*.03f,4.2f+(i/2)*.16f),new Vector3(.2f,.02f,.2f),new Color(.72f,.7f,.63f));
            Shape("Ingredient flour sack",PrimitiveType.Capsule,new Vector3(-6.4f,1.32f,2.7f),new Vector3(.6f,.38f,.5f),cream);
            Shape("Pantry backing",PrimitiveType.Cube,new Vector3(-7.02f,1.75f,1.8f),new Vector3(.08f,1.3f,3.55f),wood);
            for(int row=0;row<2;row++) {
                Shape("Pantry shelf",PrimitiveType.Cube,new Vector3(-6.75f,1.55f+row*.6f,1.8f),new Vector3(.55f,.08f,3.55f),cream);
                for(int jar=0;jar<5;jar++) Shape("Stored ingredient placeholder",PrimitiveType.Cylinder,new Vector3(-6.7f,1.73f+row*.6f,.45f+jar*.65f),new Vector3(.24f,.14f,.24f),row==0?sage:new Color(.77f,.46f,.3f));
            }
            for(int i=0;i<5;i++) Shape("Potatoes",PrimitiveType.Sphere,new Vector3(-6.6f+(i%2)*.28f,1.18f+(i/3)*.14f,.55f+(i%3)*.24f),new Vector3(.29f,.22f,.24f),new Color(.72f,.52f,.25f));
            Shape("Sink",PrimitiveType.Cube,new Vector3(-.2f,1.1f,4.3f),new Vector3(1.1f,.12f,.62f),new Color(.43f,.54f,.57f));
            Shape("Water",PrimitiveType.Cube,new Vector3(-.2f,1.17f,4.3f),new Vector3(.83f,.025f,.43f),new Color(.44f,.75f,.8f));
            Shape("Tap",PrimitiveType.Cylinder,new Vector3(-.2f,1.4f,4.65f),new Vector3(.08f,.3f,.08f),new Color(.73f,.76f,.76f));
            Shape("Tap spout",PrimitiveType.Cube,new Vector3(-.2f,1.63f,4.52f),new Vector3(.1f,.09f,.36f),new Color(.73f,.76f,.76f));
            Shape("Chopping board",PrimitiveType.Cube,new Vector3(-1.2f,1.12f,-3.9f),new Vector3(1.1f,.06f,.6f),new Color(.73f,.49f,.28f));
            PanVisual(new Vector3(2.2f,1.12f,-.4f)); PanVisual(new Vector3(.5f,1.12f,-3.9f));
            Shape("Kitchen partition",PrimitiveType.Cube,new Vector3(2.8f,1.45f,4.55f),new Vector3(.16f,2.9f,1.4f),cream,null,true);
            Label("厨房门",new Vector3(2.8f,2.2f,3.05f),.055f,wood);
            Shape("Supply hatch",PrimitiveType.Cube,new Vector3(-7.12f,1.7f,4.15f),new Vector3(.08f,1.0f,1.2f),sage);
            Label("补货窗 · 占位",new Vector3(-6.95f,2.4f,4.15f),.04f,wood);
            Shape("Takeaway marker",PrimitiveType.Cube,new Vector3(2.2f,.8f,-4.8f),new Vector3(1.2f,1.6f,.14f),wood);
            Label("外卖窗 · 占位",new Vector3(2.2f,1.9f,-4.8f),.04f,wood);
            Shape("Cashier desk placeholder",PrimitiveType.Cube,new Vector3(5.7f,.55f,4.2f),new Vector3(2.4f,1.1f,1.1f),wood,null,true);
            Label("收银台 · 场景占位",new Vector3(5.7f,1.8f,4.2f),.055f,wood);
            for(int i=0;i<4;i++) {
                Vector3 p = new Vector3(4.65f+(i%2)*2.35f,0,1.7f-(i/2)*3.6f);
                Shape("Dining table",PrimitiveType.Cube,p+Vector3.up*.82f,new Vector3(1.35f,.14f,1.3f),wood,null,true);
                Shape("Table leg",PrimitiveType.Cylinder,p+Vector3.up*.4f,new Vector3(.18f,.4f,.18f),wood);
                for(int j=-1;j<=1;j+=2) Shape("Stool",PrimitiveType.Cylinder,p+new Vector3(0,.3f,j*.95f),new Vector3(.55f,.3f,.55f),sage,null,true);
            }
            if (collectingKitchenShapes) {
                collectingKitchenShapes = false;
                PlaceKitchenArt();
                ApplySceneBindings();
            }
            Transform customer = MakeCat(Orders.All[0].customer+" · 占位猫",new Vector3(3.4f,0,1.4f),new Color(.57f,.6f,.62f)); customer.rotation=Quaternion.Euler(0,-90,0);
            customerRoot=customer;
            Label(Orders.All[0].customer+"\n"+Orders.All[0].RequestLine(),new Vector3(3.4f,2.2f,1.4f),.065f,new Color(.24f,.32f,.28f),true,true);
            Plant(new Vector3(7.6f,0,4.5f)); Plant(new Vector3(-6.5f,0,4.5f));
            cat = MakeCat("Player · placeholder cat",StartPosition,new Color(.95f,.67f,.32f));
            ReplacePlayerCatVisual(cat);
            LinkClothToPlayer();
            heldAnchor = new GameObject("Hand anchor").transform; heldAnchor.SetParent(cat,false); heldAnchor.localPosition=new Vector3(.48f,1f,.5f);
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
        void PlaceKitchenArt()
        {
            GameObject prefab = Resources.Load<GameObject>("Art/KitchenScene");
            if (!prefab) return;
            kitchenArt = GameObject.Find("Artist kitchen scene");
            if (!kitchenArt) {
                kitchenArt = Instantiate(prefab);
                kitchenArt.name = "Artist kitchen scene";
            }
            // The playable bowl is rendered from the BowlShelf slot. Hide the imported display copy so it disappears when picked up.
            Transform displayBowl = kitchenArt.transform.Find("pot_B (2)");
            if (displayBowl) displayBowl.gameObject.SetActive(false);
            foreach (GameObject shape in generatedKitchenShapes)
            {
                if (!shape) continue;
                Renderer renderer = shape.GetComponent<Renderer>();
                if (renderer) renderer.enabled = false;
                Collider collider = shape.GetComponent<Collider>();
                if (collider) collider.enabled = false;
            }
            // Simple solid proxies are kept separate from the imported art. This leaves
            // station triggers free for the existing ray-based cooking interactions.
            SolidProxy("Kitchen floor", new Vector3(1f, -.14f, 0f), new Vector3(19.5f, .28f, 11f));
            SolidProxy("Kitchen west boundary", new Vector3(-8.65f, 1.4f, 0f), new Vector3(.3f, 2.8f, 11f));
            SolidProxy("Kitchen east boundary", new Vector3(10.6f, 1.4f, 0f), new Vector3(.3f, 2.8f, 11f));
            SolidProxy("Kitchen rear boundary", new Vector3(1f, 1.4f, -5.4f), new Vector3(19.5f, 2.8f, .3f));
            SolidProxy("Kitchen front boundary", new Vector3(1f, 1.4f, 5.4f), new Vector3(19.5f, 2.8f, .3f));
            foreach (Transform child in kitchenArt.transform)
            {
                string name = child.name;
                // The imported walls stay visible. Keep the prototype's outer
                // boundaries for movement until the pending spots have real scene
                // positions; inner wall colliders would trap their old placeholders.
                if (name.StartsWith("wall")) continue;
                if (!(name.StartsWith("kitchentable") || name.StartsWith("kitchencabinet") ||
                      name.StartsWith("kitchencounter_outercorner") || name.StartsWith("stove_multi") ||
                      name.StartsWith("fridge_"))) continue;
                Renderer[] renderers = child.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                if (bounds.size.y < .25f || bounds.size.x > 4f || bounds.size.z > 4f) continue;
                SolidProxy("Art collision · " + name, bounds.center, bounds.size);
            }
        }
        void ApplySceneBindings()
        {
            SceneStationBinding[] bindings = FindObjectsOfType<SceneStationBinding>();
            SceneStationBinding doughRolling = null;
            foreach (SceneStationBinding candidate in bindings)
                if (candidate.identified && candidate.spot == Spot.Mixing && candidate.name == "dough rolling")
                    doughRolling = candidate;
            foreach (SceneStationBinding binding in bindings)
            {
                if (binding.spot == Spot.Mixing && doughRolling != null && binding != doughRolling) continue;
                if (!binding.identified || !stations.TryGetValue(binding.spot, out StationTarget target)) continue;
                target.transform.position = binding.transform.position;
                target.transform.rotation = binding.transform.rotation;
                target.sceneBinding = binding;
                BoxCollider hit = target.GetComponent<BoxCollider>();
                hit.center = binding.interactionCenter;
                hit.size = binding.interactionSize;
            }
            foreach (SceneOrderSheetBinding sheet in FindObjectsOfType<SceneOrderSheetBinding>())
            {
                BoxCollider hit = sheet.GetComponent<BoxCollider>();
                if (!hit) hit = sheet.gameObject.AddComponent<BoxCollider>();
                hit.isTrigger = true;
                hit.center = sheet.interactionCenter;
                hit.size = sheet.interactionSize;
            }
        }
        static void SolidProxy(string name, Vector3 center, Vector3 size, bool cameraSolid = false)
        {
            GameObject proxy = new GameObject(name);
            proxy.layer = cameraSolid ? 0 : 2;
            proxy.transform.position = center;
            proxy.AddComponent<BoxCollider>().size = size;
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
        void Counter(Spot s,string title,Vector3 pos,Color color,float width=1.65f,float yaw=0)
        {
            GameObject root=new GameObject(title); root.transform.position=pos; root.transform.rotation=Quaternion.Euler(0,yaw,0);
            Shape("Cabinet",PrimitiveType.Cube,new Vector3(0,.51f,0),new Vector3(width,.98f,.95f),color,root.transform,true);
            Shape("Countertop",PrimitiveType.Cube,new Vector3(0,1.04f,0),new Vector3(width+.1f,.12f,1.05f),cream,root.transform,true);
            Shape("Handle",PrimitiveType.Cube,new Vector3(0,.7f,-.49f),new Vector3(.4f,.045f,.045f),wood,root.transform);
            var target=root.AddComponent<StationTarget>(); target.spot=s; target.title=title; stations[s]=target;
            var hit=root.AddComponent<BoxCollider>(); hit.center=new Vector3(0,1.25f,0); hit.size=new Vector3(width+.05f,.55f,1.15f); hit.isTrigger=true;
            if (!collectingKitchenShapes) Label(title,pos+Vector3.up*1.92f,.052f,new Color(.25f,.34f,.29f));
        }
        void PanVisual(Vector3 pos)
        {
            Shape("Hob",PrimitiveType.Cube,pos,new Vector3(1.15f,.12f,.76f),new Color(.29f,.32f,.32f));
            Shape("Pan",PrimitiveType.Cylinder,pos+Vector3.up*.12f,new Vector3(.82f,.075f,.82f),new Color(.2f,.24f,.25f));
            Shape("Pan handle",PrimitiveType.Cube,pos+new Vector3(-.6f,.14f,0),new Vector3(.56f,.08f,.12f),wood);
        }
        public Transform MakeCat(string name,Vector3 pos,Color fur)
        {
            var root=new GameObject(name).transform; root.position=pos;
            Shape("Body",PrimitiveType.Capsule,new Vector3(0,.62f,0),new Vector3(.64f,.48f,.5f),fur,root);
            Shape("Apron",PrimitiveType.Sphere,new Vector3(0,.58f,.2f),new Vector3(.5f,.61f,.16f),cream,root);
            Shape("Head",PrimitiveType.Sphere,new Vector3(0,1.21f,0),new Vector3(.8f,.67f,.63f),fur,root);
            Ear(root,new Vector3(-.26f,1.48f,0),fur); Ear(root,new Vector3(.26f,1.48f,0),fur);
            for(int i=-1;i<=1;i+=2) {
                Shape("Eye",PrimitiveType.Sphere,new Vector3(i*.17f,1.24f,.29f),new Vector3(.075f,.1f,.035f),new Color(.2f,.25f,.23f),root);
                Shape("Cheek",PrimitiveType.Sphere,new Vector3(i*.25f,1.12f,.28f),new Vector3(.12f,.06f,.025f),new Color(.91f,.57f,.49f),root);
                Shape("Paw",PrimitiveType.Sphere,new Vector3(i*.22f,.13f,.1f),new Vector3(.29f,.21f,.4f),fur,root);
                Shape("Arm",PrimitiveType.Capsule,new Vector3(i*.37f,.68f,.12f),new Vector3(.17f,.23f,.18f),fur,root);
            }
            Shape("Nose",PrimitiveType.Sphere,new Vector3(0,1.16f,.325f),new Vector3(.08f,.05f,.025f),new Color(.52f,.32f,.28f),root);
            var tail=Shape("Tail",PrimitiveType.Capsule,new Vector3(.31f,.52f,-.35f),new Vector3(.15f,.31f,.15f),fur,root); tail.transform.localRotation=Quaternion.Euler(30,0,-22);
            return root;
        }
        /// <summary>
        /// 把玩家猫换成新场景模型。根节点 cat 保持不变 —— 位置、朝向、CharacterController、
        /// layer=2 与 HandAnchor 都挂在它上面，换的只是它下面的可见几何。
        /// 预制体缺失时保留占位猫，游戏照常能跑。
        /// </summary>
        void ReplacePlayerCatVisual(Transform root)
        {
            GameObject prefab = Resources.Load<GameObject>(CatPrefabPath);
            if (prefab == null) prefab = Resources.Load<GameObject>("Cat/BiscuitCat");
            if (prefab == null) return;
            for (int i = root.childCount - 1; i >= 0; i--) root.GetChild(i).gameObject.SetActive(false);
            catVisual = Instantiate(prefab, root, false);
            catVisual.name = "Scene cat model";
            catVisual.transform.localPosition = Vector3.zero;
            catVisual.transform.localRotation = Quaternion.identity;
            catVisual.transform.localScale = Vector3.one;
            // 模型挂在 layer=2（IgnoreRaycast），否则相机 SphereCast 会撞到自己。
            foreach (Transform t in catVisual.GetComponentsInChildren<Transform>())
                t.gameObject.layer = 2;
        }
        void Ear(Transform parent,Vector3 p,Color fur)
        {
            var mesh=new Mesh(); mesh.vertices=new[]{new Vector3(-.15f,0,-.1f),new Vector3(.15f,0,-.1f),new Vector3(.15f,0,.1f),new Vector3(-.15f,0,.1f),new Vector3(0,.32f,0)};
            mesh.triangles=new[]{0,4,1,1,4,2,2,4,3,3,4,0,0,1,2,0,2,3}; mesh.RecalculateNormals();
            var ear=new GameObject("Cat ear"); ear.transform.SetParent(parent,false); ear.transform.localPosition=p;
            ear.AddComponent<MeshFilter>().sharedMesh=mesh; ear.AddComponent<MeshRenderer>().sharedMaterial=Mat(fur);
        }
        void Plant(Vector3 p)
        {
            Shape("Pot",PrimitiveType.Cylinder,p+Vector3.up*.35f,new Vector3(.65f,.35f,.65f),wood);
            for(int i=0;i<5;i++) { var leaf=Shape("Leaf",PrimitiveType.Sphere,p+new Vector3(Mathf.Sin(i*1.3f)*.23f,1+i*.12f,Mathf.Cos(i*1.3f)*.23f),new Vector3(.22f,.8f,.14f),sage); leaf.transform.rotation=Quaternion.Euler(i*17,0,i*20); }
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
        bool bowlArtChecked;
        GameObject BowlVisual(Transform parent, bool small, Color fallbackColor, out float rimHeight)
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
                    GameObject bowl = Instantiate(bowlArtSource, parent, false);
                    bowl.name = "Bowl";
                    float scale = (small ? .55f : .72f) / diameter;
                    bowl.transform.localRotation = Quaternion.identity;
                    bowl.transform.localScale = Vector3.one * scale;
                    bowl.transform.localPosition = new Vector3(
                        -bounds.center.x * scale, -bounds.min.y * scale, -bounds.center.z * scale);
                    rimHeight = bounds.size.y * scale;
                    foreach (Collider collider in bowl.GetComponentsInChildren<Collider>())
                        collider.enabled = false;
                    return bowl;
                }
            }
            rimHeight = .24f;
            return Shape("Bowl", PrimitiveType.Cylinder, Vector3.up * .12f,
                new Vector3(.55f, .12f, .55f), fallbackColor, parent);
        }
        public GameObject ItemVisual(Item item,Transform parent,Vector3 position)
        {
            if(formalAssets!=null || formalReady) return null;
            var root=new GameObject(item.Name); root.transform.SetParent(parent,false); root.transform.localPosition=position;
            Color metal=new Color(.69f,.73f,.73f), potato=new Color(.85f,.68f,.29f);
            Color ham=new Color(.86f,.43f,.42f), floss=new Color(.9f,.74f,.48f), jam=new Color(.83f,.2f,.28f), cocoa=new Color(.42f,.26f,.18f), cream=new Color(.99f,.96f,.9f);
            switch(item.kind) {
                case Kind.Bowl: case Kind.FlourBowl: case Kind.WetBowl: case Kind.Batter: case Kind.SmallBowl: case Kind.CutPotato: case Kind.CookedPotato: case Kind.ChoppedHam: case Kind.ChoppedChocolate:
                    BowlVisual(root.transform, item.kind==Kind.SmallBowl, metal, out float bowlRim);
                    float contentY = bowlRim + .01f;
                    if(item.kind!=Kind.Bowl && item.kind!=Kind.SmallBowl) {
                        Color content=item.kind==Kind.CookedPotato ? new Color(.86f,.65f,.25f) : item.kind==Kind.CutPotato ? potato
                            : item.kind==Kind.ChoppedHam ? ham : item.kind==Kind.ChoppedChocolate ? cocoa : new Color(1,.92f,.66f);
                        Shape("Contents",PrimitiveType.Cylinder,Vector3.up*contentY,new Vector3(item.kind==Kind.SmallBowl?.34f:.4f,.016f,item.kind==Kind.SmallBowl?.34f:.4f),content,root.transform);
                    }
                    if(item.kind==Kind.CutPotato || item.kind==Kind.CookedPotato) for(int i=0;i<8;i++) { var strip=Shape("Potato strip",PrimitiveType.Cube,new Vector3((i%3-1)*.12f,contentY+.03f,(i/3-1)*.1f),new Vector3(.05f,.04f,.29f),potato,root.transform); strip.transform.localRotation=Quaternion.Euler(0,i*23,0); }
                    if(item.kind==Kind.ChoppedHam || item.kind==Kind.ChoppedChocolate) { Color bits=item.kind==Kind.ChoppedHam?ham:cocoa; for(int i=0;i<7;i++) { var cube=Shape("Bits",PrimitiveType.Cube,new Vector3(Mathf.Sin(i*2.1f)*.16f,contentY+.04f,Mathf.Cos(i*2.1f)*.15f),new Vector3(.07f,.05f,.07f),bits,root.transform); cube.transform.localRotation=Quaternion.Euler(0,i*31f,0); } }
                    break;
                case Kind.Potato: Shape("Potato",PrimitiveType.Sphere,Vector3.up*.18f,new Vector3(.4f,.32f,.28f),potato,root.transform); break;
                case Kind.Ham:
                    Shape("Ham",PrimitiveType.Cylinder,Vector3.up*.17f,new Vector3(.3f,.17f,.3f),ham,root.transform); break;
                case Kind.Chocolate:
                    Shape("Chocolate bar",PrimitiveType.Cube,Vector3.up*.09f,new Vector3(.36f,.14f,.2f),cocoa,root.transform); break;
                case Kind.CreamBottle:
                    Shape("Cream bottle",PrimitiveType.Cylinder,Vector3.up*.26f,new Vector3(.17f,.26f,.17f),cream,root.transform);
                    Shape("Cap",PrimitiveType.Cylinder,Vector3.up*.53f,new Vector3(.09f,.05f,.09f),metal,root.transform); break;
                case Kind.WhippedCream:
                    Shape("Whipped bowl",PrimitiveType.Cylinder,Vector3.up*.12f,new Vector3(.52f,.12f,.52f),metal,root.transform);
                    Shape("Whipped cream",PrimitiveType.Sphere,Vector3.up*.28f,new Vector3(.42f,.2f,.42f),cream,root.transform); break;
                case Kind.FlossJar: case Kind.StrawberryJar: case Kind.CreamJar:
                    Color jarColor=item.kind==Kind.FlossJar?floss:item.kind==Kind.StrawberryJar?jam:cream;
                    Shape("Jar",PrimitiveType.Cylinder,Vector3.up*.2f,new Vector3(.3f,.2f,.3f),new Color(.85f,.88f,.88f,.8f),root.transform);
                    Shape("Lid",PrimitiveType.Cylinder,Vector3.up*.42f,new Vector3(.28f,.03f,.28f),jarColor,root.transform);
                    Shape("Fill",PrimitiveType.Cylinder,Vector3.up*.16f,new Vector3(.26f,.14f,.26f),jarColor,root.transform); break;
                case Kind.Mixer:
                    Shape("Handle",PrimitiveType.Cylinder,Vector3.up*.28f,new Vector3(.1f,.22f,.1f),wood,root.transform);
                    Shape("Whisk",PrimitiveType.Sphere,Vector3.up*.09f,new Vector3(.22f,.25f,.22f),metal,root.transform); break;
                case Kind.Plate:
                    Shape("White square plate",PrimitiveType.Cube,new Vector3(0,.05f,0),new Vector3(1.12f,.06f,.86f),Color.white,root.transform);
                    for(int i=0;i<item.cakes.Count;i++) {
                        var cake=ItemVisual(item.cakes[i],root.transform,new Vector3(item.cakes.Count==1?0:(i-.5f)*.52f,.1f,0));
                        if(item.cakes.Count>1) cake.transform.localScale=Vector3.one*.72f;
                    }
                    break;
                case Kind.OpenCake: case Kind.FoldedCake:
                    Color c=item.burnt ? new Color(.25f,.16f,.1f) : new Color(.95f,.69f,.28f);
                    Shape("Pancake",PrimitiveType.Cylinder,new Vector3(0,.035f,0),new Vector3(item.kind==Kind.OpenCake?.7f:.38f,.035f,.66f),c,root.transform);
                    // 加料外观按食材上色：土豆丝是长条，其余是碎粒／点状
                    for(int k=0;k<item.contents.Count;k++) {
                        Ingredient added=item.contents[k];
                        Color tint=added==Ingredient.Potato?potato:added==Ingredient.Ham?ham:added==Ingredient.Floss?floss:added==Ingredient.Strawberry?jam:added==Ingredient.Chocolate?cocoa:cream;
                        bool strips=added==Ingredient.Potato;
                        for(int i=0;i<6;i++) {
                            float a=k*37f+i*2.2f;
                            var piece=Shape(strips?"Filling strip":"Filling bits",PrimitiveType.Cube,new Vector3(Mathf.Sin(a)*.18f,.09f+k*.004f,Mathf.Cos(a)*.19f),strips?new Vector3(.04f,.035f,.22f):new Vector3(.06f,.04f,.06f),tint,root.transform);
                            if(!strips) piece.transform.localRotation=Quaternion.Euler(0,i*29f,0);
                        }
                    }
                    break;
                case Kind.Extinguisher:
                    Shape("Extinguisher",PrimitiveType.Cylinder,Vector3.up*.28f,new Vector3(.28f,.28f,.28f),new Color(.8f,.28f,.21f),root.transform);
                    Shape("Hose",PrimitiveType.Cube,new Vector3(.14f,.55f,0),new Vector3(.23f,.07f,.1f),Color.gray,root.transform); break;
            }
            return root;
        }
    }
}
