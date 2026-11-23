using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace MeowKitchen
{
    // Lives under the title page, so hiding that page also stops video decoding.
    internal sealed class TitleBackgroundVideo : MonoBehaviour
    {
        internal VideoPlayer Player { get; private set; }
        internal RawImage Image { get; private set; }
        internal string LastError { get; private set; }
        RenderTexture output;
        RectTransform rect;

        internal void Bind(VideoClip clip)
        {
            rect = (RectTransform)transform;
            Image = gameObject.AddComponent<RawImage>();
            Image.raycastTarget = false;
            Image.enabled = false;
            // Match the source while limiting the decode surface to Full HD.
            float scale = Mathf.Min(1f, 1920f / clip.width, 1080f / clip.height);
            output = new RenderTexture(Mathf.Max(2, Mathf.RoundToInt(clip.width * scale)),
                Mathf.Max(2, Mathf.RoundToInt(clip.height * scale)), 0, RenderTextureFormat.ARGB32);
            output.name = "Title video output";
            output.Create();
            Image.texture = output;
            Player = gameObject.AddComponent<VideoPlayer>();
            Player.playOnAwake = false;
            Player.source = VideoSource.VideoClip;
            Player.clip = clip;
            Player.renderMode = VideoRenderMode.RenderTexture;
            Player.targetTexture = output;
            Player.aspectRatio = VideoAspectRatio.Stretch;
            Player.audioOutputMode = VideoAudioOutputMode.None;
            Player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            Player.isLooping = true;
            Player.waitForFirstFrame = true;
            Player.skipOnDrop = true;
            Player.prepareCompleted += Prepared;
            Player.frameReady += FirstFrame;
            Player.errorReceived += Failed;
            if (isActiveAndEnabled) Begin();
        }

        void Begin()
        {
            LastError = null;
            Image.enabled = false;
            Player.sendFrameReadyEvents = true;
            Player.Prepare();
        }

        void OnEnable() { if (Player) Begin(); }
        void Prepared(VideoPlayer source) { if (isActiveAndEnabled) source.Play(); }
        void FirstFrame(VideoPlayer source, long frame)
        {
            Image.enabled = true;
            source.sendFrameReadyEvents = false;
        }
        void Failed(VideoPlayer source, string message)
        {
            LastError = message;
            Image.enabled = false;
            Debug.LogError("Title background video: " + message);
        }

        void LateUpdate()
        {
            if (!output || rect.rect.height <= 0) return;
            // Fill the entire window, preserving proportions and cropping from the centre.
            float screenAspect = rect.rect.width / rect.rect.height;
            float videoAspect = (float)output.width / output.height;
            float width = Mathf.Min(1f, screenAspect / videoAspect);
            float height = Mathf.Min(1f, videoAspect / screenAspect);
            Image.uvRect = new Rect((1f - width) * .5f, (1f - height) * .5f, width, height);
        }

        void OnDisable()
        {
            if (Player) Player.Stop();
            if (Image) Image.enabled = false;
        }
        void OnDestroy()
        {
            if (Player)
            {
                Player.prepareCompleted -= Prepared;
                Player.frameReady -= FirstFrame;
                Player.errorReceived -= Failed;
                Player.targetTexture = null;
            }
            if (output) { output.Release(); Destroy(output); }
        }
    }
}
