using System;
using System.Collections;
using System.IO;
using MeowKitchen;
using NiniUI.TabletDesktop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NiniUI.Integration
{
    // Local UI harness using the existing real model, reviews and five apps.
    // The inactive owner never runs kitchen gameplay or writes player settings.
    public sealed class TabletDesktopLogicPreview : MonoBehaviour
    {
        public TabletDesktopPage page;
        public TabletDesktopKitchenBridge bridge;
        public KitchenGame game;
        public int cameraRequests, albumRequests;
        Button phone;
        int reviewSequence = 1, sampleDay = 1;
        long sampleReceipts = 130;
        void Awake()
        {
            var owner = new GameObject("ExistingProgramModelOnly"); owner.SetActive(false);
            game = owner.AddComponent<KitchenGame>(); game.started = true; game.automated = true;
            game.pref = new LocalSettings(new MemoryStore()); game.model = new KitchenModel(new PrototypeConfig(), null, true);
            game.world = owner.AddComponent<KitchenWorld>(); game.world.chineseFont = page.dayText.font;
            var canvas = page.GetComponentInParent<Canvas>();
            var programs = Instantiate(Resources.Load<GameObject>(KitchenUi.TabletResource), canvas.transform, false);
            programs.name = "ExistingFivePrograms";
            game.tabletView = programs.GetComponent<TabletView>();
            game.tabletView.Bind(game, canvas, canvas.GetComponent<CanvasScaler>());
            bridge = gameObject.AddComponent<TabletDesktopKitchenBridge>();
            // AddComponent enables immediately; bind the page before enabling its event subscription.
            bridge.enabled = false; bridge.game = game; bridge.page = page; bridge.existingPrograms = game.tabletView;
            bridge.onCameraModeRequested.AddListener(() => { cameraRequests++; Debug.Log("TABLET_CAMERA_ENTRY: real photo-mode host required"); });
            bridge.onPhotoAlbumRequested.AddListener(() => { albumRequests++; Debug.Log("TABLET_ALBUM_ENTRY: real album host required"); });
            bridge.enabled = true; bridge.SetBusinessSummary(sampleDay, sampleReceipts);
            var go = new GameObject("PhoneEntry", typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(canvas.transform, false);
            var r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(1,1); r.pivot = new Vector2(1,1); r.anchoredPosition = new Vector2(-40,-40); r.sizeDelta = new Vector2(150,55);
            go.GetComponent<Image>().color = new Color(.93f,.87f,.73f); phone = go.GetComponent<Button>(); phone.onClick.AddListener(bridge.OpenFromPhone);
            var text = new GameObject("Label", typeof(RectTransform), typeof(Text)); text.transform.SetParent(go.transform,false); var tr = text.GetComponent<RectTransform>(); tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=tr.offsetMax=Vector2.zero;
            var label = text.GetComponent<Text>();label.font=page.dayText.font;label.text="手机 TAB";label.fontSize=24;label.color=new Color(.27f,.20f,.15f);label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;
            AddReview(); game.tablet.Open(); bridge.Sync();
        }
        void AddReview()
        {
            int n=reviewSequence++;
            game.model.reviews.Add(new ReviewEntry("tablet-test-"+n,"ORDER-"+n,"Customer"+n,"街坊"+n,5,"蛋烘糕很好吃喵！","",false,false,false,30,n,new[]{new[]{Ingredient.Potato}},false));
        }
        void Update()
        {
            phone.gameObject.SetActive(!game.tablet.IsOpen);
            // This harness owns keys only because the model-only KitchenGame is inactive.
            // The production bridge never listens to Tab or Escape.
            if(Input.GetKeyDown(KeyCode.Tab)) { game.tablet.Toggle(); game.RefreshCursor(); }
            if(Input.GetKeyDown(KeyCode.Escape)) { game.tablet.Back(); game.RefreshCursor(); }
            if(Input.GetKeyDown(KeyCode.R)) AddReview();
            if(Input.GetKeyDown(KeyCode.I)) { sampleReceipts+=100; bridge.SetBusinessSummary(sampleDay,sampleReceipts); }
            if(Input.GetKeyDown(KeyCode.N)) { sampleDay++;sampleReceipts=0;bridge.SetBusinessSummary(sampleDay,sampleReceipts); }
        }
        IEnumerator Start()
        {
            var args=Environment.GetCommandLineArgs();int outputArg=Array.IndexOf(args,"-tablet-output");
            #if UNITY_EDITOR
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../outputs/nini-tablet-ui/logic-checks"));
            #else
            string dir=Path.Combine(Application.persistentDataPath,"TabletDesktopLogicChecks");
            #endif
            if(outputArg>=0&&outputArg+1<args.Length)dir=args[outputArg+1];
            bool smoke=Array.IndexOf(Environment.GetCommandLineArgs(),"-tablet-logic-smoke")>=0;
            #if UNITY_EDITOR
            Directory.CreateDirectory(dir); yield return new WaitForSecondsRealtime(.8f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"editor-live.png"));
            #endif
            if(!smoke)yield break;
            Directory.CreateDirectory(dir);int passed=0;void Check(bool ok,string why){if(!ok)throw new Exception(why);passed++;Debug.Log("TABLET_LOGIC_PASS "+why);}
            yield return new WaitForSecondsRealtime(.8f);
            Check(game.tablet.IsOpen&&page.gameObject.activeInHierarchy&&game.Paused,"phone state owns business pause");
            AddReview();bridge.Sync();Check(page.unreadText.text=="2","real ReviewStore accumulates unread");
            game.model.reviews.MarkRead("tablet-test-1");bridge.Sync();Check(page.unreadText.text=="1","read one leaves one unread");
            Time.timeScale=0;
            for(int i=0;i<5;i++)
            {
                game.tablet.Open();bridge.Sync();int before=game.model.reviews.UnreadCount;
                var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};ExecuteEvents.Execute(page.actionButtons[i].gameObject,e,ExecuteEvents.pointerClickHandler);
                yield return new WaitForSecondsRealtime(.5f);
                Check(game.tablet.Current==TabletState.Apps[i]&&game.tablet.IsOpen,"real app route "+i);
                Check(!page.gameObject.activeSelf&&game.tabletView.Frame.gameObject.activeInHierarchy,"existing app view visible "+i);
                if(i!=1)Check(game.model.reviews.UnreadCount==before,"other apps do not mark reviews read "+i);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir,"app-"+i+".png"));yield return new WaitForSecondsRealtime(.2f);
                Check(game.tablet.Back()&&game.tablet.Current==TabletApp.Desktop,"app back returns desktop "+i);bridge.Sync();
            }
            yield return new WaitForSecondsRealtime(.4f);bridge.Sync();Check(game.model.reviews.UnreadCount==0&&!page.unreadBadge.gameObject.activeSelf,"visible reviews clear actual badge");
            AddReview();bridge.Sync();Check(page.unreadText.text=="1","new review reappears after reading");
            foreach(int i in new[]{5,6}){var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};ExecuteEvents.Execute(page.actionButtons[i].gameObject,e,ExecuteEvents.pointerClickHandler);yield return new WaitForSecondsRealtime(.4f);}
            Check(cameraRequests==1&&albumRequests==1&&game.tablet.IsOpen,"camera album requests preserve pause until host takes over");
            game.tablet.Close();bridge.Sync();Check(!page.gameObject.activeSelf,"Tab close hides desktop");bridge.OpenFromPhone();Check(page.gameObject.activeSelf&&game.tablet.IsOpen,"phone reopens desktop");
            bridge.SetBusinessSummary(23,800);bridge.Sync();Check(page.receiptsText.text=="800"&&page.IncomeRatio==1&&page.dayText.text.Contains("二十三"),"authoritative day receipts update together");
            bridge.SetBusinessSummary(1,130);bridge.Sync();yield return new WaitForSecondsRealtime(.5f);ScreenCapture.CaptureScreenshot(Path.Combine(dir,"desktop.png"));yield return new WaitForSecondsRealtime(.2f);
            File.WriteAllText(Path.Combine(dir,"result.json"),"{\"passed\":"+passed+",\"failed\":0}");Time.timeScale=1;Application.Quit(0);
        }
    }
}
