using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        /// <summary>
        /// ADR-001 · I-42：真实世界相机 RenderTexture 取图，整个渲染/读回/编码窗口内隐藏 uGUI。
        ///
        /// 01/02/03/05 与 m2-01 使用 world.cameraView 的原视角，不依赖窗口帧缓冲或前台可见性。
        /// `CaptureLayout()` 自建正交相机 RenderTexture，本来就不含 Overlay Canvas，不得调用这里。
        /// </summary>
        IEnumerator CaptureWorldScreenshot(string path)
        {
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            bool[] originalEnabled = new bool[canvases.Length];
            for (int i = 0; i < canvases.Length; i++) originalEnabled[i] = canvases[i].enabled;
            Camera camera = null;
            RenderTexture originalTarget = null;
            RenderTexture originalActive = null;
            RenderTexture target = null;
            Texture2D image = null;
            bool renderStateSaved = false;
            bool written = false;

            try
            {
                // 包括 inactive Canvas；后台不依赖 EndOfFrame，调用者已经等待并刷新了场景。
                for (int i = 0; i < canvases.Length; i++)
                {
                    if (canvases[i] != null) canvases[i].enabled = false;
                }

                yield return null;

                camera = world != null ? world.cameraView : null;
                if (camera == null) throw new InvalidOperationException("world camera missing: " + path);
                int width = Screen.width, height = Screen.height;
                if (width <= 0 || height <= 0) throw new InvalidOperationException("invalid capture dimensions: " + width + "x" + height);
                originalTarget = camera.targetTexture;
                originalActive = RenderTexture.active;
                renderStateSaved = true;

                Debug.Log("WORLD_CAPTURE_BEGIN pipeline=world.cameraView.Render->ARGB32/sRGB RenderTexture->ReadPixels->PNG"
                    + " size=" + width + "x" + height + " canvases_hidden=" + canvases.Length + " path=" + path);
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                if (!target.Create() || !target.IsCreated()) throw new InvalidOperationException("cannot create world capture RenderTexture: " + path);
                image = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                image.Apply(false, false);

                // 只比较 RGB，透明度差异不能把全黑/纯色帧伪装成有效世界画面。
                Color32[] pixels = image.GetPixels32();
                if (pixels == null || pixels.Length == 0 || pixels.LongLength != (long)width * height)
                    throw new InvalidOperationException("world capture pixels missing or incomplete: " + path);
                Color32 first = pixels[0];
                bool varied = false;
                for (int i = 1; i < pixels.Length; i++)
                {
                    if (pixels[i].r != first.r || pixels[i].g != first.g || pixels[i].b != first.b)
                    {
                        varied = true;
                        break;
                    }
                }
                if (!varied) throw new InvalidOperationException("world capture is solid RGB ("
                    + first.r + "," + first.g + "," + first.b + "): " + path);

                byte[] png = image.EncodeToPNG();
                if (png == null || png.Length == 0) throw new InvalidOperationException("EncodeToPNG returned no data: " + path);
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllBytes(path, png);
                if (!File.Exists(path) || new FileInfo(path).Length != png.LongLength)
                    throw new IOException("world capture PNG missing or incomplete after write: " + path);
                written = true;
                Debug.Log("WORLD_CAPTURE_WRITTEN pipeline=world-camera-RT size=" + width + "x" + height
                    + " rgb_non_solid=true bytes=" + png.Length + " path=" + path);
            }
            finally
            {
                try
                {
                    if (renderStateSaved)
                    {
                        if (camera != null) camera.targetTexture = originalTarget;
                        RenderTexture.active = originalActive;
                    }
                    if (target != null) { target.Release(); UnityEngine.Object.Destroy(target); }
                    if (image != null) UnityEngine.Object.Destroy(image);
                }
                finally
                {
                    // 每个 Canvas 都回到捕获前的值，绝不能统一写 true。
                    for (int i = 0; i < canvases.Length; i++)
                    {
                        if (canvases[i] != null) canvases[i].enabled = originalEnabled[i];
                    }
                    Debug.Log("WORLD_CAPTURE_RESTORED camera_target/RT_active/Canvas.enabled path=" + path);
                    if (!written) Debug.LogError("WORLD_CAPTURE_FAILED pipeline=world-camera-RT path=" + path);
                }
            }
        }
    }
}
