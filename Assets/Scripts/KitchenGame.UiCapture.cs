using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// ADR-001 · S6：由 -m2-smoke 驱动、只在图形设备可用时运行的 UI 证据段。
    /// 六张核心 UI 图使用真实 world.cameraView 的副本 + 临时 ScreenSpaceCamera Canvas，
    /// 按指定 RenderTexture 尺寸离屏渲染。dirty-plates 继续走 CaptureWorldScreenshot。
    /// 本 partial 只操作烟测临时夹具；settings、pref 和 cart 不写。
    /// </summary>
    public partial class KitchenGame
    {
        const int M2UiCoreWidth = 1440;
        const int M2UiCoreHeight = 900;
        const int M2UiCoreShotCount = 6;
        const int M2UiCaptureCount = 9;

        readonly List<M2UiShotRecord> m2UiShots = new List<M2UiShotRecord>();
        readonly List<string> m2UiFailures = new List<string>();
        M2UiSceneSnapshot m2UiScene;
        M2UiShotRecord m2UiCurrentShot;
        Camera m2UiShotCamera;
        string m2UiShotDirectory;
        bool m2UiCapturePassed;
        string m2UiCaptureMessage = "";
        bool m2UiPanoramaCapturePassed;
        string m2UiPanoramaCaptureMessage = "";

        /// <summary>
        /// 原 M2 全景截图仍留在 -m2-smoke 的图形分支中，先于任何 S6 fixture 运行。
        /// 这里只包装现有 CaptureWorldScreenshot：迭代异常、缺失文件和纯色图都会阻断 PASS。
        /// </summary>
        IEnumerator CaptureM2PanoramaScreenshot(string path)
        {
            m2UiPanoramaCapturePassed = false;
            m2UiPanoramaCaptureMessage = "";
            Exception setupError = null;
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                // 防止输出目录里的旧图在本次捕获异常时冒充新证据。
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e)
            {
                setupError = e;
            }
            if (setupError != null)
            {
                m2UiPanoramaCaptureMessage = "M2 panorama setup failed: " + setupError;
                Debug.LogError(m2UiPanoramaCaptureMessage);
                yield break;
            }

            IEnumerator inner = CaptureWorldScreenshot(path);
            Exception captureError = null;
            while (true)
            {
                bool hasNext = false;
                object current = null;
                Exception stepError = null;
                try
                {
                    hasNext = inner.MoveNext();
                    if (hasNext) current = inner.Current;
                }
                catch (Exception e)
                {
                    stepError = e;
                }

                if (stepError != null)
                {
                    captureError = stepError;
                    break;
                }
                if (!hasNext) break;
                yield return current;
            }

            if (captureError != null)
            {
                m2UiPanoramaCaptureMessage = "M2 panorama capture failed: " + captureError;
                Debug.LogError(m2UiPanoramaCaptureMessage);
                yield break;
            }

            try
            {
                byte[] png = File.ReadAllBytes(path);
                int width;
                int height;
                bool dimensionsOk = M2UiTryPngSize(png, out width, out height);
                bool nonSolid = png.Length >= 1024 && M2UiPngVariance(png) >= 2;
                if (!dimensionsOk || !nonSolid)
                {
                    m2UiPanoramaCaptureMessage = "M2 panorama PNG invalid: bytes=" + png.Length
                        + " dimensions=" + width + "x" + height + " nonSolid=" + nonSolid;
                    Debug.LogError(m2UiPanoramaCaptureMessage);
                    yield break;
                }

                m2UiPanoramaCapturePassed = true;
                m2UiPanoramaCaptureMessage = "M2 panorama PASS: " + width + "x" + height + " bytes=" + png.Length;
                Debug.Log(m2UiPanoramaCaptureMessage);
            }
            catch (Exception e)
            {
                m2UiPanoramaCaptureMessage = "M2 panorama verification failed: " + e;
                Debug.LogError(m2UiPanoramaCaptureMessage);
            }
        }

        /// <summary>
        /// 显式展开 S6 的嵌套协程。IEnumerator 只在这里压栈/出栈，绝不原样交给 Unity，
        /// 因而每层 MoveNext/Current 的异常都能回到 RunM2UiCapture，统一 restore 并落 FAIL。
        /// finally 同时负责逆序 Dispose，确保截图 Texture/RenderTexture 与平板临时状态先清掉。
        /// </summary>
        IEnumerator DriveM2UiEnumeratorStack(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            if (root != null) stack.Push(root);
            Exception failure = null;

            try
            {
                while (stack.Count > 0)
                {
                    IEnumerator currentEnumerator = stack.Peek();
                    bool hasNext = false;
                    object yielded = null;
                    Exception stepError = null;
                    try
                    {
                        hasNext = currentEnumerator.MoveNext();
                        if (hasNext) yielded = currentEnumerator.Current;
                    }
                    catch (Exception e)
                    {
                        stepError = e;
                    }

                    if (stepError != null)
                    {
                        failure = stepError;
                        break;
                    }

                    if (!hasNext)
                    {
                        stack.Pop();
                        DisposeM2UiEnumerator(currentEnumerator, ref failure);
                        if (failure != null) break;
                        continue;
                    }

                    IEnumerator nested = yielded as IEnumerator;
                    if (nested != null)
                    {
                        stack.Push(nested);
                        continue;
                    }

                    // 只把真正的 Unity 时间等待交回上层；嵌套协程已经在这里展开。
                    yield return yielded;
                }
            }
            finally
            {
                while (stack.Count > 0)
                    DisposeM2UiEnumerator(stack.Pop(), ref failure);
            }

            if (failure != null)
                throw new InvalidOperationException("M2 S6 nested coroutine failed", failure);
        }

        static void DisposeM2UiEnumerator(IEnumerator enumerator, ref Exception failure)
        {
            IDisposable disposable = enumerator as IDisposable;
            if (disposable == null) return;
            try
            {
                disposable.Dispose();
            }
            catch (Exception e)
            {
                if (failure == null) failure = e;
            }
        }

        IEnumerator RunM2UiCapture(string evidenceDir, bool headless)
        {
            m2UiCapturePassed = false;
            m2UiCaptureMessage = "";
            m2UiShots.Clear();
            m2UiFailures.Clear();
            m2UiCurrentShot = null;
            m2UiShotDirectory = Path.Combine(evidenceDir, "ui-s6");

            if (headless)
            {
                m2UiCapturePassed = true;
                m2UiCaptureMessage = "S6 UI capture SKIPPED (graphicsDeviceType=Null); model smoke continues";
                try
                {
                    WriteM2UiSkippedManifest(evidenceDir, m2UiCaptureMessage);
                    Debug.Log("M2_S6_UI_SKIPPED " + m2UiCaptureMessage);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("M2_S6_UI_SKIPPED manifest was not written: " + e);
                }
                yield break;
            }

            Exception preparationError = null;
            try
            {
                m2UiScene = SnapshotM2UiScene();
                PrepareM2UiCaptureScene();
            }
            catch (Exception e)
            {
                preparationError = e;
            }

            if (preparationError != null)
            {
                RestoreM2UiScene(true);
                AddM2UiFailure("S6 preparation: " + preparationError);
                FinishM2UiCapture();
                yield break;
            }

            IEnumerator steps = DriveM2UiEnumeratorStack(CaptureM2UiStates());
            try
            {
                while (true)
                {
                    bool hasNext = false;
                    object current = null;
                    Exception stepError = null;
                    try
                    {
                        hasNext = steps.MoveNext();
                        if (hasNext) current = steps.Current;
                    }
                    catch (Exception e)
                    {
                        stepError = e;
                    }

                    if (stepError != null)
                    {
                        AddM2UiFailure("S6 iterator: " + stepError);
                        break;
                    }
                    if (!hasNext) break;
                    yield return current;
                }
            }
            finally
            {
                IDisposable stepsDisposable = steps as IDisposable;
                if (stepsDisposable != null)
                {
                    try { stepsDisposable.Dispose(); }
                    catch (Exception e) { AddM2UiFailure("S6 iterator dispose: " + e); }
                }
                RestoreM2UiScene(false);
            }

            FinishM2UiCapture();
        }

        IEnumerator CaptureM2UiStates()
        {
            KitchenModel empty = M2Fixture.Formal();
            yield return CaptureM2UiShot(
                "ui-s6-empty-reviews.png", M2UiCoreWidth, M2UiCoreHeight, true,
                "empty-reviews", () => SetM2UiPlayState(empty, TabletApp.Reviews),
                () => VerifyEmptyReviews(empty));

            KitchenModel unread = M2Fixture.Formal();
            KitchenChecks.Deliver(unread, M2Fixture.PlateOf(unread.Order));
            yield return CaptureM2UiShot(
                "ui-s6-desktop-unread.png", M2UiCoreWidth, M2UiCoreHeight, true,
                "desktop-unread", () => SetM2UiPlayState(unread, TabletApp.Desktop),
                () => VerifyUnreadDesktop(unread));

            yield return CaptureM2UiShot(
                "ui-unread-hud.png", M2UiCoreWidth, M2UiCoreHeight, false,
                "hud-unread", () => SetM2UiPlayState(unread, null),
                () => VerifyUnreadHud(unread));

            KitchenModel unlock = M2Fixture.Formal();
            int newlyUnlocked = UnlockFiveM2Ingredients(unlock);
            yield return CaptureM2UiShot(
                "ui-s6-unlock-states.png", M2UiCoreWidth, M2UiCoreHeight, true,
                "unlock-states", () => SetM2UiPlayState(unlock, TabletApp.Unlocks),
                () => VerifyUnlockStates(unlock, newlyUnlocked), "unlock-states.png");

            KitchenModel baseline = M2Fixture.Formal();
            baseline.held = new Item(Kind.CookedPotato);
            baseline.message = "第一单的土豆丝已经切好；继续装盘。";
            yield return CaptureM2UiShot(
                "ui-s6-1280x720.png", 1280, 720, true,
                "hud-baseline-1280x720", () => SetM2UiPlayState(baseline, null),
                () => VerifyBaselineHud(baseline, 1280, 720));

            yield return CaptureM2UiShot(
                "ui-s6-1920x1080.png", 1920, 1080, true,
                "hud-baseline-1920x1080", () => SetM2UiPlayState(baseline, null),
                () => VerifyBaselineHud(baseline, 1920, 1080));

            KitchenModel completed = BuildM2EndModel(true);
            yield return CaptureM2UiShot(
                "ui-s6-end-state.png", M2UiCoreWidth, M2UiCoreHeight, true,
                "end-state-collected", () => SetM2UiPlayState(completed, TabletApp.Ranking),
                () => VerifyEndState(completed, true), "end-state.png");

            yield return CaptureM2DirtyPlatesShot("dirty-plates.png");

            KitchenModel pending = BuildM2EndModel(false);
            yield return CaptureM2UiShot(
                "ui-end-pending.png", M2UiCoreWidth, M2UiCoreHeight, false,
                "end-state-last-payment-pending", () => SetM2UiPlayState(pending, TabletApp.Ranking),
                () => VerifyEndState(pending, false));
        }
        IEnumerator CaptureM2UiShot(string fileName, int width, int height, bool core,
            string state, Action configure, Action verify, string alias = null)
        {
            var record = new M2UiShotRecord
            {
                FileName = fileName,
                WidthExpected = width,
                HeightExpected = height,
                Core = core,
                State = state,
                Mode = "RenderTexture+world.cameraView copy+temporary ScreenSpaceCamera Canvas",
            };
            if (!string.IsNullOrEmpty(alias)) record.Aliases.Add(alias);
            m2UiShots.Add(record);
            m2UiCurrentShot = record;

            RenderTexture rt = null;
            try
            {
                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.name = "M2 S6 UI " + width + "x" + height + " " + state;
                rt.antiAliasing = 1;
                if (!rt.Create()) throw new InvalidOperationException("RenderTexture.Create failed: " + width + "x" + height);

                m2UiShotCamera.aspect = width / (float)height;
                m2UiShotCamera.targetTexture = rt;
                Canvas canvas = hudView.Canvas;
                CanvasScaler scaler = hudView.Scaler;
                canvas.enabled = false;
                canvas.enabled = true;
                scaler.enabled = false;
                scaler.enabled = true;

                configure();
                RefreshM2UiViews();
                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();

                record.RenderDisplayWidth = Mathf.RoundToInt(canvas.renderingDisplaySize.x);
                record.RenderDisplayHeight = Mathf.RoundToInt(canvas.renderingDisplaySize.y);
                record.ScaleFactor = canvas.scaleFactor;
                record.ExpectedScale = Mathf.Min(
                    canvas.renderingDisplaySize.x / Mathf.Max(.0001f, scaler.referenceResolution.x),
                    canvas.renderingDisplaySize.y / Mathf.Max(.0001f, scaler.referenceResolution.y));

                ExpectM2Ui(canvas.renderMode == RenderMode.ScreenSpaceCamera, "temporary Canvas is ScreenSpaceCamera");
                ExpectM2Ui(Mathf.Abs(canvas.planeDistance - 1f) <= .0001f, "Canvas planeDistance is 1");
                ExpectM2Ui(scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize, "CanvasScaler uses ScaleWithScreenSize");
                ExpectM2Ui(scaler.referenceResolution.x == M2UiCoreWidth && scaler.referenceResolution.y == M2UiCoreHeight,
                    "CanvasScaler referenceResolution is 1440x900");
                ExpectM2Ui(scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand, "CanvasScaler uses Expand");
                ExpectM2Ui(Mathf.Abs(record.RenderDisplayWidth - width) <= 1 && Mathf.Abs(record.RenderDisplayHeight - height) <= 1,
                    "Canvas renderingDisplaySize follows the exact RenderTexture size");
                ExpectM2Ui(Mathf.Abs(record.ScaleFactor - record.ExpectedScale) <= .01f,
                    "actual Canvas scaleFactor derives from actual renderingDisplaySize");
                verify();

                m2UiShotCamera.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                try
                {
                    texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                    texture.Apply(false, false);
                    byte[] png = texture.EncodeToPNG();
                    if (png == null || png.Length < 1024) throw new InvalidOperationException("PNG encode is empty or too small");
                    string path = Path.Combine(m2UiShotDirectory, fileName);
                    File.WriteAllBytes(path, png);
                    int variance = M2UiPixelVariance(texture);
                    CompleteM2UiFileRecord(record, path, png, variance);
                }
                finally
                {
                    RenderTexture.active = previous;
                    UnityEngine.Object.Destroy(texture);
                }
            }
            finally
            {
                if (m2UiShotCamera != null) m2UiShotCamera.targetTexture = null;
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.Destroy(rt);
                }
                m2UiCurrentShot = null;
            }
        }

        IEnumerator CaptureM2DirtyPlatesShot(string fileName)
        {
            var record = new M2UiShotRecord
            {
                FileName = fileName,
                WidthExpected = 0,
                HeightExpected = 0,
                Core = false,
                State = "real-dish-sink-four-dirty-plates",
                Mode = "existing CaptureWorldScreenshot; all Canvases hidden during render",
            };
            m2UiShots.Add(record);
            m2UiCurrentShot = record;

            Camera source = world.cameraView;
            Vector3 savedPosition = source.transform.position;
            Quaternion savedRotation = source.transform.rotation;
            bool savedCanvasEnabled = hudView.Canvas.enabled;

            try
            {
                model = M2Fixture.Formal();
                started = true;
                menuOpen = false;
                confirmRestart = false;
                tablet.Close();
                focus = null;
                floorFocus = null;
                RefreshM2UiViews();

                Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                var plates = new List<Transform>();
                foreach (Transform candidate in all)
                    if (candidate.name.StartsWith("Dirty plate ", StringComparison.Ordinal)) plates.Add(candidate);
                if (!world.usingKitchenArt) ExpectM2Ui(plates.Count == 4, "real scene contains exactly four 'Dirty plate N' objects");
                for (int i = 0; i < plates.Count; i++)
                    ExpectM2Ui(plates[i].gameObject.activeInHierarchy, "dirty plate is active: " + plates[i].name);

                StationTarget sink;
                if (!world.stations.TryGetValue(Spot.DishSink, out sink) || sink == null)
                    throw new InvalidOperationException("DishSink station is missing");
                Vector3 target = sink.Placement(1.18f) + new Vector3(0f, 0f, .08f);
                source.transform.position = target + new Vector3(0f, .62f, -.92f);
                source.transform.LookAt(target);
                Physics.SyncTransforms();

                yield return null;
                yield return null;
                Canvas.ForceUpdateCanvases();
                string path = Path.Combine(m2UiShotDirectory, fileName);
                yield return CaptureWorldScreenshot(path);

                byte[] png = File.ReadAllBytes(path);
                ExpectM2Ui(hudView.Canvas.enabled == savedCanvasEnabled,
                    "CaptureWorldScreenshot restored the existing Canvas enabled state");
                CompleteM2UiFileRecord(record, path, png, M2UiPngVariance(png));
            }
            finally
            {
                if (source != null)
                {
                    source.transform.position = savedPosition;
                    source.transform.rotation = savedRotation;
                }
                Physics.SyncTransforms();
                m2UiCurrentShot = null;
            }
        }

        M2UiSceneSnapshot SnapshotM2UiScene()
        {
            if (world == null || world.cameraView == null)
                throw new InvalidOperationException("world.cameraView is missing");
            if (hudView == null || hudView.Canvas == null || hudView.Scaler == null || hudView.Frame == null)
                throw new InvalidOperationException("HudView/Canvas/CanvasScaler/Frame is missing");
            if (tabletView == null || tabletView.Frame == null)
                throw new InvalidOperationException("TabletView/Frame is missing");

            Canvas canvas = hudView.Canvas;
            CanvasScaler scaler = hudView.Scaler;
            return new M2UiSceneSnapshot
            {
                Model = model,
                Started = started,
                MenuOpen = menuOpen,
                Automated = automated,
                ConfirmRestart = confirmRestart,
                TabletOpen = tablet.IsOpen,
                TabletCurrent = tablet.Current,
                Focus = focus,
                FloorFocus = floorFocus,
                Yaw = yaw,
                Pitch = pitch,
                WorldCameraPosition = world.cameraView.transform.position,
                WorldCameraRotation = world.cameraView.transform.rotation,
                CanvasEnabled = canvas.enabled,
                CanvasMode = canvas.renderMode,
                CanvasCamera = canvas.worldCamera,
                CanvasPlaneDistance = canvas.planeDistance,
                ScalerEnabled = scaler.enabled,
                ScalerUiScaleMode = scaler.uiScaleMode,
                ScalerReferenceResolution = scaler.referenceResolution,
                ScalerScreenMatchMode = scaler.screenMatchMode,
                ScalerMatchWidthOrHeight = scaler.matchWidthOrHeight,
                ScalerReferencePixelsPerUnit = scaler.referencePixelsPerUnit,
                ScalerScaleFactor = scaler.scaleFactor,
                HudEnabled = hudView.enabled,
                TabletEnabled = tabletView.enabled,
                IntroEnabled = introView != null && introView.enabled,
                PauseEnabled = pauseView != null && pauseView.enabled,
            };
        }

        void PrepareM2UiCaptureScene()
        {
            Directory.CreateDirectory(m2UiShotDirectory);
            started = true;
            menuOpen = false;
            confirmRestart = false;
            automated = true;
            focus = null;
            floorFocus = null;
            tablet.Close();

            if (introView != null) introView.enabled = false;
            if (pauseView != null) pauseView.enabled = false;
            hudView.enabled = false;
            tabletView.enabled = false;

            m2UiShotCamera = CreateM2UiShotCamera(world.cameraView);
            hudView.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudView.Canvas.worldCamera = m2UiShotCamera;
            hudView.Canvas.planeDistance = 1f;
            hudView.Canvas.enabled = true;
        }

        Camera CreateM2UiShotCamera(Camera source)
        {
            var go = new GameObject("M2 S6 UI Shot Camera");
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = source.clearFlags;
            camera.backgroundColor = source.backgroundColor;
            camera.nearClipPlane = source.nearClipPlane;
            camera.farClipPlane = source.farClipPlane;
            camera.fieldOfView = source.fieldOfView;
            camera.cullingMask = source.cullingMask;
            camera.allowHDR = source.allowHDR;
            camera.allowMSAA = source.allowMSAA;
            camera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            return camera;
        }

        void SetM2UiPlayState(KitchenModel fixture, TabletApp? page)
        {
            model = fixture;
            started = true;
            menuOpen = false;
            confirmRestart = false;
            focus = null;
            floorFocus = null;
            tablet.Close();
            if (page.HasValue)
            {
                if (page.Value == TabletApp.Desktop) tablet.Open();
                else tablet.OpenApp(page.Value);
            }
            RefreshM2UiViews();
        }

        void RefreshM2UiViews()
        {
            if (introView != null) introView.Refresh();
            if (pauseView != null) pauseView.Refresh();
            hudView.Refresh(true);
            tabletView.Refresh(true);
        }

        int UnlockFiveM2Ingredients(KitchenModel fixture)
        {
            int unlocked = 0;
            string why;
            foreach (IngredientDef def in Ingredients.All)
            {
                if (def.id == Ingredient.Potato) continue;
                if (fixture.commerce.TryUnlock(def.id, out why)) unlocked++;
            }
            if (unlocked != 5) throw new InvalidOperationException("expected five free unlocks, got " + unlocked);
            return unlocked;
        }

        KitchenModel BuildM2EndModel(bool collectLastPayment)
        {
            KitchenModel fixture = M2Fixture.Formal();
            for (int i = 0; i < Orders.All.Length; i++)
            {
                OrderDef order = fixture.book.Current;
                KitchenChecks.Deliver(fixture, M2Fixture.PlateOf(order));
                if (i < Orders.All.Length - 1) KitchenChecks.Cash(fixture);
            }
            if (collectLastPayment) KitchenChecks.Cash(fixture);
            return fixture;
        }

        void VerifyEmptyReviews(KitchenModel fixture)
        {
            ExpectM2Ui(tablet.IsOpen && tablet.Current == TabletApp.Reviews, "empty-state opens the Reviews page");
            ExpectM2Ui(fixture.reviews.Count == 0, "review ledger count is 0");
            ExpectM2Ui(fixture.reviews.AverageStarsText == ReviewStore.EmptyAverageText, "average text is the true empty value");
            ExpectM2Ui(tabletView.ReviewRowCount == 0, "Reviews has zero generated review rows");
            Transform page = FindM2UiNode(tabletView.transform,
                TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.ReviewsPage);
            ExpectM2Ui(page != null && page.gameObject.activeInHierarchy, "Reviews page node is visible");
            Text summary = FindM2UiText(tabletView.transform,
                TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.ReviewsPage + "/" + TabletLayout.TabletUi.Summary);
            ExpectM2Ui(summary != null && summary.text.Contains("共 0 条") && summary.text.Contains(ReviewStore.EmptyAverageText),
                "summary renders count=0 and 暂无评分");
        }

        void VerifyUnreadDesktop(KitchenModel fixture)
        {
            ExpectM2Ui(tablet.IsOpen && tablet.Current == TabletApp.Desktop, "unread state remains on tablet Desktop");
            ExpectM2Ui(fixture.reviews.Count == 1, "one delivered review exists");
            ExpectM2Ui(fixture.HasUnreadReviews, "review remains unread while Desktop is open");
            ExpectM2Ui(fixture.rated != null, "HUD unread condition has a rated order");
            Transform dot = FindM2UiNode(hudView.transform, HudLayout.Frame + "/" + HudLayout.UnreadDot);
            Text label = FindM2UiText(hudView.transform, HudLayout.Frame + "/" + HudLayout.UnreadLabel);
            ExpectM2Ui(dot != null && dot.gameObject.activeInHierarchy, "HUD red dot is active");
            ExpectM2Ui(label != null && label.gameObject.activeInHierarchy && label.text.Contains("新评价"),
                "HUD unread label is active and readable");
            Text badge = FindM2UiText(tabletView.transform,
                TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.Desktop + "/Tile1/" + TabletLayout.TabletUi.TileBadge);
            ExpectM2Ui(badge != null && badge.text.Contains("共 1 条"), "Reviews desktop tile badge shows one review");
            ExpectM2Ui(fixture.HasUnreadReviews, "Reviews was not auto-opened and did not clear unread");
        }

        void VerifyUnreadHud(KitchenModel fixture)
        {
            ExpectM2Ui(!tablet.IsOpen, "unread HUD capture has no tablet overlay");
            ExpectM2Ui(started && !menuOpen, "unread HUD capture is in active gameplay state");
            ExpectM2Ui(fixture.reviews.UnreadCount == 1, "the same fixture still has exactly one unread review");
            ExpectM2Ui(fixture.HasUnreadReviews && fixture.rated != null, "HUD unread condition remains true");
            Transform dot = FindM2UiNode(hudView.transform, HudLayout.Frame + "/" + HudLayout.UnreadDot);
            Text label = FindM2UiText(hudView.transform, HudLayout.Frame + "/" + HudLayout.UnreadLabel);
            ExpectM2Ui(dot != null && dot.gameObject.activeInHierarchy, "HUD unread red dot is active without tablet occlusion");
            ExpectM2Ui(label != null && label.isActiveAndEnabled && label.text == "Tab · 新评价",
                "HUD Tab new-review prompt is active and readable without tablet occlusion");
        }

        void VerifyUnlockStates(KitchenModel fixture, int newlyUnlocked)
        {
            ExpectM2Ui(tablet.IsOpen && tablet.Current == TabletApp.Unlocks, "unlock-state opens the Unlocks page");
            ExpectM2Ui(newlyUnlocked == 5, "exactly five non-potato ingredients were unlocked");
            int unlockedNonPotato = 0;
            foreach (IngredientDef def in Ingredients.All)
                if (def.id != Ingredient.Potato && fixture.commerce.Unlocked(def.id)) unlockedNonPotato++;
            ExpectM2Ui(unlockedNonPotato == 5, "model reports five unlocked non-potato ingredients");

            int disabled = 0;
            int purchasedLabels = 0;
            for (int i = 0; i < 6; i++)
            {
                string row = TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.UnlocksPage + "/" +
                             TabletLayout.TabletUi.RowPrefix + i;
                Button button = FindM2UiButton(tabletView.transform, row + "/" + TabletLayout.TabletUi.RowAction);
                if (button != null && !button.interactable) disabled++;
                Text status = FindM2UiText(tabletView.transform, row + "/" + TabletLayout.TabletUi.RowStatus);
                if (status != null && status.text.Contains("已购买")) purchasedLabels++;
            }
            ExpectM2Ui(disabled == 6, "all six Unlocks action Buttons are truly non-interactable");
            ExpectM2Ui(purchasedLabels == 6, "all six rows render the purchased/grey state");
        }

        void VerifyBaselineHud(KitchenModel fixture, int width, int height)
        {
            ExpectM2Ui(!tablet.IsOpen, "baseline HUD has no tablet overlay");
            ExpectM2Ui(started && !menuOpen, "baseline HUD is in active gameplay state");
            ExpectM2Ui(fixture.held != null && fixture.held.kind == Kind.CookedPotato, "baseline HUD has a visible held item");
            ExpectM2Ui(hudView.Frame != null && hudView.Frame.gameObject.activeInHierarchy, "HUD Frame is visible");
            ExpectM2Ui(width == 1280 || width == 1920, "baseline captures one requested resolution");
            ExpectM2Ui(height == 720 || height == 1080, "baseline uses the matching requested height");
        }

        void VerifyEndState(KitchenModel fixture, bool collected)
        {
            ExpectM2Ui(tablet.IsOpen && tablet.Current == TabletApp.Ranking, "end state opens the Ranking page");
            ExpectM2Ui(fixture.ranking == KitchenModel.TopRankingPosition, "ranking is fixed at 999");
            ExpectM2Ui(fixture.ranking == M2Contract.RankingPosition, "ranking matches the frozen M2 contract");
            if (collected)
            {
                ExpectM2Ui(fixture.AllOrdersDone, "all three orders are done");
                ExpectM2Ui(fixture.book.Done, "order book is done");
                ExpectM2Ui(fixture.moneyOnTable == 0, "last payment has been collected");

                string hudPath = HudLayout.Frame + "/";
                Text titleMeta = FindM2UiText(hudView.transform, hudPath + HudLayout.TitleMeta);
                Text customer = FindM2UiText(hudView.transform, hudPath + HudLayout.OrderCustomer);
                Text request = FindM2UiText(hudView.transform, hudPath + HudLayout.OrderRequest);
                Text price = FindM2UiText(hudView.transform, hudPath + HudLayout.OrderPrice);
                ExpectM2Ui(titleMeta != null && titleMeta.isActiveAndEnabled
                    && titleMeta.text == "全部订单已完成 · 共 " + fixture.book.orders.Length + " 单",
                    "completed HUD title shows the total without an out-of-range order counter");
                ExpectM2Ui(customer != null && customer.isActiveAndEnabled && customer.text == "已全部完成",
                    "completed order card visibly reports all orders completed");
                ExpectM2Ui(request != null && request.isActiveAndEnabled && request.text == "已结算",
                    "completed order card visibly reports settlement instead of a stale recipe");
                ExpectM2Ui(price != null && price.isActiveAndEnabled
                    && price.text == "金色小鱼干  " + fixture.balance,
                    "completed HUD displays the real balance without a pending-payment amount");
                string visibleHudText = string.Empty;
                foreach (Text text in hudView.GetComponentsInChildren<Text>(true))
                    if (text.isActiveAndEnabled) visibleHudText += text.text + "\n";
                ExpectM2Ui(!visibleHudText.Contains("下一位客人"), "completed HUD never invites the next customer");
                ExpectM2Ui(!visibleHudText.Contains("0 条待收"), "completed HUD never reports zero payment pending");
            }
            else
            {
                ExpectM2Ui(!fixture.AllOrdersDone, "last payment pending keeps AllOrdersDone false");
                ExpectM2Ui(!fixture.book.Done, "order book has not advanced past the third order");
                ExpectM2Ui(fixture.moneyOnTable == Orders.All[Orders.All.Length - 1].price,
                    "the third order's full payment is still on the table");
            }
            Text big = FindM2UiText(tabletView.transform,
                TabletLayout.TabletUi.Frame + "/" + TabletLayout.TabletUi.RankingPage + "/" + TabletLayout.TabletUi.Big);
            ExpectM2Ui(big != null && big.text.Contains("999"), "Ranking page text visibly contains 999");
        }
        void ExpectM2Ui(bool condition, string message)
        {
            if (m2UiCurrentShot != null) m2UiCurrentShot.Checks.Add((condition ? "PASS " : "FAIL ") + message);
            if (!condition) AddM2UiFailure(message);
        }

        void AddM2UiFailure(string message)
        {
            string value = string.IsNullOrEmpty(message) ? "unknown S6 UI failure" : message;
            m2UiFailures.Add(value);
            Debug.LogError("M2_S6_UI_FAIL " + value);
        }

        void CompleteM2UiFileRecord(M2UiShotRecord record, string path, byte[] png, int variance)
        {
            record.FileName = Path.GetFileName(path);
            record.PngBytes = png != null ? png.Length : 0;
            record.Sha256 = png != null && png.Length > 0 ? M2UiSha256(png) : "";
            record.Variance = variance;
            record.NonSolid = record.PngBytes >= 1024 && variance >= 2;

            int width;
            int height;
            bool dimensionsParsed = M2UiTryPngSize(png, out width, out height);
            record.Width = dimensionsParsed ? width : 0;
            record.Height = dimensionsParsed ? height : 0;
            bool dimensionsOk = dimensionsParsed && (record.WidthExpected == 0
                || (width == record.WidthExpected && height == record.HeightExpected));
            record.DimensionsOk = dimensionsOk;

            if (!File.Exists(path)) record.Checks.Add("FAIL output file exists");
            else record.Checks.Add("PASS output file exists");
            if (!dimensionsOk)
                AddM2UiFailure(record.FileName + " PNG dimensions " + record.Width + "x" + record.Height
                    + " do not match " + record.WidthExpected + "x" + record.HeightExpected);
            if (!record.NonSolid)
                AddM2UiFailure(record.FileName + " PNG is too small or approximately solid color");

            foreach (string alias in record.Aliases)
            {
                string aliasPath = Path.Combine(m2UiShotDirectory, alias);
                File.WriteAllBytes(aliasPath, png);
                byte[] aliasBytes = File.ReadAllBytes(aliasPath);
                string aliasHash = M2UiSha256(aliasBytes);
                if (aliasHash != record.Sha256)
                {
                    record.Checks.Add("FAIL alias byte identity " + alias);
                    AddM2UiFailure(alias + " is not byte-identical to " + record.FileName);
                }
                else record.Checks.Add("PASS alias byte identity " + alias);
            }

            record.Success = record.DimensionsOk && record.NonSolid && record.Sha256.Length > 0 && M2UiRecordChecksPassed(record);
            record.Status = record.Success ? "PASS" : "FAIL";
            if (!record.Success) AddM2UiFailure(record.FileName + " status is FAIL");
        }

        void RestoreM2UiScene(bool includeAlreadyRestored)
        {
            M2UiSceneSnapshot snapshot = m2UiScene;
            m2UiScene = null;
            if (snapshot == null) return;

            try
            {
                if (m2UiShotCamera != null)
                {
                    m2UiShotCamera.targetTexture = null;
                    UnityEngine.Object.Destroy(m2UiShotCamera.gameObject);
                    m2UiShotCamera = null;
                }

                model = snapshot.Model;
                started = snapshot.Started;
                menuOpen = snapshot.MenuOpen;
                automated = snapshot.Automated;
                confirmRestart = snapshot.ConfirmRestart;
                focus = snapshot.Focus;
                floorFocus = snapshot.FloorFocus;
                yaw = snapshot.Yaw;
                pitch = snapshot.Pitch;

                if (world != null && world.cameraView != null)
                {
                    world.cameraView.transform.position = snapshot.WorldCameraPosition;
                    world.cameraView.transform.rotation = snapshot.WorldCameraRotation;
                }

                Canvas canvas = hudView != null ? hudView.Canvas : null;
                CanvasScaler scaler = hudView != null ? hudView.Scaler : null;
                if (canvas != null)
                {
                    canvas.renderMode = snapshot.CanvasMode;
                    canvas.worldCamera = snapshot.CanvasCamera;
                    canvas.planeDistance = snapshot.CanvasPlaneDistance;
                    canvas.enabled = snapshot.CanvasEnabled;
                }
                if (scaler != null)
                {
                    scaler.uiScaleMode = snapshot.ScalerUiScaleMode;
                    scaler.referenceResolution = snapshot.ScalerReferenceResolution;
                    scaler.screenMatchMode = snapshot.ScalerScreenMatchMode;
                    scaler.matchWidthOrHeight = snapshot.ScalerMatchWidthOrHeight;
                    scaler.referencePixelsPerUnit = snapshot.ScalerReferencePixelsPerUnit;
                    scaler.scaleFactor = snapshot.ScalerScaleFactor;
                    scaler.enabled = snapshot.ScalerEnabled;
                }

                tablet.Close();
                if (snapshot.TabletOpen)
                {
                    if (snapshot.TabletCurrent == TabletApp.Desktop) tablet.Open();
                    else tablet.OpenApp(snapshot.TabletCurrent);
                }

                if (hudView != null) hudView.enabled = snapshot.HudEnabled;
                if (tabletView != null) tabletView.enabled = snapshot.TabletEnabled;
                if (introView != null) introView.enabled = snapshot.IntroEnabled;
                if (pauseView != null) pauseView.enabled = snapshot.PauseEnabled;

                // 公共 model 已切回快照实例；同步重建 viewRoot，避免世界视觉仍引用 fixture model。
                RefreshVisuals(true);

                Canvas.ForceUpdateCanvases();
                if (!includeAlreadyRestored && snapshot.Model != null)
                {
                    if (hudView != null) hudView.Refresh(true);
                    if (tabletView != null) tabletView.Refresh(true);
                    if (introView != null) introView.Refresh();
                    if (pauseView != null) pauseView.Refresh();
                }
            }
            catch (Exception e)
            {
                AddM2UiFailure("S6 restore: " + e);
            }
            finally
            {
                m2UiCurrentShot = null;
                Physics.SyncTransforms();
            }
        }

        void FinishM2UiCapture()
        {
            try
            {
                int coreCaptured = 0;
                int corePassed = 0;
                int passedImages = 0;
                foreach (M2UiShotRecord shot in m2UiShots)
                {
                    if (shot.Core && File.Exists(Path.Combine(m2UiShotDirectory, shot.FileName))) coreCaptured++;
                    if (shot.Core && shot.Success) corePassed++;
                    if (shot.Success) passedImages++;
                }

                bool coreComplete = coreCaptured == M2UiCoreShotCount && corePassed == M2UiCoreShotCount;
                bool aliasesComplete = M2UiRequiredAliasesValid();
                bool passed = m2UiFailures.Count == 0 && m2UiShots.Count == M2UiCaptureCount
                    && passedImages == M2UiCaptureCount && coreComplete && aliasesComplete;
                WriteM2UiManifest(EvidenceDirectory, passed, coreCaptured, corePassed, passedImages, aliasesComplete);
                m2UiCapturePassed = passed;
                m2UiCaptureMessage = passed
                    ? "S6 UI capture PASS: core=" + corePassed + "/6, images=" + passedImages + "/9, aliases=2"
                    : "S6 UI capture FAIL: " + FirstM2UiFailure();
                Debug.Log((passed ? "M2_S6_UI_PASS " : "M2_S6_UI_FAIL ") + m2UiCaptureMessage);
            }
            catch (Exception e)
            {
                m2UiCapturePassed = false;
                m2UiCaptureMessage = "S6 UI manifest/finalization failed: " + e;
                Debug.LogError("M2_S6_UI_FAIL " + m2UiCaptureMessage);
            }
        }

        bool M2UiRequiredAliasesValid()
        {
            return M2UiAliasValid("ui-s6-unlock-states.png", "unlock-states.png")
                && M2UiAliasValid("ui-s6-end-state.png", "end-state.png");
        }

        bool M2UiAliasValid(string sourceName, string alias)
        {
            M2UiShotRecord source = m2UiShots.Find(s => s.FileName == sourceName);
            if (source == null || !source.Success) return false;
            string path = Path.Combine(m2UiShotDirectory, alias);
            if (!File.Exists(path)) return false;
            return M2UiSha256(File.ReadAllBytes(path)) == source.Sha256;
        }

        string FirstM2UiFailure()
        {
            return m2UiFailures.Count > 0 ? m2UiFailures[0] : "incomplete S6 image set";
        }

        static bool M2UiRecordChecksPassed(M2UiShotRecord record)
        {
            foreach (string check in record.Checks)
                if (check.StartsWith("FAIL ", StringComparison.Ordinal)) return false;
            return true;
        }

        static Transform FindM2UiNode(Transform root, string path)
        {
            return root == null || string.IsNullOrEmpty(path) ? null : root.Find(path);
        }

        static Text FindM2UiText(Transform root, string path)
        {
            Transform node = FindM2UiNode(root, path);
            return node != null ? node.GetComponent<Text>() : null;
        }

        static Button FindM2UiButton(Transform root, string path)
        {
            Transform node = FindM2UiNode(root, path);
            return node != null ? node.GetComponent<Button>() : null;
        }
        void WriteM2UiSkippedManifest(string evidenceDir, string reason)
        {
            Directory.CreateDirectory(evidenceDir);
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"stage\": \"ADR-001 S6\",");
            sb.AppendLine("  \"status\": \"SKIPPED\",");
            sb.AppendLine("  \"reason\": " + ReviewStore.Q(reason) + ",");
            sb.AppendLine("  \"imagesCreated\": false,");
            sb.AppendLine("  \"modelSmokeContinues\": true,");
            sb.AppendLine("  \"imageDirectory\": " + ReviewStore.Q(Path.Combine(evidenceDir, "ui-s6")));
            sb.AppendLine("}");
            File.WriteAllText(Path.Combine(evidenceDir, "ui-s6-manifest.json"), sb.ToString(), new UTF8Encoding(false));
        }

        void WriteM2UiManifest(string evidenceDir, bool passed, int coreCaptured, int corePassed,
            int passedImages, bool aliasesComplete)
        {
            Directory.CreateDirectory(evidenceDir);
            Directory.CreateDirectory(m2UiShotDirectory);
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"stage\": \"ADR-001 S6\",");
            sb.AppendLine("  \"status\": " + ReviewStore.Q(passed ? "PASS" : "FAIL") + ",");
            sb.AppendLine("  \"time\": " + ReviewStore.Q(DateTime.Now.ToString("o", CultureInfo.InvariantCulture)) + ",");
            sb.AppendLine("  \"unity\": " + ReviewStore.Q(Application.unityVersion) + ",");
            sb.AppendLine("  \"os\": " + ReviewStore.Q(SystemInfo.operatingSystem) + ",");
            sb.AppendLine("  \"graphics\": " + ReviewStore.Q(SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName) + ",");
            sb.AppendLine("  \"imageDirectory\": " + ReviewStore.Q(m2UiShotDirectory) + ",");
            sb.AppendLine("  \"expectedCoreUiShots\": " + M2UiCoreShotCount + ",");
            sb.AppendLine("  \"capturedCoreUiShots\": " + coreCaptured + ",");
            sb.AppendLine("  \"passedCoreUiShots\": " + corePassed + ",");
            sb.AppendLine("  \"passedImages\": " + passedImages + ",");
            sb.AppendLine("  \"expectedImages\": " + M2UiCaptureCount + ",");
            sb.AppendLine("  \"requiredAliasesValid\": " + ReviewStore.B(aliasesComplete) + ",");
            sb.AppendLine("  \"coreNames\": [");
            sb.AppendLine("    \"ui-s6-empty-reviews.png\",");
            sb.AppendLine("    \"ui-s6-desktop-unread.png\",");
            sb.AppendLine("    \"ui-s6-unlock-states.png\",");
            sb.AppendLine("    \"ui-s6-1280x720.png\",");
            sb.AppendLine("    \"ui-s6-1920x1080.png\",");
            sb.AppendLine("    \"ui-s6-end-state.png\"");
            sb.AppendLine("  ],");
            sb.AppendLine("  \"supplementaryNames\": [\"dirty-plates.png\", \"ui-end-pending.png\", \"ui-unread-hud.png\"],");
            sb.AppendLine("  \"aliases\": [\"unlock-states.png\", \"end-state.png\"],");
            sb.AppendLine("  \"failures\": [");
            for (int i = 0; i < m2UiFailures.Count; i++)
                sb.AppendLine("    " + ReviewStore.Q(m2UiFailures[i]) + (i + 1 < m2UiFailures.Count ? "," : ""));
            sb.AppendLine("  ],");
            sb.AppendLine("  \"files\": [");
            for (int i = 0; i < m2UiShots.Count; i++)
            {
                M2UiShotRecord shot = m2UiShots[i];
                sb.AppendLine("    {");
                sb.AppendLine("      \"file\": " + ReviewStore.Q(shot.FileName) + ",");
                sb.AppendLine("      \"state\": " + ReviewStore.Q(shot.State) + ",");
                sb.AppendLine("      \"mode\": " + ReviewStore.Q(shot.Mode) + ",");
                sb.AppendLine("      \"core\": " + ReviewStore.B(shot.Core) + ",");
                sb.AppendLine("      \"width\": " + shot.Width + ",");
                sb.AppendLine("      \"height\": " + shot.Height + ",");
                sb.AppendLine("      \"renderDisplay\": " + ReviewStore.Q(shot.RenderDisplayWidth + "x" + shot.RenderDisplayHeight) + ",");
                sb.AppendLine("      \"scaleFactor\": " + shot.ScaleFactor.ToString("0.0000", CultureInfo.InvariantCulture) + ",");
                sb.AppendLine("      \"expectedScale\": " + shot.ExpectedScale.ToString("0.0000", CultureInfo.InvariantCulture) + ",");
                sb.AppendLine("      \"pngBytes\": " + shot.PngBytes + ",");
                sb.AppendLine("      \"sha256\": " + ReviewStore.Q(shot.Sha256) + ",");
                sb.AppendLine("      \"sampleVariance\": " + shot.Variance + ",");
                sb.AppendLine("      \"nonSolid\": " + ReviewStore.B(shot.NonSolid) + ",");
                sb.AppendLine("      \"dimensionsExact\": " + ReviewStore.B(shot.DimensionsOk) + ",");
                sb.AppendLine("      \"aliases\": [");
                for (int a = 0; a < shot.Aliases.Count; a++)
                    sb.AppendLine("        " + ReviewStore.Q(shot.Aliases[a]) + (a + 1 < shot.Aliases.Count ? "," : ""));
                sb.AppendLine("      ],");
                sb.AppendLine("      \"semanticChecks\": [");
                for (int c = 0; c < shot.Checks.Count; c++)
                    sb.AppendLine("        " + ReviewStore.Q(shot.Checks[c]) + (c + 1 < shot.Checks.Count ? "," : ""));
                sb.AppendLine("      ],");
                sb.AppendLine("      \"status\": " + ReviewStore.Q(shot.Status));
                sb.AppendLine("    }" + (i + 1 < m2UiShots.Count ? "," : ""));
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            File.WriteAllText(Path.Combine(evidenceDir, "ui-s6-manifest.json"), sb.ToString(), new UTF8Encoding(false));
        }

        static bool M2UiTryPngSize(byte[] png, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (png == null || png.Length < 24) return false;
            if (png[0] != 137 || png[1] != 80 || png[2] != 78 || png[3] != 71) return false;
            width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
            height = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
            return width > 0 && height > 0;
        }

        static int M2UiPngVariance(byte[] png)
        {
            if (png == null || png.Length == 0) return 0;
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                if (!texture.LoadImage(png)) return 0;
                return M2UiPixelVariance(texture);
            }
            finally
            {
                UnityEngine.Object.Destroy(texture);
            }
        }

        static int M2UiPixelVariance(Texture2D texture)
        {
            if (texture == null || texture.width < 2 || texture.height < 2) return 0;
            Color first = texture.GetPixel(1, 1);
            int maxDelta = 0;
            int stepX = Mathf.Max(1, texture.width / 48);
            int stepY = Mathf.Max(1, texture.height / 32);
            for (int y = 1; y < texture.height; y += stepY)
            {
                for (int x = 1; x < texture.width; x += stepX)
                {
                    Color pixel = texture.GetPixel(x, y);
                    int delta = Mathf.RoundToInt(Mathf.Max(
                        Mathf.Abs(pixel.r - first.r),
                        Mathf.Max(Mathf.Abs(pixel.g - first.g), Mathf.Abs(pixel.b - first.b))) * 255f);
                    if (delta > maxDelta) maxDelta = delta;
                }
            }
            return maxDelta;
        }

        static string M2UiSha256(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            using (SHA256 algorithm = SHA256.Create())
            {
                byte[] digest = algorithm.ComputeHash(bytes);
                var sb = new StringBuilder("sha256:");
                for (int i = 0; i < digest.Length; i++) sb.Append(digest[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        sealed class M2UiShotRecord
        {
            public string FileName;
            public string State;
            public string Mode;
            public bool Core;
            public int WidthExpected;
            public int HeightExpected;
            public int Width;
            public int Height;
            public int RenderDisplayWidth;
            public int RenderDisplayHeight;
            public float ScaleFactor;
            public float ExpectedScale;
            public int PngBytes;
            public string Sha256 = "";
            public int Variance;
            public bool NonSolid;
            public bool DimensionsOk;
            public bool Success;
            public string Status = "FAIL";
            public readonly List<string> Checks = new List<string>();
            public readonly List<string> Aliases = new List<string>();
        }

        sealed class M2UiSceneSnapshot
        {
            public KitchenModel Model;
            public bool Started;
            public bool MenuOpen;
            public bool Automated;
            public bool ConfirmRestart;
            public bool TabletOpen;
            public TabletApp TabletCurrent;
            public StationTarget Focus;
            public FloorTarget FloorFocus;
            public float Yaw;
            public float Pitch;
            public Vector3 WorldCameraPosition;
            public Quaternion WorldCameraRotation;
            public bool CanvasEnabled;
            public RenderMode CanvasMode;
            public Camera CanvasCamera;
            public float CanvasPlaneDistance;
            public bool ScalerEnabled;
            public CanvasScaler.ScaleMode ScalerUiScaleMode;
            public Vector2 ScalerReferenceResolution;
            public CanvasScaler.ScreenMatchMode ScalerScreenMatchMode;
            public float ScalerMatchWidthOrHeight;
            public float ScalerReferencePixelsPerUnit;
            public float ScalerScaleFactor;
            public bool HudEnabled;
            public bool TabletEnabled;
            public bool IntroEnabled;
            public bool PauseEnabled;
        }
    }
}


