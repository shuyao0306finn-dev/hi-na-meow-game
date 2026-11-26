using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using NiniUI.Shared;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NiniUI.Tutorial
{
    public sealed class TutorialPreviewChecks : MonoBehaviour
    {
        public TutorialPreview preview;
        int passes;
        string directory;
        void Check(bool ok, string label)
        {
            if (!ok)
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "failure.txt"), label);
                Debug.LogError("TUTORIAL_FAIL " + label);
                #if !UNITY_EDITOR
                Application.Quit(1);
                #endif
                throw new Exception(label);
            }
            passes++; Debug.Log("TUTORIAL_PASS " + label);
        }
        void Click(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var ev = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ev.position = RectTransformUtility.WorldToScreenPoint(null, button.transform.TransformPoint(((RectTransform)button.transform).rect.center));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(ev, hits);
            bool reachable = hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button;
            if (!reachable)
            {
                Debug.LogError("POINTER_DIAGNOSTIC position=" + ev.position + " active=" + button.gameObject.activeInHierarchy + " hits=" + string.Join(",", hits.Select(h => h.gameObject.name)));
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, "pointer-failure.png"));
            }
            Check(reachable, "pointer reaches " + button.name);
            ExecuteEvents.Execute(button.gameObject, ev, ExecuteEvents.pointerClickHandler);
        }
        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            bool run = Array.IndexOf(args, "-tutorial-checks") >= 0;
            directory = "D:/CodexProjects/outputs/nini-tutorial-ui/checks-player";
            #if UNITY_EDITOR
            run = File.Exists("Library/nini-tutorial-checks.request");
            if (run) File.Delete("Library/nini-tutorial-checks.request");
            directory = "D:/CodexProjects/outputs/nini-tutorial-ui/checks-editor";
            #endif
            int outputAt = Array.IndexOf(args, "-tutorial-output");
            if (outputAt >= 0 && outputAt + 1 < args.Length) directory = args[outputAt + 1];
            if (!run) yield break;
            Directory.CreateDirectory(directory);
            yield return new WaitForSecondsRealtime(1);
            var page = preview.adapter.page; var adapter = preview.adapter;
            var module = EventSystem.current.GetComponent<StandaloneInputModule>(); module.enabled = false;
            Time.timeScale = 0;
            Check(adapter.Copy.steps.Length == 58, "all 58 source rows imported");
            Check(adapter.Copy.steps.Select(s => s.id).Distinct().Count() == 58, "stable ids unique including combined source ids");
            Check(adapter.Copy.steps.All(s => !string.IsNullOrWhiteSpace(s.trigger) && !string.IsNullOrWhiteSpace(s.completion)), "all actual completion conditions preserved");
            var normalOperations = adapter.Copy.steps.Where(s => s.IsPractice && s.id != "TUT-BURNT" && !s.id.StartsWith("TUT-FIRE")).ToArray();
            Check(normalOperations.Select(s => s.operationNumber).SequenceEqual(Enumerable.Range(1, 22)), "normal actions have sequential operation numbers 1 to 22");
            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TUT-05"));
            yield return new WaitForSecondsRealtime(.4f);
            Check(page.taskStrip.numbers[page.taskStrip.VisibleSlot].text == "17" && page.progress.text.Contains("2/3"), "take-cake badge shows operation 17 separately from phase 2 of 3");
            Check(NiniNameRules.TryValidate(" 十个中文可见字符名字 ", out var normalized) && normalized == "十个中文可见字符名字", "ten Chinese characters accepted and trimmed");
            Check(NiniNameRules.TryValidate("ABCDEFGHIJ", out _), "ten English characters accepted");
            Check(!NiniNameRules.TryValidate("ABCDEFGHIJK", out _), "eleven English characters rejected");
            Check(!NiniNameRules.TryValidate("一二三四五六七八九十一", out _), "eleven Chinese characters rejected");
            Check(!NiniNameRules.TryValidate("   ", out _) && !NiniNameRules.TryValidate("喵\n店", out _) && !NiniNameRules.TryValidate("\n喵", out _) && !NiniNameRules.TryValidate("喵\u200B店", out _), "blank newline and invisible formatting rejected");
            Check(NiniNameRules.Count("e\u0301") == 1, "visible combining character counted once");

            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TUT-03B"));
            yield return null;
            int beforePage = page.PageIndex, results = 0, glyphs = 0, typingStops = 0;
            float firstGlyphAt = -1f, lastGlyphAt = -1f, minimumGlyphGap = float.MaxValue;
            adapter.onStepResultAccepted.AddListener(_ => results++);
            page.onGlyphRevealed.AddListener(_ =>
            {
                float now = Time.unscaledTime;
                if (firstGlyphAt < 0f) firstGlyphAt = now;
                else minimumGlyphGap = Mathf.Min(minimumGlyphGap, now - lastGlyphAt);
                lastGlyphAt = now;
                glyphs++;
            });
            page.onTypingStopped.AddListener(() => typingStops++);
            yield return new WaitForSecondsRealtime(.14f);
            Check(page.IsTyping && page.body.text.Length > 0 && glyphs > 0, "typewriter and audio hooks progress while timeScale zero");
            Check(glyphs <= 4 && minimumGlyphGap >= .06f, "typewriter sound hook is capped near sixteen events per second");
            page.Advance(); int stopsAfterReveal = typingStops;
            Check(!page.IsTyping && page.body.text == page.CurrentFullText && page.PageIndex == beforePage, "first Space reveals current bubble without skipping");
            page.Advance(); page.Advance();
            Check(page.DialogueRead && results == 0 && page.CurrentStep.id == "TUT-03B", "reading or repeated Space cannot complete gameplay");
            Check(typingStops == stopsAfterReveal, "fast reveal does not replay typing sound hooks");

            page.SetNames("原老板", "原店名");
            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TXT-OPEN-02"));
            while (page.PageIndex + 1 < page.PageCount) { if (page.IsTyping) page.Advance(); page.Advance(); }
            if (page.IsTyping) page.Advance();
            Check(page.namePanel.activeSelf && page.nameInput.text == "原老板", "boss prompt prefills selection name");
            page.nameInput.text = "ABCDEFGHIJK"; page.ConfirmName();
            Check(page.namePanel.activeSelf && !page.nameConfirmButton.interactable, "invalid name cannot confirm");
            page.nameInput.text = "修改后的老板"; yield return null; Click(page.nameConfirmButton);
            Check(page.BossName == "修改后的老板" && page.ShopName == "原店名", "boss can change while shop remains prefilled");
            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TXT-OPEN-03"));
            while (page.PageIndex + 1 < page.PageCount) { if (page.IsTyping) page.Advance(); page.Advance(); }
            if (page.IsTyping) page.Advance();
            Check(page.namePanel.activeSelf && page.nameInput.text == "原店名", "shop prompt prefills selection shop name");
            yield return null; Click(page.nameConfirmButton);
            Check(!page.namePanel.activeSelf && page.ShopName == "原店名" && NiniNameSession.Shop == "原店名", "unchanged prefilled shop may confirm directly");
            Check(page.CurrentFullText.Contains("原店名"), "following dialogue uses confirmed shop name");

            bool suppressed = false;
            page.onOrderCardSuppressionChanged.AddListener(value => suppressed = value);
            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TUT-07"));
            Check(suppressed, "visible tutorial strip requests order card hidden");
            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TXT-SUP-03"));
            Check(!suppressed, "hidden tutorial strip releases order card suppression");

            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TUT-01A"));
            yield return new WaitForSecondsRealtime(.4f);
            page.taskStrip.Present("新目标", "新说明", 2);
            yield return new WaitForSecondsRealtime(.08f);
            int old = page.taskStrip.VisibleSlot, next = 1 - old;
            Check(page.taskStrip.IsTransitioning && page.taskStrip.slots[old].anchoredPosition.y > 0 && page.taskStrip.slots[next].anchoredPosition.y < 0, "old objective exits upward and new enters from below");
            ScreenCapture.CaptureScreenshot(Path.Combine(directory, "task-transition.png"));
            page.taskStrip.Present("连续切换的最终目标", "最新说明", 3);
            yield return new WaitForSecondsRealtime(.65f);
            Check(!page.taskStrip.IsTransitioning && page.taskStrip.titles[page.taskStrip.VisibleSlot].text == "连续切换的最终目标", "rapid changes settle on latest objective");
            int skipBefore = preview.SkipRequests;
            Click(page.skipButton); Check(page.skipDialog.activeSelf, "skip requires visible confirmation");
            page.Advance(); Check(page.CurrentStep.id == "TUT-01A", "Space cannot bypass skip confirmation");
            var skipContent = (RectTransform)page.skipDialog.transform.Find("Panel/Content");
            float middleX = skipContent.TransformPoint(skipContent.rect.center).x;
            foreach (var textName in new[] { "Title", "Explanation" })
            {
                var rect = (RectTransform)skipContent.Find(textName);
                Check(Mathf.Abs(rect.TransformPoint(rect.rect.center).x - middleX) < .1f, "skip " + textName + " centered on panel body excluding flags");
            }
            var cancelRect = (RectTransform)page.skipCancelButton.transform; var confirmRect = (RectTransform)page.skipConfirmButton.transform;
            float buttonsMiddle = (cancelRect.TransformPoint(cancelRect.rect.center).x + confirmRect.TransformPoint(confirmRect.rect.center).x) / 2;
            Check(Mathf.Abs(buttonsMiddle - middleX) < .1f, "skip button pair centered on panel body");
            yield return null; Click(page.skipCancelButton); Check(preview.SkipRequests == skipBefore && !page.skipDialog.activeSelf, "cancel skip retains practice");
            Click(page.skipButton); yield return null; Click(page.skipConfirmButton); page.ConfirmSkip();
            Check(preview.SkipRequests == skipBefore + 1 && page.CurrentStep.id == "TXT-OPEN-08", "confirm skip requests once and preview goes to door");
            Check(!page.skipButton.gameObject.activeSelf && page.progress.text == "", "practice counter and skip hidden after practice");

            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TUT-COLD-02C"));
            page.SetExternalModal(true); string frozenText = page.body.text;
            page.Advance(); yield return new WaitForSecondsRealtime(.2f);
            Check(page.body.text == frozenText && !page.guideArrow.content.gameObject.activeSelf, "external UI freezes dialogue and hides world guide");
            page.SetExternalModal(false); yield return new WaitForSecondsRealtime(.2f);
            Check(page.body.text.Length > frozenText.Length && page.guideArrow.content.gameObject.activeSelf, "closing external UI resumes current text and guide");
            adapter.Hide(); string hiddenText = page.body.text; yield return new WaitForSecondsRealtime(.1f);
            page.gameObject.SetActive(true); yield return new WaitForSecondsRealtime(.1f);
            Check(page.body.text.Length > hiddenText.Length, "hiding and reopening a typing page resumes the same bubble");
            preview.exampleTarget.position = new Vector3(0, 0, -20); yield return null;
            Check(!page.guideArrow.content.gameObject.activeSelf, "world guide hides behind camera");
            preview.exampleTarget.position = new Vector3(-3.2f, -.5f, 0); yield return null;
            Check(page.guideArrow.content.gameObject.activeSelf, "world guide returns for visible target");

            int resultBefore = results;
            Check(adapter.ReportSuccessfulResult("TUT-COLD-02C") && !adapter.ReportSuccessfulResult("TUT-COLD-02C") && results == resultBefore + 1, "same successful operation is accepted once");
            Check(adapter.ReportSuccessfulResult("TUT-CREAM-A", "cream-portion-1") && adapter.ReportSuccessfulResult("TUT-CREAM-A", "cream-portion-2") && !adapter.ReportSuccessfulResult("TUT-CREAM-A", "cream-portion-2"), "two cream portions supported with distinct real operation ids");
            var saved = adapter.Capture();
            adapter.Restore(saved, new TutorialViewState { stepId = "TUT-COLD-02D", bossName = saved.bossName, shopName = saved.shopName });
            Check(page.CurrentStep.id == "TUT-COLD-02D" && adapter.Capture().completedSteps.Contains("TUT-COLD-02C"), "restore preserves results and chooses actual next world state");
            Check(!adapter.ReportSuccessfulResult("TUT-COLD-02C"), "restore does not replay an accepted result");

            // Every row is laid out using both ten-character names. Inspect every generated page for clipping.
            page.SetNames("一二三四五六七八九十", "ABCDEFGHIJ");
            foreach (var step in adapter.Copy.steps)
            {
                page.Present(step, preview.exampleTarget, preview.worldCamera);
                string joined = "";
                for (int i = 0; i < page.PageCount; i++)
                {
                    if (page.IsTyping) page.Advance();
                    joined += page.CurrentFullText;
                    var settings = page.body.GetGenerationSettings(page.body.rectTransform.rect.size);
                    float height = page.body.cachedTextGeneratorForLayout.GetPreferredHeight(page.CurrentFullText, settings) / page.body.pixelsPerUnit;
                    Check(height <= page.body.rectTransform.rect.height + .1f, "body fits " + step.id + " page " + i);
                    if (i + 1 < page.PageCount) page.Advance();
                }
                string expected = step.dialogue.Replace("{老板名}", page.BossName).Replace("{店名}", page.ShopName).Replace("{名次}", "999");
                string Compact(string s) => new string(s.Where(c => !char.IsWhiteSpace(c) && c != '／').ToArray());
                Check(Compact(joined) == Compact(expected), "no text lost during pagination " + step.id);
            }
            preview.previewControls.SetActive(false);
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1440, 900), new Vector2Int(1280, 720) })
            {
                Screen.SetResolution(size.x, size.y, false); yield return new WaitForSecondsRealtime(.8f);
                preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TUT-06B"));
                page.Advance(); yield return new WaitForSecondsRealtime(.6f); Canvas.ForceUpdateCanvases();
                foreach (var centered in page.GetComponentsInChildren<TutorialGlyphCenter>())
                {
                    var renderer = centered.GetComponent<CanvasRenderer>(); var mesh = renderer.GetMesh();
                    if (mesh == null || mesh.vertexCount == 0) continue;
                    var vertices = mesh.vertices; var bounds = new Bounds(vertices[0], Vector3.zero);
                    foreach (var vertex in vertices) bounds.Encapsulate(vertex);
                    Check(Vector2.Distance(bounds.center, ((RectTransform)centered.transform).rect.center) < .15f, "glyphs centered " + centered.name + " " + size);
                }
                Check(!page.body.supportRichText && page.body.text.Length > 0, "literal readable text at " + size);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, "tutorial-" + size.x + "x" + size.y + ".png"));
            }
            Screen.SetResolution(1920, 1080, false); yield return new WaitForSecondsRealtime(.3f);
            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TXT-OPEN-02"));
            while (page.PageIndex + 1 < page.PageCount) { if (page.IsTyping) page.Advance(); page.Advance(); }
            if (page.IsTyping) page.Advance();
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(directory, "name-prefilled.png"));
            yield return new WaitForSecondsRealtime(.2f);
            preview.Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TUT-03B")); page.Advance(); page.OpenSkip();
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(directory, "skip-confirmation.png"));
            yield return new WaitForSecondsRealtime(.3f); page.CancelSkip();
            File.WriteAllText(Path.Combine(directory, "result.json"), "{\"passed\":" + passes + ",\"failed\":0,\"rows\":58,\"unity\":\"" + Application.unityVersion + "\"}");
            Debug.Log("NINI_TUTORIAL_CHECKS_COMPLETE " + passes);
            Time.timeScale = 1; module.enabled = true; preview.previewControls.SetActive(true);
            #if !UNITY_EDITOR
            Application.Quit(0);
            #endif
        }
    }
}
