#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// S2 截图取景器（只在编辑器里存在，不进发布构建）。
///
/// 为什么不用 ScreenCapture：Overlay 画布只能抓 Game 视图，而 Game 视图的分辨率
/// 在批处理下由编辑器窗口决定（实测 772×407），既不是 1440×900 也不能换成
/// 1280×720 / 1920×1080。ADR §11 M-04 要求三档都不截断，所以这里把 canvas
/// 临时切成 ScreenSpaceCamera + 指定 RenderTexture，让 CanvasScaler 按我们
/// 指定的像素尺寸算 scaleFactor，再离屏渲染成 PNG。取完立刻切回 Overlay。
///
/// 产物一律落 outputs/（AGENTS.md 第 14 条：判据截图不入库）。
/// </summary>
public class S2UiShotProbe : MonoBehaviour
{
    readonly List<string> log = new List<string>();
    KitchenGame game;
    TabletView view;
    Canvas canvas;
    CanvasScaler scaler;
    Camera shotCamera;
    static string evidenceDir;

    public static string EvidenceDirectory
    {
        get
        {
            if (!string.IsNullOrEmpty(evidenceDir)) return evidenceDir;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-evidence-dir") { evidenceDir = args[i + 1]; break; }
            if (string.IsNullOrEmpty(evidenceDir))
                evidenceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S2/shots"));
            Directory.CreateDirectory(evidenceDir);
            return evidenceDir;
        }
    }

    System.Collections.IEnumerator Start()
    {
        yield return null;

        var host = new GameObject("S2 Shot Host");
        host.SetActive(false);
        game = host.AddComponent<KitchenGame>();
        game.economyMode = true;
        host.SetActive(true);
        yield return null;
        yield return null;

        view = game != null ? game.tabletView : null;
        canvas = view != null ? view.GetComponentInParent<Canvas>() : null;
        if (view == null || canvas == null)
        {
            log.Add("FAIL 没拿到 TabletView / Canvas");
            Finish();
            yield break;
        }
        scaler = canvas.GetComponent<CanvasScaler>();

        // 造 12 条评价，最新一条是长留言，方便一眼看出换行而不是截断。
        SeedReviews(game, 12);

        Camera cam = CreateCamera();
        shotCamera = cam;
        RenderMode saveMode = canvas.renderMode;
        Camera saveCamera = canvas.worldCamera;
        float savePlane = canvas.planeDistance;

        int[][] resolutions = {
            new[] { 1280, 720 },
            new[] { 1440, 900 },
            new[] { 1920, 1080 },
        };

        for (int i = 0; i < resolutions.Length; i++)
        {
            bool fullSet = resolutions[i][0] == 1440;
            yield return Shoot(cam, resolutions[i][0], resolutions[i][1], fullSet);
        }

        canvas.renderMode = saveMode;
        canvas.worldCamera = saveCamera;
        canvas.planeDistance = savePlane;
        Destroy(cam.gameObject);

        Finish();
    }

    Camera CreateCamera()
    {
        var go = new GameObject("S2 Shot Camera");
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.07f, 0.06f, 1f);
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 1000f;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.enabled = false;
        return cam;
    }

    System.Collections.IEnumerator Shoot(Camera cam, int width, int height, bool allPages)
    {
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 1;
        rt.Create();

        cam.targetTexture = rt;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        // 必须是 1 而不是 100：相机在 z=-10，三维厨房在 z≈0，UI 平面摆到 100 处
        // （即 z=90）就比场景还远，深度测试会输给场景 —— 结果就是 UI 被厨房道具盖住。
        // 真实的 Overlay 画布永远盖在所有场景之上，这里用 1 把 UI 放到相机正前方复现。
        canvas.planeDistance = 1f;

        // 让 scaler 与布局按新分辨率重算一帧。
        canvas.enabled = false;
        canvas.enabled = true;
        scaler.enabled = false;
        scaler.enabled = true;
        yield return null;
        yield return null;
        Canvas.ForceUpdateCanvases();

        float scale = canvas.scaleFactor;
        float expected = Mathf.Min(width / scaler.referenceResolution.x,
                                   height / scaler.referenceResolution.y);
        log.Add("RES " + width + "x" + height + " scaleFactor=" + scale.ToString("0.0000") +
                " 期望=" + expected.ToString("0.0000") +
                (Mathf.Abs(scale - expected) < 0.01f ? " OK" : " MISMATCH"));

        game.tablet.Open();
        yield return null;
        Canvas.ForceUpdateCanvases();
        Save(rt, width, height, Tag(width, height) + "_00_桌面");

        if (allPages)
        {
            for (int i = 0; i < TabletState.Apps.Length; i++)
            {
                game.tablet.OpenApp(TabletState.Apps[i]);
                // 评价页要等 TabletView 在 Update 里重建行，多等两帧。
                yield return null;
                if (TabletState.Apps[i] == TabletApp.Reviews) yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                Save(rt, width, height, Tag(width, height) + "_" +
                    (i + 1).ToString("00") + "_" + TabletState.Label(TabletState.Apps[i]));
            }
        }

        game.tablet.Close();
        yield return null;

        cam.targetTexture = null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = null;
        rt.Release();
        Destroy(rt);
        yield return null;
    }

    static string Tag(int width, int height)
    {
        return width + "x" + height;
    }

    void Save(RenderTexture rt, int width, int height, string baseName)
    {
        // ScreenSpaceCamera 的画布是在相机渲染时画的；这里相机不参与主循环（enabled=false），
        // 必须手动 Render() 一次，否则 RT 里只有 clearColor —— 六张图会一模一样且全黑。
        shotCamera.Render();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        byte[] png = tex.EncodeToPNG();
        Destroy(tex);

        string path = Path.Combine(EvidenceDirectory, baseName + ".png");
        File.WriteAllBytes(path, png);
        log.Add("SHOT " + baseName + " -> " + png.Length + " B");
    }

    void SeedReviews(KitchenGame owner, int count)
    {
        owner.model.reviews.Reset("S2-SHOT");
        for (int i = 0; i < count; i++)
        {
            string comment = i == count - 1
                ? "土豆饼的边缘煎得刚好，咬下去有点脆，里面的土豆泥是热的，火腿片没有抢味。"
                  + "唯一想说的是等得稍微久了一点，不过端上来的时候盘子上还是干净的，"
                  + "酱汁没有淌到外面，整体我很满意，下次还会点这一家，也推荐给同事。"
                : "第 " + (i + 1) + " 份：味道稳定，出餐也快。";
            owner.model.reviews.Add(new ReviewEntry(
                "S2-SHOT-R" + i, "ORDER-SHOT" + i, "Customer0" + (i % 3 + 1), "客人" + (i + 1),
                3 + (i % 3), comment, "review/ORDER-SHOT" + i,
                false, false, false, 10f + i, i + 1,
                new[] { new[] { Ingredient.Potato, Ingredient.Ham } }, false));
        }
    }

    void Finish()
    {
        string path = Path.Combine(EvidenceDirectory, "shots.txt");
        var sb = new StringBuilder();
        sb.AppendLine("S2 · 平板五软件截图取景（人工验收用，不入库）");
        sb.AppendLine("Unity: " + Application.unityVersion);
        sb.AppendLine("OS: " + SystemInfo.operatingSystem);
        sb.AppendLine("Graphics: " + SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName);
        sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine();
        foreach (string line in log) sb.AppendLine(line);
        Directory.CreateDirectory(EvidenceDirectory);
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        Debug.Log("M3_S2_SHOTS_DONE " + log.Count + " -> " + EvidenceDirectory);
        UnityEditor.SessionState.SetBool("MeowKitchen.S2ShotFinished", true);
        UnityEditor.EditorApplication.isPlaying = false;
    }
}
#endif
