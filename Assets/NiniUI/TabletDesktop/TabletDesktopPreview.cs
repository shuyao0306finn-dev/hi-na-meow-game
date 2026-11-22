using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NiniUI.TabletDesktop
{
    public sealed class TabletDesktopPreview : MonoBehaviour
    {
        public TabletDesktopPage page;
        public int requests;
        public TabletDesktopAction lastAction;
        void Awake() { page.onActionRequested.AddListener(a => { requests++; lastAction = a; Debug.Log("TABLET_REQUEST " + a); }); }

        static string OutputDirectory()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-tablet-output");
            if (i >= 0 && i + 1 < args.Length) return args[i + 1];
            #if UNITY_EDITOR
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/nini-tablet-ui/checks"));
            #else
            return Path.Combine(Application.persistentDataPath, "TabletDesktopChecks");
            #endif
        }
        IEnumerator Start()
        {
            bool smoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-tablet-desktop-smoke") >= 0;
            #if !UNITY_EDITOR
            if (!smoke) yield break;
            #endif
            string dir = OutputDirectory(); Directory.CreateDirectory(dir);
            yield return new WaitForSecondsRealtime(.7f);
            #if UNITY_EDITOR
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "editor-live.png"));
            #endif
            if (!smoke) yield break;
            int passed = 0;
            void Check(bool value, string reason) { if (!value) throw new Exception(reason); passed++; Debug.Log("TABLET_PASS " + reason); }
            var state = new TabletDesktopSnapshot { todayReceipts = 130, unreadReviews = 1 };
            page.Apply(state); Time.timeScale = 0;
            Check(Mathf.Abs(page.IncomeRatio - .26f) < .001f, "130 of owner target 500");
            foreach (var amount in new long[] {0, 250, 500, 800}) { state.todayReceipts = amount; page.Apply(state); Check(Mathf.Approximately(page.IncomeRatio, Mathf.Clamp01(amount / 500f)), "income ratio " + amount); Check(page.receiptsText.text == amount.ToString(), "actual receipt number " + amount); }
            page.dailyIncomeTarget = 1000; state.todayReceipts = 500; page.Apply(state); Check(page.IncomeRatio == .5f, "editable income target"); page.dailyIncomeTarget = 500;
            foreach (int unread in new[] { 0, 1, 2, 12, 100, 1000 })
            {
                state.unreadReviews = unread; page.Apply(state); Check(page.unreadBadge.gameObject.activeSelf == (unread > 0), "badge visibility " + unread);
                Check(unread == 0 ? page.unreadText.text == "" : page.unreadText.text == unread.ToString(), "unread actual number " + unread);
                yield return new WaitForSecondsRealtime(.08f);
                if (unread > 0)
                {
                    Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
                    var vertices = page.unreadText.canvasRenderer.GetMesh().vertices;
                    var bounds = new Bounds(vertices[0], Vector3.zero); foreach(var vertex in vertices) bounds.Encapsulate(vertex);
                    Vector3 actual = page.unreadText.transform.TransformPoint(bounds.center), expected = page.unreadBadge.transform.TransformPoint(page.unreadBadge.rectTransform.rect.center);
                    Check(Vector3.Distance(actual, expected) < .1f, "actual unread glyph centered " + unread);
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "unread-" + unread + ".png"));
            }
            foreach (int day in new[] {1, 2, 10, 11, 100, 123, 10000}) { state.day = day; page.Apply(state); Check(page.dayText.text.StartsWith("第" + TabletDesktopPage.DayNumber(day) + "天"), "business day " + day); }
            state.day = 1; state.todayReceipts = 130; state.unreadReviews = 2; page.Apply(state);
            page.RefreshRealClock(true); Check(page.clockText.text == DateTime.Now.ToString("HH:mm"), "local wall clock while paused");
            for (int i = 0; i < page.actionButtons.Length; i++)
            {
                int before = requests; var b = page.actionButtons[i]; var e = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                e.position = RectTransformUtility.WorldToScreenPoint(null, b.transform.TransformPoint(((RectTransform)b.transform).rect.center));
                var hits = new System.Collections.Generic.List<RaycastResult>(); EventSystem.current.RaycastAll(e, hits);
                Check(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>() == b, "visible control receives pointer " + i);
                ExecuteEvents.Execute(b.gameObject, e, ExecuteEvents.pointerClickHandler);
                ExecuteEvents.Execute(b.gameObject, e, ExecuteEvents.pointerClickHandler);
                yield return new WaitForSecondsRealtime(.1f); Check(b.transform.localScale.x > 1, "scale grows paused " + i);
                yield return new WaitForSecondsRealtime(.3f); Check(requests == before + 1 && (int)lastAction == i, "exactly one correct route " + i);
                Check(b.transform.localScale == Vector3.one && !page.Busy, "scale restored " + i);
                Check(page.unreadText.text == "2", "desktop requests do not mark reviews read " + i);
            }
            int beforeCancel = requests;
            ExecuteEvents.Execute(page.actionButtons[0].gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            page.gameObject.SetActive(false); yield return new WaitForSecondsRealtime(.3f); page.gameObject.SetActive(true);
            Check(requests == beforeCancel && !page.Busy && page.actionButtons[0].interactable && page.actionButtons[0].transform.localScale == Vector3.one, "close during feedback cancels request and reopens usable");
            state.unreadReviews = 1; page.Apply(state);
            foreach (var size in new[] { new Vector2Int(1920,1080), new Vector2Int(1440,900), new Vector2Int(1280,720) })
            {
                Screen.SetResolution(size.x, size.y, false); yield return new WaitForSecondsRealtime(.4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "tablet-" + size.x + "x" + size.y + ".png")); yield return new WaitForSecondsRealtime(.2f);
            }
            File.WriteAllText(Path.Combine(dir, "result.json"), "{\"passed\":" + passed + ",\"failed\":0}"); Time.timeScale = 1; Application.Quit(0);
        }
    }
}
