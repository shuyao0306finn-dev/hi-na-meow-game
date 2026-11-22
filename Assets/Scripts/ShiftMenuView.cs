using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// ADR-001 · S4：开场页与暂停菜单共用的只读 uGUI 视图。
    ///
    /// 同一组件挂在 Intro.prefab / Pause.prefab 上，由 serialized <see cref="introPage"/>
    /// 决定模式。本类只消费 <see cref="KitchenGame"/> 的公开模型状态、冻结命令层和重启确认
    /// 展示方法；不写游戏数据、不增减暂停源，也不直接改 Cursor。
    ///
    /// 根节点始终 active，只切换 Scrim/Frame 与各自的内容块。这样组件能持续 Refresh，
    /// 页面关闭后也能立即响应状态变化。
    /// </summary>
    public class ShiftMenuView : MonoBehaviour
    {
        [SerializeField] bool introPage;

        KitchenGame game;
        Canvas canvas;
        CanvasScaler scaler;
        RectTransform frame, scrim, open, menu, confirm;
        Font lastInjectedFont;
        bool listenersBound;
        bool referencesResolved;

        Text introGuestCount, introTitle, introRequest, introControls, introRecipe;
        Button introStartButton, introQuitButton;

        Text menuTitle, menuBody;
        Button menuResumeButton, menuRestartButton, menuQuitButton;

        Text confirmTitle, confirmBody;
        Button confirmConfirmButton, confirmCancelButton;

        public RectTransform Frame { get { return frame; } }
        public Canvas Canvas { get { return canvas; } }
        public CanvasScaler Scaler { get { return scaler; } }
        public bool IsIntroPage { get { return introPage; } }

        void Awake()
        {
            // KitchenUi 会把资源实例命名为 Intro/Pause；若旧 prefab 尚未写入 serialized 模式，
            // 根名仍可作为无状态的安全回退。Builder 生成的资产始终显式写 introPage。
            if (gameObject.name == ShiftMenuLayout.IntroRoot) introPage = true;
            ResolveReferences();
        }

        void LateUpdate()
        {
            if (game != null) Refresh();
        }

        /// <summary>注入游戏和共享 Canvas；中文字体仍从 world.chineseFont 运行时注入。</summary>
        public void Bind(KitchenGame owner, Canvas ownerCanvas, CanvasScaler ownerScaler)
        {
            game = owner;
            canvas = ownerCanvas;
            scaler = ownerScaler;
            ResolveReferences();
            InjectFont();
            BindButtons();
            Refresh();
        }

        public void Refresh()
        {
            if (game == null) return;
            bool formalBlocked = game.formalWorld && game.FormalBlocked;
            if (game.model == null && !formalBlocked) return;
            ResolveReferences();

            bool intro = introPage;
            // M3-D2：正式开局的首页由 CatSelectionView 承担，旧 Intro 在 formalWorld 一律隐藏；
            // 缺件诊断（D1 数量 + A1 逐项）也归选猫页，不再显示旧的“正式资源待交付”页。
            bool pageVisible = intro
                ? (!game.started && !game.formalWorld)
                : (game.started && game.menuOpen);
            SetActive(scrim, pageVisible);
            SetActive(frame, pageVisible);

            if (intro)
            {
                SetActive(open, pageVisible);
                if (formalBlocked) RefreshFormalBlockedText();
                else RefreshIntroText();
                SetButton(introStartButton, pageVisible && game.CanDispatch(M3UiCommand.StartShift));
                SetButton(introQuitButton, pageVisible && game.CanDispatch(M3UiCommand.Quit));
            }
            else
            {
                // M3-D3：正式结束层显示时，暂停/重开确认仍必须是最上层。
                // 只调正式 Pause 的层级；旧模式保持原层级与刷新语义。
                if (game.formalWorld && pageVisible && transform.parent != null)
                {
                    int lastSibling = transform.parent.childCount - 1;
                    if (transform.GetSiblingIndex() != lastSibling) transform.SetAsLastSibling();
                }

                bool menuVisible = pageVisible && !game.confirmRestart;
                bool confirmVisible = pageVisible && game.confirmRestart;
                SetActive(menu, menuVisible);
                SetActive(confirm, confirmVisible);
                RefreshPauseText();

                bool canRestart = game.started && game.menuOpen;
                SetButton(menuResumeButton, menuVisible && game.CanDispatch(M3UiCommand.ResumeShift));
                SetButton(menuRestartButton, menuVisible && canRestart && !game.confirmRestart);
                SetButton(menuQuitButton, menuVisible && game.CanDispatch(M3UiCommand.Quit));
                SetButton(confirmConfirmButton, confirmVisible && game.CanDispatch(M3UiCommand.ConfirmRestart));
                SetButton(confirmCancelButton, confirmVisible && canRestart && game.confirmRestart);
            }

            // 隐藏块里的按钮仍在 uGUI 树内；清掉只属于本页的失效 selection，避免键盘继续触发。
            ClearHiddenSelection();
        }

        void RefreshFormalBlockedText()
        {
            int count = game.FormalIssues == null ? 0 : game.FormalIssues.Length;
            SetText(introGuestCount, "正式营业未开始");
            SetText(introTitle, "正式资源待交付");
            SetText(introRequest, count > 0
                ? "正式资源待交付（" + count + " 项），请完成交件后再试。"
                : "正式资源尚未完成绑定，请完成交件后再试。");
            SetText(introControls, "完整缺件与原因已写入运行日志。");
            SetText(introRecipe, "开始营业已停用；请退出后补齐正式资源。");
        }

        void RefreshIntroText()
        {
            KitchenModel model = game.model;
            OrderDef current = model.book.Current;
            SetText(introGuestCount, "今天一共 " + model.book.orders.Length + " 位客人");
            SetText(introTitle, "老板，开门啦！");
            string request = current == null
                ? "今天的客人都走了。"
                : current.customer + "想要" + UiText.OrderRequest(current) + "。";
            SetText(introRequest, request + "\n先熟悉厨房，照着左上角提示慢慢做。");
            SetText(introControls, "WASD 走动，鼠标看四周。\n对准物件按 F 拿放；加工要按住 F，松开可以接着做。");
            SetText(introRecipe, "出锅先拿在手上，装进圆盘后才能加料、对折。\n按 F 取面粉；其他锅外加工 "
                + game.settings.processingSeconds.ToString("0.#") + " 秒；烘饼计时保持原样。");
        }

        void RefreshPauseText()
        {
            SetText(menuTitle, "先歇一会儿");
            SetText(menuBody, "营业和烘饼已暂停。\n重新体验会清空这次的制作进度。");
            SetText(confirmTitle, "重新开始今天的营业？");
            SetText(confirmBody, "这次的材料、钱和评价会重置。\n厨房会恢复到开始营业时。");
        }

        void BindButtons()
        {
            if (listenersBound) return;
            listenersBound = true;

            if (introStartButton != null)
                introStartButton.onClick.AddListener(() => { if (game != null) game.PlayStartPlay(); Dispatch(M3UiCommand.StartShift); });
            if (introQuitButton != null)
                introQuitButton.onClick.AddListener(() => Dispatch(M3UiCommand.Quit));

            if (menuResumeButton != null)
                menuResumeButton.onClick.AddListener(() => Dispatch(M3UiCommand.ResumeShift));
            if (menuRestartButton != null)
                menuRestartButton.onClick.AddListener(RequestRestart);
            if (menuQuitButton != null)
                menuQuitButton.onClick.AddListener(() => Dispatch(M3UiCommand.Quit));
            if (confirmConfirmButton != null)
                confirmConfirmButton.onClick.AddListener(() => Dispatch(M3UiCommand.ConfirmRestart));
            if (confirmCancelButton != null)
                confirmCancelButton.onClick.AddListener(CancelRestart);
        }

        void Dispatch(M3UiCommand command)
        {
            if (game == null) return;
            game.DispatchUiCommand(command);
            Refresh(); // 立即禁用/隐藏旧按钮，防止同一帧的后续事件再次受理。
        }

        void RequestRestart()
        {
            if (game == null) return;
            game.RequestRestartConfirmation();
            Refresh();
        }

        void CancelRestart()
        {
            if (game == null) return;
            game.CancelRestartConfirmation();
            Refresh();
        }

        void ResolveReferences()
        {
            if (referencesResolved && frame != null) return;

            string scrimPath = ShiftMenuLayout.Scrim;
            string framePath = ShiftMenuLayout.Frame;
            scrim = Find<RectTransform>(scrimPath);
            frame = Find<RectTransform>(framePath);
            if (frame == null) return;

            open = Find<RectTransform>(ShiftMenuLayout.Path(framePath, ShiftMenuLayout.Open));
            menu = Find<RectTransform>(ShiftMenuLayout.Path(framePath, ShiftMenuLayout.Menu));
            confirm = Find<RectTransform>(ShiftMenuLayout.Path(framePath, ShiftMenuLayout.Confirm));

            string openPath = ShiftMenuLayout.Path(framePath, ShiftMenuLayout.Open);
            introGuestCount = Find<Text>(ShiftMenuLayout.Path(openPath, ShiftMenuLayout.IntroGuestCount));
            introTitle = Find<Text>(ShiftMenuLayout.Path(openPath, ShiftMenuLayout.IntroTitle));
            introRequest = Find<Text>(ShiftMenuLayout.Path(openPath, ShiftMenuLayout.IntroRequest));
            introControls = Find<Text>(ShiftMenuLayout.Path(openPath, ShiftMenuLayout.IntroControls));
            introRecipe = Find<Text>(ShiftMenuLayout.Path(openPath, ShiftMenuLayout.IntroRecipe));
            introStartButton = Find<Button>(ShiftMenuLayout.Path(openPath, ShiftMenuLayout.IntroStartButton));
            introQuitButton = Find<Button>(ShiftMenuLayout.Path(openPath, ShiftMenuLayout.IntroQuitButton));

            string menuPath = ShiftMenuLayout.Path(framePath, ShiftMenuLayout.Menu);
            menuTitle = Find<Text>(ShiftMenuLayout.Path(menuPath, ShiftMenuLayout.MenuTitle));
            menuBody = Find<Text>(ShiftMenuLayout.Path(menuPath, ShiftMenuLayout.MenuBody));
            menuResumeButton = Find<Button>(ShiftMenuLayout.Path(menuPath, ShiftMenuLayout.MenuResumeButton));
            menuRestartButton = Find<Button>(ShiftMenuLayout.Path(menuPath, ShiftMenuLayout.MenuRestartButton));
            menuQuitButton = Find<Button>(ShiftMenuLayout.Path(menuPath, ShiftMenuLayout.MenuQuitButton));

            string confirmPath = ShiftMenuLayout.Path(framePath, ShiftMenuLayout.Confirm);
            confirmTitle = Find<Text>(ShiftMenuLayout.Path(confirmPath, ShiftMenuLayout.ConfirmTitle));
            confirmBody = Find<Text>(ShiftMenuLayout.Path(confirmPath, ShiftMenuLayout.ConfirmBody));
            confirmConfirmButton = Find<Button>(ShiftMenuLayout.Path(confirmPath, ShiftMenuLayout.ConfirmConfirmButton));
            confirmCancelButton = Find<Button>(ShiftMenuLayout.Path(confirmPath, ShiftMenuLayout.ConfirmCancelButton));

            referencesResolved = true;
        }

        void InjectFont()
        {
            if (game == null || game.world == null || game.world.chineseFont == null) return;
            Font font = game.world.chineseFont;
            if (font == lastInjectedFont) return;
            foreach (Text text in GetComponentsInChildren<Text>(true))
                if (text.font != font) text.font = font;
            lastInjectedFont = font;
        }

        void ClearHiddenSelection()
        {
            EventSystem events = EventSystem.current;
            if (events == null) return;
            GameObject selected = events.currentSelectedGameObject;
            if (selected != null && selected.transform.IsChildOf(transform) && !selected.activeInHierarchy)
                events.SetSelectedGameObject(null);
        }

        T Find<T>(string path) where T : Component
        {
            Transform node = transform.Find(path);
            return node == null ? null : node.GetComponent<T>();
        }

        static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        static void SetActive(Component component, bool active)
        {
            if (component != null && component.gameObject.activeSelf != active)
                component.gameObject.SetActive(active);
        }

        static void SetButton(Button button, bool interactable)
        {
            if (button != null && button.interactable != interactable) button.interactable = interactable;
        }
    }
}

