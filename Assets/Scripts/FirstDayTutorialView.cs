using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// M4-T1/T2：首日教程的程序合同壳。开场/命名是模态；移动与练习叠层并行显示，
    /// 不锁移动与做菜。正式头像、箭头、对话框与跳过按钮美术仍归后续任务。
    /// </summary>
    public sealed class FirstDayTutorialView : MonoBehaviour
    {
        public const string RootName = "FirstDayTutorial";

        KitchenGame game;
        Canvas canvas;
        CanvasScaler scaler;
        Font font;

        GameObject openingRoot;
        GameObject dialoguePanel;
        GameObject namePanel;
        Button advanceButton;
        Text speakerText;
        Text dialogueText;
        Text bubbleText;
        Text nameLabel;
        Text namePrompt;
        InputField nameInput;
        Text nameStatus;
        Button nameConfirm;
        FirstDayNameField shownNameField;

        GameObject practiceRoot;
        GameObject topPanel;
        Text taskTitle;
        Text taskHint;
        Text targetText;
        Text bottomSpeaker;
        Text bottomDialogue;
        Text progressText;
        Button skipButton;
        Text skipLabel;

        float modalOpenedAt;

        public bool ModalInputReady
        {
            get
            {
                return game != null && game.FirstDay != null && game.FirstDay.ModalOpen
                    && game.FirstDay.Stage == PreOpenStage.OpeningDialogue
                    && Time.unscaledTime >= modalOpenedAt + 0.2f;
            }
        }

        public void Bind(KitchenGame owner, Canvas host, CanvasScaler scale)
        {
            game = owner;
            canvas = host;
            scaler = scale;
            Build();
            SetAllInactive();
        }

        public void RefreshNow()
        {
            Refresh();
        }

        public void SetNameError(string message)
        {
            if (nameStatus != null) nameStatus.text = message ?? string.Empty;
        }

        public void FocusNameField()
        {
            shownNameField = FirstDayNameField.None;
            if (game == null || game.FirstDay == null) return;
            RefreshNameField(game.FirstDay);
            if (nameInput != null) nameInput.ActivateInputField();
        }

        void LateUpdate()
        {
            // T3/T4：先按最终暂停/UI 状态重算教程，再绘制同一帧的叠层。
            if (game != null && game.formalWorld)
            {
                game.RefreshTutorial(game.Paused);
                game.BusinessTutorial.Tick(game);
            }
            Refresh();
        }

        void Update()
        {
            if (namePanel == null || !namePanel.activeSelf || nameInput == null || !nameInput.isFocused) return;
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (!enter) return;
            if (!FirstDayInputRules.CanSubmitName(true, Input.compositionString))
            {
                SetNameError("请先完成中文选字，再按回车。");
                nameInput.ActivateInputField();
                return;
            }
            SubmitName();
        }

        void SubmitName(Button source = null)
        {
            if (game == null || nameInput == null) return;
            if (!FirstDayInputRules.CanSubmitName(true, Input.compositionString))
            {
                SetNameError("请先完成中文选字，再确认。");
                nameInput.ActivateInputField();
                return;
            }
            if (game.FirstDayConfirmName(nameInput.text))
            {
                if (source != null) KitchenAudioUi.PlayAccepted(source, "tutorial.name-confirm");
            }
            else nameInput.ActivateInputField();
        }

        void Refresh()
        {
            if (game == null || game.FirstDay == null || !game.formalWorld || !game.started || game.CookbookOpen)
            {
                SetAllInactive();
                modalOpenedAt = 0f;
                return;
            }

            if (game.FirstDay.Active && game.CurrentDayPhase == DayPhase.PreOpen)
            {
                FirstDayDirector director = game.FirstDay;
                if (director.ModalOpen)
                {
                    ShowModal(director);
                    return;
                }

                modalOpenedAt = 0f;
                if (nameInput != null && nameInput.isFocused) nameInput.DeactivateInputField();
                ShowPractice(director);
                return;
            }

            if (game.CurrentDayPhase == DayPhase.Playing && !game.Paused
                && game.BusinessTutorial != null && game.BusinessTutorial.Active)
            {
                ShowBusinessCard(game.BusinessTutorial);
                return;
            }

            SetAllInactive();
            modalOpenedAt = 0f;
        }

        void SetAllInactive()
        {
            SetActive(openingRoot, false);
            SetActive(practiceRoot, false);
            if (nameInput != null && nameInput.isFocused) nameInput.DeactivateInputField();
            shownNameField = FirstDayNameField.None;
        }

        void ShowModal(FirstDayDirector director)
        {
            SetActive(openingRoot, true);
            SetActive(practiceRoot, false);

            if (director.Stage == PreOpenStage.OpeningDialogue)
            {
                if (modalOpenedAt <= 0f) modalOpenedAt = Time.unscaledTime;
                SetActive(dialoguePanel, true);
                SetActive(namePanel, false);
                if (nameInput != null && nameInput.isFocused) nameInput.DeactivateInputField();
                shownNameField = FirstDayNameField.None;

                if (speakerText != null) speakerText.text = FirstDayDirector.SpeakerName;
                if (dialogueText != null) dialogueText.text = director.CurrentDialogue;
                if (bubbleText != null)
                    bubbleText.text = "第 " + director.CurrentDialogueBubbleNumber + " / "
                        + director.CurrentDialogueBubbleCount + " 句　·　空格或点击继续";
                if (advanceButton != null)
                    advanceButton.interactable = Time.unscaledTime >= modalOpenedAt + 0.2f;
                return;
            }

            SetActive(dialoguePanel, false);
            SetActive(namePanel, true);
            RefreshNameField(director);
        }

        void RefreshNameField(FirstDayDirector director)
        {
            if (director.Stage != PreOpenStage.NameEntry || nameInput == null) return;
            if (shownNameField != director.NameField)
            {
                shownNameField = director.NameField;
                if (nameLabel != null) nameLabel.text = director.NameField == FirstDayNameField.Boss ? "老板名" : "店名";
                if (namePrompt != null)
                    namePrompt.text = director.NameField == FirstDayNameField.Boss
                        ? "老板，我们该怎么称呼您呢？"
                        : "给这家蛋烘糕店起什么名字好呢？";
                if (nameStatus != null) nameStatus.text = string.Empty;
                nameInput.text = director.NameField == FirstDayNameField.Boss ? director.BossName : director.ShopName;
                nameInput.ActivateInputField();
            }
            if (nameConfirm != null) nameConfirm.interactable = !string.IsNullOrWhiteSpace(nameInput.text);
        }

        void ShowPractice(FirstDayDirector director)
        {
            SetActive(openingRoot, false);
            SetActive(practiceRoot, true);

            KitchenModel model = game.model;
            FirstDayFocus focus = director.FocusOf(model);
            string title = "";
            string hint = "";
            string line = "";
            string target = "";

            if (focus == FirstDayFocus.Fire)
            {
                title = "起火啦，快拿灭火器！";
                hint = "先放下手中物件，再短按 F 拿灭火器；对准着火的锅按住 F 灭火";
                line = "起火啦！先放下手里的东西，快去拿墙边的灭火器，大锤给您让路喵。";
                target = "灭火器 / 着火的锅";
            }
            else if (focus == FirstDayFocus.Burnt)
            {
                title = "这张焦了，重做一份吧";
                hint = "把焦饼拿出来后丢进回收点，再按现有物料重做";
                line = "哎呀，焦了可以重做喵，大锤当没看见。先把焦饼清掉，咱再来一张！";
                target = "回收点";
            }
            else if (focus == FirstDayFocus.Cooked)
            {
                title = "饼熟啦，快拿出来！";
                hint = "先空出双爪，再对准锅短按 F";
                line = "金黄金黄，正是时候！空出双爪，对准锅按 F，趁热把饼请出来喵！";
                target = "熟饼所在饼锅";
            }
            else if (director.SkipConfirmOpen)
            {
                title = "确定跳过练习？";
                hint = "再点一次确认；已用原料不会退回，未取用库存不动";
                line = "跳过也没关系，但练习用的原料会计入今天。大锤再问一次：真的跳过吗？";
                target = "跳过教学按钮";
            }
            else if (director.Stage == PreOpenStage.Move)
            {
                title = "在厨房走两步吧！";
                hint = "按 W、A、S、D 移动，再转动鼠标看看厨房";
                line = "老板试试看，按 W、A、S、D 走两步！厨房这么大，快让大锤看看您的老板步喵！";
                target = "厨房";
            }
            else if (director.Stage == PreOpenStage.Practice || director.Stage == PreOpenStage.ReadyToOpen)
            {
                switch (director.Step)
                {
                    case PracticeStep.Batter:
                        title = "调一碗面糊";
                        hint = "拿盆 → 取面粉 → 接水 → 面糊台搅拌";
                        line = "先把面糊调好，咱们从第一勺开始喵。盆、面粉、水，一样都别少。";
                        target = "面糊盆 / 面粉位 / 水槽 / 面糊台";
                        break;
                    case PracticeStep.Bake:
                        title = "把面糊倒进饼锅";
                        hint = "对准空锅短按 F，等饼熟";
                        line = "端好面糊，倒进空锅。看好火候，熟了就把饼拿出来！";
                        target = "空饼锅";
                        break;
                    case PracticeStep.PlateFold:
                        title = "装盘、加土豆丝、对折";
                        hint = "一盘一饼；加料后按 E 对折";
                        line = "把饼装进白盘，加上土豆丝，再按 E 啪嗒一折！";
                        target = "白色圆盘 / 土豆丝";
                        break;
                    case PracticeStep.Recycle:
                        title = "把练习饼放到回收点";
                        hint = "拿起装饼的盘子，对准回收点短按 F";
                        line = "这张练习饼不进订单，放心放到回收点，不会算进今天的账。";
                        target = "回收点";
                        break;
                    default:
                        title = "准备好就开门营业吧！";
                        hint = "对准店门，短按 F";
                        line = "做得好喵！准备好了就去店门按 F 开门，大锤这就上街拉客！";
                        target = "店门";
                        break;
                }
            }

            if (taskTitle != null) taskTitle.text = title ?? string.Empty;
            if (taskHint != null) taskHint.text = hint ?? string.Empty;
            SetTarget(target);
            if (bottomSpeaker != null) bottomSpeaker.text = FirstDayDirector.SpeakerName;
            if (bottomDialogue != null) bottomDialogue.text = line ?? string.Empty;

            string progress = director.ProgressLabel;
            if (progressText != null)
            {
                progressText.text = progress;
                progressText.gameObject.SetActive(!string.IsNullOrEmpty(progress));
            }

            bool showSkip = director.Stage == PreOpenStage.Practice && !director.PracticeClosed;
            if (skipButton != null) skipButton.gameObject.SetActive(showSkip);
            if (skipLabel != null)
                skipLabel.text = director.SkipConfirmOpen ? "再点一次确认跳过" : "跳过教学";
        }

        void ShowBusinessCard(BusinessTutorialState state)
        {
            SetActive(openingRoot, false);
            SetActive(practiceRoot, true);
            TutorialCardInfo card = state.Card;
            if (taskTitle != null) taskTitle.text = card != null ? card.title : state.SourceId;
            if (taskHint != null) taskHint.text = card != null ? card.hint : string.Empty;
            SetTarget(card != null ? card.target : string.Empty);
            if (bottomSpeaker != null) bottomSpeaker.text = FirstDayDirector.SpeakerName;
            if (bottomDialogue != null) bottomDialogue.text = state.CurrentText;
            if (progressText != null)
            {
                progressText.text = string.Empty;
                progressText.gameObject.SetActive(false);
            }
            if (skipButton != null) skipButton.gameObject.SetActive(false);
        }

        void SetTarget(string target)
        {
            if (targetText != null)
                targetText.text = string.IsNullOrEmpty(target) ? string.Empty : "▼ 目标：" + target;
        }

        void Build()
        {
            font = game != null && game.world != null && game.world.chineseFont != null
                ? game.world.chineseFont
                : Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            BuildOpening();
            BuildPractice();
            SetAllInactive();
        }

        void BuildOpening()
        {
            openingRoot = CreatePanel("OpeningModal", transform, new Color(0.04f, 0.05f, 0.07f, 0.78f), true);
            Stretch((RectTransform)openingRoot.transform);
            var bg = openingRoot.GetComponent<Image>();
            advanceButton = openingRoot.AddComponent<Button>();
            advanceButton.targetGraphic = bg;
            advanceButton.transition = Selectable.Transition.None;
            advanceButton.onClick.AddListener(() => { if (ModalInputReady) KitchenAudioUi.Run(advanceButton, "tutorial.advance", () => game.FirstDayAdvanceDialogue()); });

            dialoguePanel = CreatePanel("DialoguePanel", openingRoot.transform, new Color(0.97f, 0.94f, 0.86f, 0.99f), false);
            var dp = (RectTransform)dialoguePanel.transform;
            dp.anchorMin = dp.anchorMax = dp.pivot = new Vector2(0.5f, 0.5f);
            dp.sizeDelta = new Vector2(1160f, 520f);

            Text title = CreateText(dialoguePanel.transform, "Speaker", "王大锤", 28, TextAnchor.MiddleLeft,
                new Color(0.35f, 0.23f, 0.15f));
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.offsetMin = new Vector2(54f, -86f);
            title.rectTransform.offsetMax = new Vector2(-54f, -30f);
            speakerText = title;

            dialogueText = CreateText(dialoguePanel.transform, "Dialogue", "", 25, TextAnchor.UpperLeft,
                new Color(0.18f, 0.15f, 0.12f));
            dialogueText.rectTransform.anchorMin = new Vector2(0f, 0f);
            dialogueText.rectTransform.anchorMax = new Vector2(1f, 1f);
            dialogueText.rectTransform.offsetMin = new Vector2(54f, 110f);
            dialogueText.rectTransform.offsetMax = new Vector2(-54f, -110f);

            bubbleText = CreateText(dialoguePanel.transform, "Bubble", "", 17, TextAnchor.MiddleRight,
                new Color(0.45f, 0.36f, 0.28f));
            bubbleText.rectTransform.anchorMin = new Vector2(0f, 0f);
            bubbleText.rectTransform.anchorMax = new Vector2(1f, 0f);
            bubbleText.rectTransform.pivot = new Vector2(0.5f, 0f);
            bubbleText.rectTransform.offsetMin = new Vector2(54f, 34f);
            bubbleText.rectTransform.offsetMax = new Vector2(-54f, 78f);

            BuildNamePanel();
        }

        void BuildNamePanel()
        {
            namePanel = CreatePanel("NamePanel", openingRoot.transform, new Color(0.97f, 0.94f, 0.86f, 0.99f), true);
            var np = (RectTransform)namePanel.transform;
            np.anchorMin = np.anchorMax = np.pivot = new Vector2(0.5f, 0.5f);
            np.sizeDelta = new Vector2(900f, 480f);

            nameLabel = CreateText(namePanel.transform, "Label", "老板名", 30, TextAnchor.MiddleCenter,
                new Color(0.30f, 0.20f, 0.14f));
            nameLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            nameLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            nameLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            nameLabel.rectTransform.offsetMin = new Vector2(40f, -92f);
            nameLabel.rectTransform.offsetMax = new Vector2(-40f, -34f);

            namePrompt = CreateText(namePanel.transform, "Prompt", "", 20, TextAnchor.MiddleCenter,
                new Color(0.42f, 0.34f, 0.26f));
            namePrompt.rectTransform.anchorMin = new Vector2(0f, 1f);
            namePrompt.rectTransform.anchorMax = new Vector2(1f, 1f);
            namePrompt.rectTransform.pivot = new Vector2(0.5f, 1f);
            namePrompt.rectTransform.offsetMin = new Vector2(40f, -144f);
            namePrompt.rectTransform.offsetMax = new Vector2(-40f, -96f);

            RectTransform field = CreateRect("NameInput", namePanel.transform);
            field.anchorMin = field.anchorMax = field.pivot = new Vector2(0.5f, 0.5f);
            field.anchoredPosition = new Vector2(0f, 18f);
            field.sizeDelta = new Vector2(620f, 66f);
            var fieldImage = field.gameObject.AddComponent<Image>();
            fieldImage.sprite = WhiteSprite();
            fieldImage.color = new Color(1f, 1f, 1f, 0.94f);

            nameInput = field.gameObject.AddComponent<InputField>();
            nameInput.targetGraphic = fieldImage;
            nameInput.characterLimit = FirstDayDirector.NameMaxLength;
            nameInput.lineType = InputField.LineType.SingleLine;
            nameInput.contentType = InputField.ContentType.Standard;

            RectTransform textRect = CreateRect("Text", field);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(18f, 8f);
            textRect.offsetMax = new Vector2(-18f, -8f);
            var text = textRect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = 28;
            text.color = new Color(0.18f, 0.15f, 0.12f);
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.raycastTarget = false;
            nameInput.textComponent = text;

            RectTransform placeholderRect = CreateRect("Placeholder", field);
            placeholderRect.anchorMin = Vector2.zero;
            placeholderRect.anchorMax = Vector2.one;
            placeholderRect.offsetMin = new Vector2(18f, 8f);
            placeholderRect.offsetMax = new Vector2(-18f, -8f);
            var placeholder = placeholderRect.gameObject.AddComponent<Text>();
            placeholder.font = font;
            placeholder.fontSize = 24;
            placeholder.color = new Color(0.55f, 0.50f, 0.44f);
            placeholder.alignment = TextAnchor.MiddleLeft;
            placeholder.text = "请输入名字";
            placeholder.raycastTarget = false;
            nameInput.placeholder = placeholder;

            nameConfirm = CreateButton(namePanel.transform, "NameConfirm", "确认", new Vector2(260f, 58f),
                new Color(0.78f, 0.49f, 0.28f, 1f));
            var cr = (RectTransform)nameConfirm.transform;
            cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0.5f, 0f);
            cr.anchoredPosition = new Vector2(0f, 70f);
            nameConfirm.onClick.AddListener(() => { if (KitchenAudioUi.CanAccept(nameConfirm)) SubmitName(nameConfirm); });

            nameStatus = CreateText(namePanel.transform, "NameStatus", "", 16, TextAnchor.MiddleCenter,
                new Color(0.78f, 0.28f, 0.22f));
            nameStatus.rectTransform.anchorMin = new Vector2(0f, 0f);
            nameStatus.rectTransform.anchorMax = new Vector2(1f, 0f);
            nameStatus.rectTransform.pivot = new Vector2(0.5f, 0f);
            nameStatus.rectTransform.offsetMin = new Vector2(40f, 16f);
            nameStatus.rectTransform.offsetMax = new Vector2(-40f, 50f);
        }

        void BuildPractice()
        {
            practiceRoot = CreatePanel("PracticeOverlay", transform, new Color(0f, 0f, 0f, 0f), false);
            Stretch((RectTransform)practiceRoot.transform);

            topPanel = CreatePanel("TopTask", practiceRoot.transform, new Color(0.97f, 0.94f, 0.86f, 0.94f), false);
            var tp = (RectTransform)topPanel.transform;
            tp.anchorMin = tp.anchorMax = tp.pivot = new Vector2(0.5f, 1f);
            tp.anchoredPosition = new Vector2(0f, -34f);
            tp.sizeDelta = new Vector2(1240f, 128f);

            taskTitle = CreateText(topPanel.transform, "TaskTitle", "", 28, TextAnchor.MiddleLeft,
                new Color(0.26f, 0.19f, 0.13f));
            taskTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            taskTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            taskTitle.rectTransform.pivot = new Vector2(0f, 1f);
            taskTitle.rectTransform.offsetMin = new Vector2(34f, -64f);
            taskTitle.rectTransform.offsetMax = new Vector2(-420f, -16f);

            taskHint = CreateText(topPanel.transform, "TaskHint", "", 18, TextAnchor.MiddleLeft,
                new Color(0.43f, 0.35f, 0.27f));
            taskHint.rectTransform.anchorMin = new Vector2(0f, 0f);
            taskHint.rectTransform.anchorMax = new Vector2(1f, 0f);
            taskHint.rectTransform.pivot = new Vector2(0f, 0f);
            taskHint.rectTransform.offsetMin = new Vector2(34f, 18f);
            taskHint.rectTransform.offsetMax = new Vector2(-34f, 56f);

            targetText = CreateText(topPanel.transform, "Target", "", 16, TextAnchor.MiddleRight,
                new Color(0.48f, 0.34f, 0.20f));
            targetText.rectTransform.anchorMin = targetText.rectTransform.anchorMax = new Vector2(1f, 1f);
            targetText.rectTransform.pivot = new Vector2(1f, 1f);
            targetText.rectTransform.anchoredPosition = new Vector2(-26f, -16f);
            targetText.rectTransform.sizeDelta = new Vector2(380f, 30f);

            GameObject bottom = CreatePanel("BottomDialogue", practiceRoot.transform,
                new Color(0.10f, 0.09f, 0.08f, 0.86f), false);
            var bp = (RectTransform)bottom.transform;
            bp.anchorMin = bp.anchorMax = bp.pivot = new Vector2(0.5f, 0f);
            bp.anchoredPosition = new Vector2(0f, 32f);
            bp.sizeDelta = new Vector2(1240f, 230f);

            GameObject portrait = CreatePanel("Portrait", bottom.transform, new Color(0.80f, 0.56f, 0.32f, 1f), false);
            var pr = (RectTransform)portrait.transform;
            pr.anchorMin = pr.anchorMax = new Vector2(0f, 0.5f);
            pr.pivot = new Vector2(0f, 0.5f);
            pr.anchoredPosition = new Vector2(30f, 0f);
            pr.sizeDelta = new Vector2(140f, 140f);
            Text mark = CreateText(portrait.transform, "Mark", "锤", 56, TextAnchor.MiddleCenter, Color.white);
            Stretch(mark.rectTransform);

            bottomSpeaker = CreateText(bottom.transform, "Speaker", "王大锤", 22, TextAnchor.MiddleLeft,
                new Color(0.96f, 0.82f, 0.55f));
            bottomSpeaker.rectTransform.anchorMin = new Vector2(0f, 1f);
            bottomSpeaker.rectTransform.anchorMax = new Vector2(1f, 1f);
            bottomSpeaker.rectTransform.pivot = new Vector2(0f, 1f);
            bottomSpeaker.rectTransform.offsetMin = new Vector2(196f, -58f);
            bottomSpeaker.rectTransform.offsetMax = new Vector2(-260f, -18f);

            bottomDialogue = CreateText(bottom.transform, "Dialogue", "", 21, TextAnchor.UpperLeft,
                new Color(0.96f, 0.94f, 0.88f));
            bottomDialogue.rectTransform.anchorMin = new Vector2(0f, 0f);
            bottomDialogue.rectTransform.anchorMax = new Vector2(1f, 1f);
            bottomDialogue.rectTransform.offsetMin = new Vector2(196f, 34f);
            bottomDialogue.rectTransform.offsetMax = new Vector2(-260f, -64f);

            progressText = CreateText(bottom.transform, "Progress", "", 24, TextAnchor.MiddleRight,
                new Color(0.96f, 0.82f, 0.55f));
            progressText.rectTransform.anchorMin = new Vector2(1f, 1f);
            progressText.rectTransform.anchorMax = new Vector2(1f, 1f);
            progressText.rectTransform.pivot = new Vector2(1f, 1f);
            progressText.rectTransform.anchoredPosition = new Vector2(-28f, -20f);
            progressText.rectTransform.sizeDelta = new Vector2(200f, 40f);

            skipButton = CreateButton(bottom.transform, "Skip", "跳过教学", new Vector2(196f, 48f),
                new Color(0.30f, 0.27f, 0.24f, 1f));
            var sr = (RectTransform)skipButton.transform;
            sr.anchorMin = sr.anchorMax = new Vector2(1f, 0f);
            sr.pivot = new Vector2(1f, 0f);
            sr.anchoredPosition = new Vector2(-26f, 22f);
            skipLabel = skipButton.GetComponentInChildren<Text>();
            skipButton.onClick.AddListener(() => { if (game != null) KitchenAudioUi.Run(skipButton, "tutorial.skip", () => game.FirstDayRequestSkip()); });
        }

        GameObject CreatePanel(string name, Transform parent, Color color, bool raycast)
        {
            RectTransform rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = WhiteSprite();
            image.color = color;
            image.raycastTarget = raycast;
            return rect.gameObject;
        }

        Button CreateButton(Transform parent, string name, string label, Vector2 size, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = WhiteSprite();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text text = CreateText(rect, "Label", label, 20, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        Text CreateText(Transform parent, string name, string value, int size, TextAnchor alignment, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            return text;
        }

        static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        static Sprite whiteSprite;
        static Sprite WhiteSprite()
        {
            if (whiteSprite != null) return whiteSprite;
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            whiteSprite.name = "FirstDayTutorialWhite";
            return whiteSprite;
        }
    }
}