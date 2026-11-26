using NiniUI.PauseMenu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>Delivered pause adapter. The separate legacy intro keeps its command entry.</summary>
    [DefaultExecutionOrder(3000)]
    public class ShiftMenuView : MonoBehaviour
    {
        [SerializeField] bool introPage;
        KitchenGame game;
        Canvas canvas;
        CanvasScaler scaler;
        RectTransform frame,scrim,open;
        PauseMenuPage page;
        Text resumeCaption,restartCaption,description,hint;
        string resumeText,restartText,descriptionText,hintText;
        bool confirming;
        public RectTransform Frame=>frame;
        public Canvas Canvas=>canvas;
        public CanvasScaler Scaler=>scaler;
        public bool IsIntroPage=>introPage;
        public PauseMenuPage PausePage=>page;

        void Awake()
        {
            page=GetComponentInChildren<PauseMenuPage>(true);
            if(page){introPage=false;frame=(RectTransform)page.transform;}
            else {introPage=true;frame=transform.Find(ShiftMenuLayout.Frame) as RectTransform;scrim=transform.Find(ShiftMenuLayout.Scrim) as RectTransform;open=frame?frame.Find(ShiftMenuLayout.Open) as RectTransform:null;}
        }
        public void Bind(KitchenGame owner,Canvas host,CanvasScaler hostScaler)
        {
            game=owner;canvas=host;scaler=hostScaler;
            if(page)
            {
                resumeCaption=page.resume.visualTarget.Find("Caption").GetComponent<Text>();
                restartCaption=page.restart.visualTarget.Find("Caption").GetComponent<Text>();
                description=page.restart.visualTarget.Find("Description").GetComponent<Text>();
                hint=page.transform.Find("BlankHint").GetComponent<Text>();
                resumeText=resumeCaption.text;restartText=restartCaption.text;descriptionText=description.text;hintText=hint.text;
                page.onResumeRequested.AddListener(Resume);page.onRestartRequested.AddListener(Restart);page.onExitRequested.AddListener(Exit);page.Close();
            }
            else if(open)
            {
                foreach(var text in GetComponentsInChildren<Text>(true))text.font=game.world.chineseFont;
                var start=open.Find(ShiftMenuLayout.IntroStartButton).GetComponent<Button>();
                var quit=open.Find(ShiftMenuLayout.IntroQuitButton).GetComponent<Button>();
                start.onClick.AddListener(()=>KitchenAudioUi.Run(start,"menu.start",()=>game.DispatchUiCommand(M3UiCommand.StartShift)));
                quit.onClick.AddListener(()=>KitchenAudioUi.Run(quit,"menu.quit",()=>game.DispatchUiCommand(M3UiCommand.Quit)));
            }
            Refresh();
        }
        void LateUpdate()=>Refresh();
        public void Refresh()
        {
            if(!game)return;
            if(!page){RefreshIntro();return;}
            bool visible=game.started&&game.menuOpen;
            if(!visible){if(page.IsOpen)page.Close();ClearHiddenSelection();return;}
            if(!page.IsOpen)page.Open();
            var size=((RectTransform)canvas.transform).rect.size;
            frame.localScale=Vector3.one*Mathf.Min(size.x/1920f,size.y/1080f);transform.SetAsLastSibling();
            if(confirming!=game.confirmRestart){confirming=game.confirmRestart;page.ReleaseRequest();}
            resumeCaption.text=confirming?"保留本轮，返回菜单":resumeText;
            restartCaption.text=confirming?"确认清空，重新体验":restartText;
            description.text=confirming?"本轮制作、现金和评价将重置，返回选猫界面。":descriptionText;
            hint.text=confirming?"点击空白或按 Esc 取消，保留本轮进度":hintText;
            page.exit.gameObject.SetActive(!confirming);
            if(!page.AwaitingHost)page.restart.Button.interactable=!game.IsBankrupt&&!game.BusinessSaveBlocked;
            ClearHiddenSelection();
        }
        void Resume()
        {
            KitchenAudioUi.Play("menu.resume");
            bool accepted=game.confirmRestart?game.CancelRestartConfirmation():game.DispatchUiCommand(M3UiCommand.ResumeShift);
            if(!accepted)page.ReleaseRequest();game.RefreshCursor();Refresh();
        }
        void Restart()
        {
            KitchenAudioUi.Play("menu.restart");
            bool accepted=game.confirmRestart?game.DispatchUiCommand(M3UiCommand.ConfirmRestart):game.RequestRestartConfirmation();
            if(!accepted){page.ReleaseRequest();description.text="暂时不能重新体验，请先处理当前提示喵。";return;}
            game.RefreshCursor();Refresh();
        }
        void Exit(){KitchenAudioUi.Play("menu.exit");if(!game.DispatchUiCommand(M3UiCommand.Quit))page.ReleaseRequest();}
        void RefreshIntro()
        {
            bool visible=!game.started&&!game.formalWorld;
            if(scrim)scrim.gameObject.SetActive(visible);if(frame)frame.gameObject.SetActive(visible);
            if(!visible||!open||game.model==null)return;
            var model=game.model;var current=model.book.Current;
            IntroText(ShiftMenuLayout.IntroGuestCount,"今天一共 "+model.book.orders.Length+" 位客人");
            IntroText(ShiftMenuLayout.IntroTitle,"老板，开门啦！");
            IntroText(ShiftMenuLayout.IntroRequest,(current==null?"今天的客人都走了。":current.customer+"想要"+UiText.OrderRequest(current)+"。")+"\n先熟悉厨房，照着左上角提示慢慢做。");
            IntroText(ShiftMenuLayout.IntroControls,"WASD 走动，鼠标看四周。\n对准物件按 F 拿放；加工要按住 F，松开可以接着做。");
            IntroText(ShiftMenuLayout.IntroRecipe,"出锅先拿在手上，装进圆盘后才能加料、对折。\n按 F 取面粉；其他锅外加工 "+game.settings.processingSeconds.ToString("0.#")+" 秒；烘饼计时保持原样。");
            open.Find(ShiftMenuLayout.IntroStartButton).GetComponent<Button>().interactable=game.CanDispatch(M3UiCommand.StartShift);
            open.Find(ShiftMenuLayout.IntroQuitButton).GetComponent<Button>().interactable=game.CanDispatch(M3UiCommand.Quit);
        }
        void IntroText(string name,string value){var text=open.Find(name)?.GetComponent<Text>();if(text)text.text=value;}
        void ClearHiddenSelection()
        {
            var events=EventSystem.current;var selected=events?events.currentSelectedGameObject:null;
            if(selected&&selected.transform.IsChildOf(transform)&&!selected.activeInHierarchy)events.SetSelectedGameObject(null);
        }
    }
}
