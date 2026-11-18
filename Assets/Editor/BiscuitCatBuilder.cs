using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把 Assets/Art/Biscuit 里的饼干模型烘焙成运行时预制体 Assets/Resources/Cat/BiscuitCat.prefab。
/// 预制体里已经处理好三件运行时不该再算的事：朝向（脸朝 +Z）、高度（1.8 米）、脚底贴地且水平居中。
/// 只读资产 + 生成一个预制体；不改动任何游戏脚本。批处理调用：BiscuitCatBuilder.Build
/// </summary>
public static class BiscuitCatBuilder
{
    const string SourceFbx = "Assets/Art/Biscuit/Biscuit.fbx";    const string FuzzyMatPath = "Assets/Art/Biscuit/BiscuitFuzzy.mat";
    const string TexPath = "Assets/Art/Biscuit/Biscuit_diffuse_tripo.jpg";
    const string ResourcesDir = "Assets/Resources/Cat";
    const string PrefabPath = ResourcesDir + "/BiscuitCat.prefab";
    const string OutDir = "../outputs/biscuit-cat";

    static readonly StringBuilder Log = new StringBuilder();

    [MenuItem("Meow Kitchen/Biscuit · Build cat prefab")]
    public static void Build()
    {
        bool ok = false;
        try
        {
            ok = Run();
        }
        catch (Exception e)
        {
            Log.AppendLine("EXCEPTION: " + e);
            Debug.LogError("BISCUIT_CAT_FAILED " + e);
        }
        finally
        {
            WriteLog();
        }
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Run()
    {
        Log.AppendLine("=== 饼干猫预制体烘焙 ===");
        Log.AppendLine("Unity " + Application.unityVersion + " / " + SystemInfo.graphicsDeviceType);

        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFbx);
        if (src == null)
        {
            Log.AppendLine("找不到源模型: " + SourceFbx);
            Debug.LogError("BISCUIT_CAT_FAILED 找不到源模型 " + SourceFbx);
            return false;
        }

        Material fuzzy = AssetDatabase.LoadAssetAtPath<Material>(FuzzyMatPath);
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        Log.AppendLine("毛发材质: " + (fuzzy != null ? fuzzy.shader.name : "缺失") +
                       "  贴图: " + (tex != null ? tex.width + "x" + tex.height : "缺失"));

        var root = new GameObject("BiscuitCat");
        try
        {
            GameObject inst = (GameObject)UnityEngine.Object.Instantiate(src, root.transform, false);
            inst.name = "Biscuit";

            // 脸的朝向由两个独立探针确认（不是猜的）：
            //   ① 贴图探针（BiscuitFacing2）：头部高度带里深色像素（眼睛/鼻子/嘴）集中在 -Z 半球，
            //      +Z 半球深色占比 0.0000、-Z 半球 0.0612；
            //   ② 骨骼探针（BiscuitFacingBones）：nose_002/003/004、chin、chin_001、jaw 平均 z=-0.174。
            // 两者都指向 -Z，所以要在世界空间绕 Y 转 270 度（而不是 90）把脸对到 +Z。
            // 注意：必须与导入自带的旋转相乘，不能直接覆盖 —— FBX 导入的根节点自带轴转换旋转，
            // 覆盖掉会把猫的"上"方向也一起改掉（本轮就是这么把 1.06 米高量成 0.74 米的）。
            Quaternion importRot = inst.transform.localRotation;
            Log.AppendLine("导入自带 localRotation=" + importRot.eulerAngles.ToString("F2"));
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(0f, 270f, 0f) * importRot;
            // FBX 导入的模型根节点自带 100 倍缩放（网格顶点是 0.01 单位），
            // 绝不能把 localScale 重置成 1，否则量出来的尺寸会只有 0.01 米。
            Vector3 importScale = inst.transform.localScale;
            Log.AppendLine("导入自带 localScale=" + importScale.ToString("F4"));

            // 清掉可能随模型导入的相机/灯光，场景里只留网格。
            foreach (Camera c in inst.GetComponentsInChildren<Camera>(true))
                UnityEngine.Object.DestroyImmediate(c.gameObject);
            foreach (Light l in inst.GetComponentsInChildren<Light>(true))
                UnityEngine.Object.DestroyImmediate(l.gameObject);

            if (!TryBounds(root.transform, out Bounds before))
            {
                Log.AppendLine("模型没有可渲染的网格，无法测量尺寸。");
                Debug.LogError("BISCUIT_CAT_FAILED 模型无可渲染网格");
                return false;
            }
            Log.AppendLine("原始朝向(脸朝+Z后)包围盒 size=" + before.size + " center=" + before.center);

            float scale = 1.8f / Mathf.Max(0.0001f, before.size.y);
            inst.transform.localScale = importScale * scale;
            Log.AppendLine("缩放到 1.8 米高: 局部放大 " + scale.ToString("F6") + " → localScale=" + inst.transform.localScale.ToString("F4"));

            if (!TryBounds(root.transform, out Bounds after))
            {
                Log.AppendLine("缩放后测量失败。");
                Debug.LogError("BISCUIT_CAT_FAILED 缩放后测量失败");
                return false;
            }
            // 水平居中、脚底贴 y=0，这样 cat.position 就是"站在地上的脚底点"，和原来的占位猫一致。
            Vector3 offset = new Vector3(-after.center.x, -after.min.y, -after.center.z);
            inst.transform.localPosition = offset;
            Log.AppendLine("摆放偏移 localPosition=" + offset.ToString("F4"));
            Log.AppendLine("最终包围盒 size=" + after.size + "（目标高 1.80）");

            int counts = AssignMaterial(inst, fuzzy, tex);
            Log.AppendLine("材质赋值 renderer 数=" + counts);

            Directory.CreateDirectory(ResourcesDir);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            if (saved == null)
            {
                Log.AppendLine("预制体保存失败: " + PrefabPath);
                Debug.LogError("BISCUIT_CAT_FAILED 预制体保存失败");
                return false;
            }
            Log.AppendLine("预制体: " + PrefabPath);

            RenderCheck(inst.transform, offset, scale);
            Log.AppendLine("BISCUIT_CAT_DONE");
            Debug.Log("BISCUIT_CAT_DONE " + PrefabPath);
            return true;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static int AssignMaterial(GameObject go, Material fuzzy, Texture2D tex)
    {
        Material use = fuzzy;
        if (use == null)
        {
            // 没有毛发材质时退回标准材质，至少颜色和贴图是对的。
            use = new Material(Shader.Find("Standard"));
            if (tex != null) use.mainTexture = tex;
        }
        int n = 0;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = use;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            n++;
        }
        return n;
    }

    /// <summary>
    /// 直接遍历网格顶点算世界包围盒。
    /// 不能用 Renderer.bounds（批处理里刚 Instantiate 时读到的是未变换的值），
    /// 也不能只用 mesh.bounds（FBX 的轴转换不一定落在 Renderer 的矩阵上，量出来会偏）。
    /// 顶点级是唯一不会骗人的做法，8051 个点代价可以忽略。
    /// </summary>
    static bool TryBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
            else
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
            }
            if (mesh == null) continue;

            Matrix4x4 mat = r.transform.localToWorldMatrix;
            Vector3[] verts = mesh.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 world = mat.MultiplyPoint3x4(verts[i]);
                if (!any) { bounds = new Bounds(world, Vector3.zero); any = true; }
                else bounds.Encapsulate(world);
            }
            if (verts.Length > 0 && !any)
                continue;
        }
        return any;
    }

    // ---- 出图（只用于肉眼/像素核对，游戏运行不依赖） ----

    static void RenderCheck(Transform model, Vector3 offset, float scale)
    {
        try
        {
            Directory.CreateDirectory(OutDir);
            string sceneBackup = null;
            var temp = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            sceneBackup = temp.path;

            var sun = new GameObject("sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            sun.intensity = 1.05f;
            sun.color = new Color(1f, .96f, .9f);
            RenderSettings.ambientLight = new Color(.55f, .57f, .6f);

            // 场景里的对照物：一根 1.8 米高的立柱，用来肉眼确认模型高度。
            var ruler = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ruler.name = "1.8m ruler";
            ruler.transform.position = new Vector3(.9f, .9f, 0f);
            ruler.transform.localScale = new Vector3(.06f, 1.8f, .06f);
            var mr = ruler.GetComponent<Renderer>();
            var dark = new Material(Shader.Find("Unlit/Color"));
            dark.color = new Color(.15f, .17f, .2f);
            mr.sharedMaterial = dark;

            GameObject inst = (GameObject)UnityEngine.Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            inst.name = "prefab instance";
            inst.transform.position = Vector3.zero;

            var camGo = new GameObject("preview cam").AddComponent<Camera>();
            camGo.fieldOfView = 34f;
            camGo.clearFlags = CameraClearFlags.SolidColor;
            camGo.backgroundColor = new Color(.10f, .11f, .13f);

            Render(camGo, new Vector3(0f, .95f, -3.1f), new Vector3(0f, .9f, 0f), OutDir + "/10_猫_正面(+Z看).png");
            Render(camGo, new Vector3(0f, .95f, 3.1f), new Vector3(0f, .9f, 0f), OutDir + "/11_猫_背面.png");
            Render(camGo, new Vector3(-3.1f, 1.3f, 0f), new Vector3(0f, .9f, 0f), OutDir + "/12_猫_右侧面.png");
            Render(camGo, new Vector3(2.0f, 2.3f, -2.6f), new Vector3(0f, .9f, 0f), OutDir + "/13_猫_四分之三.png");

            Log.AppendLine("渲染完成: 10_猫_正面(+Z看) / 11_猫_背面 / 12_猫_右侧面 / 13_猫_四分之三");
        }
        catch (Exception e)
        {
            Log.AppendLine("渲染核对失败（不影响预制体）: " + e.Message);
        }
    }

    static void Render(Camera cam, Vector3 eye, Vector3 look, string path)
    {
        cam.transform.position = eye;
        cam.transform.LookAt(look);
        const int size = 800;
        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        File.WriteAllBytes(Path.GetFullPath(path), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        Log.AppendLine("  渲染 " + Path.GetFileName(path));
    }

    static void WriteLog()
    {
        try
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(Path.GetFullPath(OutDir + "/cat-report.txt"), Log.ToString(), new UTF8Encoding(false));
        }
        catch (Exception e)
        {
            Debug.LogWarning("写报告失败: " + e.Message);
        }
    }
}
