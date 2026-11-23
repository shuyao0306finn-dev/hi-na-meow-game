using System;
using System.Collections;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        bool titleVideoCheck;

        IEnumerator RunTitleVideoCheck()
        {
            var check = CheckTitleVideo();
            while (true)
            {
                bool more;
                try { more = check.MoveNext(); }
                catch (Exception error) { Debug.LogException(error); FinishSmoke(false, error.ToString()); yield break; }
                if (!more) break;
                yield return check.Current;
            }
            FinishSmoke(true, "Title video only: packaged clip decodes, advances and loops silently, fills window without stretch, buttons remain clickable, hide stops and return restarts.");
        }

        IEnumerator CheckTitleVideo()
        {
            System.IO.Directory.CreateDirectory(EvidenceDirectory);
            while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            var video = openingMenu.BackgroundVideo;
            KitchenChecks.Require(video && video.Player.clip && video.Player.isLooping &&
                video.Player.audioOutputMode == UnityEngine.Video.VideoAudioOutputMode.None, "packaged title clip loops with no audio output");
            yield return WaitForTitleFrame(video);
            long first = video.Player.frame;
            yield return new WaitForSecondsRealtime(.6f);
            KitchenChecks.Require(video.Player.isPlaying && video.Player.frame != first && video.Image.texture.width > 0,
                "real decoded video frames advance behind the title");
            var menu = openingMenu.GetComponentInChildren<NiniUI.StartMenu.StartMenuPage>(true);
            KitchenChecks.Require(!menu.backgroundImage.enabled && !video.Image.raycastTarget &&
                video.transform.GetSiblingIndex() < menu.transform.GetSiblingIndex(), "video is below transparent title art and does not intercept buttons");
            CheckTitleCrop(video);
            yield return CaptureOpening("封面视频_1440x900.png");
            int loops = 0;
            UnityEngine.Video.VideoPlayer.EventHandler looped = _ => loops++;
            video.Player.loopPointReached += looped;
            video.Player.time = Math.Max(0, video.Player.length - .3);
            float deadline = Time.realtimeSinceStartup + 6f;
            while (loops == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            video.Player.loopPointReached -= looped;
            KitchenChecks.Require(loops > 0 && video.Player.isPlaying, "actual end of clip automatically loops");
            yield return new WaitForSecondsRealtime(.4f);
            KitchenChecks.Require(video.Player.time < video.Player.length - .3, "playback advances from the start after wrapping");
            Screen.SetResolution(1280, 720, false);
            yield return new WaitForSecondsRealtime(.4f);
            CheckTitleCrop(video);
            yield return CaptureOpening("封面视频_1280x720.png");
            ClickCookingHud(menu.settingsButton);
            yield return new WaitForSecondsRealtime(.5f);
            KitchenChecks.Require(!video.gameObject.activeInHierarchy && !video.Player.isPlaying && !video.Player.isPrepared,
                "leaving title for settings stops the decoder");
            CloseTitleSettings();
            yield return WaitForTitleFrame(video);
            KitchenChecks.Require(video.Player.isPlaying, "returning to title prepares and plays again");
            ClickCookingHud(menu.openBusinessButton);
            yield return new WaitForSecondsRealtime(.5f);
            KitchenChecks.Require(PlayerSelectionOpen && !video.gameObject.activeInHierarchy && !video.Player.isPlaying,
                "opening business keeps the video out of selection and stops playback");
            ReturnToOpeningMenu();
            yield return WaitForTitleFrame(video);
        }

        IEnumerator WaitForTitleFrame(TitleBackgroundVideo video)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            do
            {
                yield return null;
                KitchenChecks.Require(string.IsNullOrEmpty(video.LastError), "video decoder error: " + video.LastError);
            } while ((!video.Player.isPrepared || !video.Image.enabled) && Time.realtimeSinceStartup < deadline);
            KitchenChecks.Require(video.Player.isPrepared && video.Image.enabled, "title video renders its first frame within timeout");
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        static void CheckTitleCrop(TitleBackgroundVideo video)
        {
            var rect = ((RectTransform)video.transform).rect;
            var uv = video.Image.uvRect;
            float sampledAspect = video.Image.texture.width * uv.width / (video.Image.texture.height * uv.height);
            KitchenChecks.Require(Mathf.Abs(sampledAspect - rect.width / rect.height) < .001f &&
                Mathf.Abs(uv.center.x - .5f) < .001f && Mathf.Abs(uv.center.y - .5f) < .001f &&
                (Mathf.Approximately(uv.width, 1f) || Mathf.Approximately(uv.height, 1f)), "video fills window with centred proportional crop");
        }
    }
}
