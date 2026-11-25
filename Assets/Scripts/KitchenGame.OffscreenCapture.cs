using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        // Hidden batch players may present an all-black backbuffer. Render the same
        // camera/UI explicitly for local verification, restoring every live binding.
        void CaptureOpeningOffscreen(string path)
        {
            if (world == null || world.cameraView == null) throw new InvalidOperationException("Scene camera missing");
            var states = new List<OpeningCanvasCaptureState>();
            var cameraObject = new GameObject("Temporary opening capture camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.CopyFrom(world.cameraView);
            camera.enabled = false;
            camera.transform.SetPositionAndRotation(world.cameraView.transform.position, world.cameraView.transform.rotation);
            camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, .1f);
            var target = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                if (!target.Create()) throw new InvalidOperationException("Capture target creation failed");
                camera.targetTexture = target;
                camera.aspect = Screen.width / (float)Screen.height;
                foreach (Canvas canvas in FindObjectsOfType<Canvas>())
                {
                    if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                    states.Add(new OpeningCanvasCaptureState { canvas = canvas, mode = canvas.renderMode,
                        camera = canvas.worldCamera, distance = canvas.planeDistance });
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    if (scaler && scaler.enabled) { scaler.enabled = false; scaler.enabled = true; }
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                texture.Apply(false, false);
                byte[] png = texture.EncodeToPNG();
                if (M2UiPixelVariance(texture) < 2) throw new InvalidOperationException("Capture is a solid image: " + path);
                File.WriteAllBytes(path, png);
            }
            finally
            {
                foreach (var state in states)
                {
                    if (!state.canvas) continue;
                    state.canvas.renderMode = state.mode;
                    state.canvas.worldCamera = state.camera;
                    state.canvas.planeDistance = state.distance;
                    var scaler = state.canvas.GetComponent<CanvasScaler>();
                    if (scaler && scaler.enabled) { scaler.enabled = false; scaler.enabled = true; }
                }
                Canvas.ForceUpdateCanvases();
                RenderTexture.active = previous;
                camera.targetTexture = null;
                target.Release();
                Destroy(target); Destroy(texture); Destroy(cameraObject);
            }
        }

        sealed class OpeningCanvasCaptureState
        {
            internal Canvas canvas;
            internal RenderMode mode;
            internal Camera camera;
            internal float distance;
        }
    }
}
