#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using MeowKitchen;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ADR-001 · S3 本地截图取景器。
/// 不依赖 ScreenCapture 的 Game 视图尺寸：把真实 Overlay Canvas 临时切成
/// ScreenSpaceCamera，按 1280×720 / 1440×900 / 1920×1080 的 RenderTexture
/// 重算 CanvasScaler，并抓取正常、长订单、加工、火情、失焦遮罩五种 HUD 状态。
/// 图片只写 outputs/M3-S3/shots，不入库；真实鼠标和真人试玩不在这里判定。
/// </summary>
public class S3UiShotProbe : MonoBehaviour
{
    static string evidenceRoot;
    readonly List<string> log = new List<string>();
    KitchenGame game;
    HudView hud;
    Canvas canvas;
    CanvasScaler scaler;
    Camera shotCamera;
    GameObject floorProbe;
    int shotCount;
    int failureCount;

    public static string EvidenceRoot
    {
        get
        {
            if (!string.IsNullOrEmpty(evidenceRoot)) return evidenceRoot;
            evidenceRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/M3-S3"));
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-evidence-dir") { evidenceRoot = Path.GetFullPath(args[i + 1]); break; }
            return evidenceRoot;
        }
    }

    static string ShotsDirectory
    {
        get
        {
            string root = EvidenceRoot;
            if (string.Equals(new DirectoryInfo(root).Name, "shots", StringComparison.OrdinalIgnoreCase)) return root;
            return Path.Combine(root, "shots");
        }
    }

    IEnumerator Start()
    {
        game = UnityEngine.Object.FindObjectOfType<KitchenGame>();
        if (game != null)
        {
            game.enabled = false;
            game.StopAllCoroutines();
            game.automated = false;
            hud = game.hudView;
            if (hud != null) hud.enabled = false; // 截图由手动 Refresh 决定，LateUpdate 不得改回真实焦点。
        }

        yield return null;
        yield return null;

        if (hud == null && game != null) hud = game.hudView;
        canvas = hud != null ? hud.Canvas : null;
        scaler = hud != null ? hud.Scaler : null;
        if (game == null || hud == null || canvas == null || scaler == null || hud.Frame == null)
        {
            AddFailure("真实场景没有可截图的 KitchenGame / HudView / Canvas / Scaler / Frame");
            Finish();
            yield break;
        }

        Directory.CreateDirectory(ShotsDirectory);
        RenderMode savedMode = canvas.renderMode;
        Camera savedCamera = canvas.worldCamera;
        float savedPlaneDistance = canvas.planeDistance;

        shotCamera = CreateShotCamera();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = shotCamera;
        canvas.planeDistance = 1f;

        int[][] resolutions = {
            new[] { 1280, 720 },
            new[] { 1440, 900 },
            new[] { 1920, 1080 },
        };

        for (int i = 0; i < resolutions.Length; i++)
            yield return GuardedCapture(resolutions[i][0], resolutions[i][1]);

        canvas.renderMode = savedMode;
        canvas.worldCamera = savedCamera;
        canvas.planeDistance = savedPlaneDistance;
        Canvas.ForceUpdateCanvases();
        if (shotCamera != null) UnityEngine.Object.Destroy(shotCamera.gameObject);
        shotCamera = null;
        yield return null;
        Finish();
    }

    IEnumerator GuardedCapture(int width, int height)
    {
        IEnumerator inner = CaptureResolution(width, height);
        while (true)
        {
            bool hasNext = false;
            object current = null;
            Exception error = null;
            try
            {
                hasNext = inner.MoveNext();
                if (hasNext) current = inner.Current;
            }
            catch (Exception e)
            {
                error = e;
            }

            if (error != null)
            {
                AddFailure(width + "x" + height + " 截图异常：" + error);
                yield break;
            }
            if (!hasNext) yield break;
            yield return current;
        }
    }

    Camera CreateShotCamera()
    {
        Camera source = game.world != null ? game.world.cameraView : null;
        var go = new GameObject("S3 HUD Shot Camera");
        var camera = go.AddComponent<Camera>();
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = source != null ? source.backgroundColor : new Color(.79f, .84f, .79f, 1f);
        camera.nearClipPlane = .01f;
        camera.farClipPlane = 1000f;
        camera.fieldOfView = source != null ? source.fieldOfView : 58f;
        camera.cullingMask = source != null ? source.cullingMask : ~0;
        if (source != null) camera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        else camera.transform.SetPositionAndRotation(new Vector3(0f, 2f, -6f), Quaternion.Euler(20f, 0f, 0f));
        return camera;
    }

    IEnumerator CaptureResolution(int width, int height)
    {
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.name = "S3 HUD " + width + "x" + height;
        rt.antiAliasing = 1;
        rt.Create();
        shotCamera.aspect = width / (float)height;
        shotCamera.targetTexture = rt;

        canvas.enabled = false;
        canvas.enabled = true;
        scaler.enabled = false;
        scaler.enabled = true;
        yield return null;
        yield return null;
        Canvas.ForceUpdateCanvases();

        float expectedScale = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
        bool scaleOk = Mathf.Abs(canvas.scaleFactor - expectedScale) <= .01f;
        if (!scaleOk) AddFailure(width + "x" + height + " scaleFactor=" + Fmt(canvas.scaleFactor) + " expected=" + Fmt(expectedScale));
        else log.Add("RES " + width + "x" + height + " scaleFactor=" + Fmt(canvas.scaleFactor) + " OK");

        yield return ConfigureNormal();
        Save(rt, "ui-" + width + "x" + height + "-01-normal.PNG");

        yield return ConfigureLongOrder();
        Save(rt, "ui-" + width + "x" + height + "-02-long-order.PNG");

        yield return ConfigureProcessing();
        Save(rt, "ui-" + width + "x" + height + "-03-processing.PNG");

        yield return ConfigureFire();
        Save(rt, "ui-" + width + "x" + height + "-04-fire.PNG");

        yield return ConfigureFocusMask();
        Save(rt, "ui-" + width + "x" + height + "-05-focus-mask.PNG");

        shotCamera.targetTexture = null;
        rt.Release();
        UnityEngine.Object.Destroy(rt);
        yield return null;
    }

    IEnumerator ConfigureNormal()
    {
        game.model.Reset();
        game.started = true;
        game.menuOpen = false;
        game.confirmRestart = false;
        game.tablet.Close();
        game.model.held = new Item(Kind.CookedPotato);
        game.model.message = "现在可以开始下一道工序";
        SetFocus(null);
        SetFloorFocus(null);
        hud.Refresh(true);
        yield return null;
        Canvas.ForceUpdateCanvases();
    }

    IEnumerator ConfigureLongOrder()
    {
        game.model.Reset();
        game.model.book.index = 2;
        game.started = true;
        game.menuOpen = false;
        game.tablet.Close();
        var plate = new Item(Kind.Plate);
        plate.cakes.Add(new Item(Kind.OpenCake));
        plate.cakes.Add(new Item(Kind.OpenCake));
        game.model.held = new Item(Kind.CookedPotato);
        game.model.WorkPlate(plate, .75f);
        ReplaceFloorProbe(plate);
        SetFocus(null);
        SetFloorFocus(floorProbe.GetComponent<FloorTarget>());
        hud.Refresh(true);
        yield return null;
        Canvas.ForceUpdateCanvases();
    }

    IEnumerator ConfigureProcessing()
    {
        if (floorProbe != null) UnityEngine.Object.Destroy(floorProbe);
        floorProbe = null;
        game.model.Reset();
        game.started = true;
        game.menuOpen = false;
        game.tablet.Close();
        game.model.held = null;
        game.model.slots[Spot.Board] = new Item(Kind.Potato);
        game.model.Work(Spot.Board, game.settings.processingSeconds * .55f);
        SetFloorFocus(null);
        SetFocus(StationAt(Spot.Board));
        hud.Refresh(true);
        yield return null;
        Canvas.ForceUpdateCanvases();
    }

    IEnumerator ConfigureFire()
    {
        if (floorProbe != null) UnityEngine.Object.Destroy(floorProbe);
        floorProbe = null;
        game.model.Reset();
        game.started = true;
        game.menuOpen = false;
        game.tablet.Close();
        game.model.pan = new Item(Kind.OpenCake);
        game.model.pan.burnt = true;
        game.model.bakeTime = game.settings.bakingStageSeconds * 4f;
        game.model.held = new Item(Kind.Extinguisher);
        SetFloorFocus(null);
        SetFocus(StationAt(Spot.Pan));
        hud.Refresh(true);
        yield return null;
        Canvas.ForceUpdateCanvases();
    }

    IEnumerator ConfigureFocusMask()
    {
        if (floorProbe != null) UnityEngine.Object.Destroy(floorProbe);
        floorProbe = null;
        game.model.Reset();
        game.started = true;
        game.menuOpen = false;
        game.tablet.Close();
        SetFocus(null);
        SetFloorFocus(null);
        hud.Refresh(false);
        yield return null;
        Canvas.ForceUpdateCanvases();
    }

    void Save(RenderTexture rt, string fileName)
    {
        int width = rt.width;
        int height = rt.height;
        shotCamera.Render();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            string path = Path.Combine(ShotsDirectory, fileName);
            File.WriteAllBytes(path, png);
            int variance = PixelVariance(texture);
            shotCount++;
            log.Add("SHOT " + fileName + " -> " + png.Length + " B variance=" + variance + " path=" + path);
            if (png.Length < 1024 || variance < 2) AddFailure(fileName + " 太小或近似纯色");
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(texture);
        }
    }

    void ReplaceFloorProbe(Item plate)
    {
        if (floorProbe != null) UnityEngine.Object.Destroy(floorProbe);
        floorProbe = new GameObject("S3 Shot Floor Plate");
        var floor = floorProbe.AddComponent<FloorTarget>();
        floor.item = plate;
    }

    StationTarget StationAt(Spot spot)
    {
        StationTarget target;
        return game.world != null && game.world.stations.TryGetValue(spot, out target) ? target : null;
    }

    void SetFocus(StationTarget target)
    {
        SetPrivateField(game, "focus", target);
    }

    void SetFloorFocus(FloorTarget target)
    {
        SetPrivateField(game, "floorFocus", target);
    }

    static void SetPrivateField(object owner, string fieldName, object value)
    {
        if (owner == null) throw new InvalidOperationException("owner is null");
        FieldInfo field = owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (field == null) throw new MissingFieldException(owner.GetType().FullName, fieldName);
        field.SetValue(owner, value);
    }

    static int PixelVariance(Texture2D texture)
    {
        Color first = texture.GetPixel(0, 0);
        int maxDelta = 0;
        for (int y = 1; y < texture.height; y += Mathf.Max(1, texture.height / 32))
            for (int x = 1; x < texture.width; x += Mathf.Max(1, texture.width / 48))
            {
                Color pixel = texture.GetPixel(x, y);
                int delta = Mathf.RoundToInt(Mathf.Max(Mathf.Abs(pixel.r - first.r), Mathf.Max(Mathf.Abs(pixel.g - first.g), Mathf.Abs(pixel.b - first.b))) * 255f);
                if (delta > maxDelta) maxDelta = delta;
            }
        return maxDelta;
    }

    void AddFailure(string message)
    {
        failureCount++;
        log.Add("FAIL " + message);
        Debug.LogError("M3_S3_SHOTS " + message);
    }

    void Finish()
    {
        bool passed = shotCount == 15 && failureCount == 0;
        Directory.CreateDirectory(ShotsDirectory);
        var sb = new StringBuilder();
        sb.AppendLine("ADR-001 · S3 HUD 本地三档截图（人工验收用，不入库）");
        sb.AppendLine("Unity: " + Application.unityVersion);
        sb.AppendLine("OS: " + SystemInfo.operatingSystem);
        sb.AppendLine("Graphics: " + SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName);
        sb.AppendLine("Resolutions: 1280x720, 1440x900, 1920x1080");
        sb.AppendLine("States: normal, long-order, processing, fire, focus-mask");
        sb.AppendLine("Human mouse acceptance: NOT_JUDGED");
        sb.AppendLine("Human playtest acceptance: NOT_JUDGED");
        sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        sb.AppendLine();
        foreach (string line in log) sb.AppendLine(line);
        sb.AppendLine();
        sb.AppendLine("SUMMARY shots=" + shotCount + " failures=" + failureCount);
        sb.AppendLine(passed ? "M3_S3_SHOTS_PASS" : "M3_S3_SHOTS_FAIL");
        System.IO.File.WriteAllText(Path.Combine(ShotsDirectory, "shots.txt"), sb.ToString(), new UTF8Encoding(false));

        Debug.Log((passed ? "M3_S3_SHOTS_PASS" : "M3_S3_SHOTS_FAIL")
            + " shots=" + shotCount + " failures=" + failureCount + " -> " + ShotsDirectory);
        SessionState.SetBool("MeowKitchen.S3ShotPassed", passed);
        SessionState.SetBool("MeowKitchen.S3ShotFinished", true);
        if (floorProbe != null) UnityEngine.Object.Destroy(floorProbe);
        EditorApplication.isPlaying = false;
    }

    static string Fmt(float value)
    {
        return value.ToString("0.0000", CultureInfo.InvariantCulture);
    }
}
#endif