using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NiniUI.Shared;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NiniUI.Tutorial
{
    public sealed class TutorialPage : MonoBehaviour
    {
        public Text body, speaker, subtitle, progress, continueCaption, pageCounter;
        public Button continueButton, skipButton, skipConfirmButton, skipCancelButton, nameConfirmButton;
        public GameObject skipDialog, namePanel;
        public InputField nameInput;
        public Text nameTitle, nameError;
        public TutorialTaskStrip taskStrip;
        public TutorialGuideArrow guideArrow;
        [Min(1)] public float charactersPerSecond = 28;
        public TutorialStringEvent onGlyphRevealed = new TutorialStringEvent();
        public UnityEngine.Events.UnityEvent onTypingStarted = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent onTypingStopped = new UnityEngine.Events.UnityEvent();
        public TutorialStringEvent onDialogueRead = new TutorialStringEvent();
        public TutorialStringEvent onNameConfirmed = new TutorialStringEvent();
        public UnityEngine.Events.UnityEvent onSkipPracticeRequested = new UnityEngine.Events.UnityEvent();
        public TutorialBoolEvent onModalRequested = new TutorialBoolEvent();
        public TutorialBoolEvent onOrderCardSuppressionChanged = new TutorialBoolEvent();
        public bool IsTyping { get; private set; }
        public bool DialogueRead { get; private set; }
        public int PageIndex { get; private set; }
        public int PageCount => pages.Count;
        public string CurrentFullText => pages.Count == 0 ? "" : pages[PageIndex];
        public TutorialStep CurrentStep { get; private set; }
        public string BossName { get; private set; } = "";
        public string ShopName { get; private set; } = "";
        public bool ExternalModal { get; private set; }
        public bool ModalVisible => skipDialog.activeSelf || namePanel.activeSelf || (CurrentStep != null && CurrentStep.IsOpeningModal && !DialogueRead);
        readonly List<string> pages = new List<string>();
        int[] elements;
        int revealed, rank;
        float revealClock, nextGlyphTime;
        bool wasModal, inputWasFocused, typingSuspended, wasOrderSuppressed;
        Transform target;
        Camera targetCamera;
        string arrowLabel;
        bool needsName;

        void Awake()
        {
            continueButton.onClick.AddListener(() => MeowKitchen.KitchenAudioUi.Run(continueButton, "tutorial.continue", Advance));
            skipButton.onClick.AddListener(() => MeowKitchen.KitchenAudioUi.Run(skipButton, "tutorial.skip", OpenSkip));
            skipCancelButton.onClick.AddListener(() => MeowKitchen.KitchenAudioUi.Run(skipCancelButton, "tutorial.skip-cancel", CancelSkip));
            skipConfirmButton.onClick.AddListener(() => MeowKitchen.KitchenAudioUi.Run(skipConfirmButton, "tutorial.skip-confirm", ConfirmSkip));
            nameConfirmButton.onClick.AddListener(() => MeowKitchen.KitchenAudioUi.Run(nameConfirmButton, "tutorial.name-confirm", ConfirmName));
            nameInput.characterLimit = 0;
            nameInput.onValueChanged.AddListener(_ => ValidateName());
        }
        public void SetNames(string boss, string shop, int currentRank = 999)
        {
            if (NiniNameRules.TryValidate(boss, out var b)) BossName = b;
            if (NiniNameRules.TryValidate(shop, out var s)) ShopName = s;
            rank = currentRank;
        }
        string Expand(string text) => (text ?? "").Replace("{老板名}", BossName).Replace("{店名}", ShopName).Replace("{名次}", rank.ToString(CultureInfo.InvariantCulture));

        public void Present(TutorialStep step, Transform worldTarget = null, Camera camera = null, string caption = null)
        {
            if (step == null) throw new ArgumentNullException(nameof(step));
            bool changed = CurrentStep == null || CurrentStep.id != step.id;
            target = worldTarget; targetCamera = camera; arrowLabel = caption ?? step.title;
            if (!changed) { RefreshArrow(); RefreshOrderSuppression(); return; }
            StopTyping(); skipDialog.SetActive(false); namePanel.SetActive(false);
            CurrentStep = step; DialogueRead = false; PageIndex = 0; needsName = !string.IsNullOrEmpty(step.namePrompt);
            speaker.text = "王大锤"; subtitle.text = "忠实的小助理";
            progress.text = step.IsPractice ? "教学任务 " + step.practiceStage + "/3" : "";
            skipButton.gameObject.SetActive(step.IsPractice);
            taskStrip.Present(step.title, step.hint, step.operationNumber);
            BuildPages(Expand(step.dialogue)); StartPage(); RefreshArrow(); RefreshModal(); RefreshOrderSuppression();
        }
        void BuildPages(string source)
        {
            pages.Clear(); Canvas.ForceUpdateCanvases();
            foreach (var paragraph in source.Split(new[] { '／' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string remaining = paragraph.Trim();
                while (remaining.Length > 0)
                {
                    int[] positions = StringInfo.ParseCombiningCharacters(remaining);
                    int low = 1, high = positions.Length, fit = 1;
                    var settings = body.GetGenerationSettings(body.rectTransform.rect.size);
                    while (low <= high)
                    {
                        int mid = (low + high) / 2;
                        string part = ElementPrefix(remaining, positions, mid);
                        float height = body.cachedTextGeneratorForLayout.GetPreferredHeight(part, settings) / body.pixelsPerUnit;
                        if (height <= body.rectTransform.rect.height + .1f) { fit = mid; low = mid + 1; }
                        else high = mid - 1;
                    }
                    if (fit < positions.Length)
                    {
                        // Prefer a sentence boundary without producing a nearly empty page.
                        for (int i = fit - 1; i >= fit / 2; i--)
                            if ("。！？；，,.!?;".IndexOf(remaining[positions[i]]) >= 0) { fit = i + 1; break; }
                    }
                    string page = ElementPrefix(remaining, positions, fit);
                    pages.Add(page); remaining = remaining.Substring(page.Length).TrimStart();
                }
            }
            if (pages.Count == 0) pages.Add("");
        }
        static string ElementPrefix(string value, int[] indices, int count) => count >= indices.Length ? value : value.Substring(0, indices[count]);
        void StartPage()
        {
            elements = StringInfo.ParseCombiningCharacters(CurrentFullText); revealed = 0; revealClock = 0;
            body.text = ""; IsTyping = elements.Length > 0;
            pageCounter.text = PageCount > 1 ? "对话 " + (PageIndex + 1) + "/" + PageCount : "";
            continueCaption.text = "按【空格】显示整段";
            if (IsTyping) onTypingStarted.Invoke(); else FinishTyping();
        }
        void Update()
        {
            bool editing = nameInput.isFocused || Input.compositionString.Length > 0 || IsAnyInputFocused();
            if (!ExternalModal && !skipDialog.activeSelf && !editing && !inputWasFocused && Input.GetKeyDown(KeyCode.Space)) Advance();
            inputWasFocused = editing;
            if (namePanel.activeSelf) ValidateName();
            if (IsTyping && !ExternalModal && !skipDialog.activeSelf)
            {
                revealClock += Time.unscaledDeltaTime * charactersPerSecond;
                int next = Mathf.Min(elements.Length, Mathf.FloorToInt(revealClock));
                if (next > revealed)
                {
                    string glyph = CurrentFullText.Substring(elements[next - 1], (next < elements.Length ? elements[next] : CurrentFullText.Length) - elements[next - 1]);
                    revealed = next; body.text = ElementPrefix(CurrentFullText, elements, revealed);
                    if (!string.IsNullOrWhiteSpace(glyph) && !char.IsPunctuation(glyph[0]) && Time.unscaledTime >= nextGlyphTime)
                    { onGlyphRevealed.Invoke(glyph); nextGlyphTime = Time.unscaledTime + .0625f; }
                    if (revealed == elements.Length) FinishTyping();
                }
            }
        }
        static bool IsAnyInputFocused()
        {
            if (!EventSystem.current || !EventSystem.current.currentSelectedGameObject) return false;
            var input = EventSystem.current.currentSelectedGameObject.GetComponent<InputField>();
            return input && input.isFocused;
        }
        public void Advance()
        {
            if (CurrentStep == null || ExternalModal || skipDialog.activeSelf || namePanel.activeSelf || Input.compositionString.Length > 0 || IsAnyInputFocused()) return;
            if (IsTyping) { body.text = CurrentFullText; FinishTyping(); return; }
            if (PageIndex + 1 < PageCount) { PageIndex++; StartPage(); return; }
            if (needsName) { ShowNamePrompt(); return; }
            if (!DialogueRead)
            {
                DialogueRead = true; continueCaption.text = CurrentStep.HasTask ? "完成上方操作后继续" : "";
                RefreshModal(); onDialogueRead.Invoke(CurrentStep.id);
            }
        }
        void FinishTyping()
        {
            bool wasTyping = IsTyping; IsTyping = false; body.text = CurrentFullText;
            continueCaption.text = "按【空格】继续";
            if (wasTyping) onTypingStopped.Invoke();
            if (needsName && PageIndex + 1 == PageCount) ShowNamePrompt();
        }
        void StopTyping() { if (IsTyping) onTypingStopped.Invoke(); IsTyping = false; }
        void ShowNamePrompt()
        {
            if (namePanel.activeSelf) return;
            namePanel.SetActive(true);
            bool boss = CurrentStep.namePrompt == "boss";
            nameTitle.text = boss ? "确认老板名" : "确认店名";
            nameInput.text = boss ? BossName : ShopName;
            ValidateName(); RefreshModal();
        }
        public void ValidateName()
        {
            bool valid = NiniNameRules.TryValidate(nameInput.text, out _);
            nameError.text = valid ? "可修改，也可直接确认 · 1–10 个可见字符" : "请输入 1–10 个可见字符，不含换行或控制字符";
            nameConfirmButton.interactable = valid && Input.compositionString.Length == 0 && !ExternalModal;
        }
        public void ConfirmName()
        {
            if (!namePanel.activeSelf || ExternalModal || Input.compositionString.Length != 0 || !NiniNameRules.TryValidate(nameInput.text, out var value)) return;
            if (CurrentStep.namePrompt == "boss") BossName = value; else ShopName = value;
            NiniNameSession.Seed(BossName, ShopName);
            needsName = false; nameInput.DeactivateInputField(); namePanel.SetActive(false);
            DialogueRead = true; continueCaption.text = ""; RefreshModal();
            var confirmedId = CurrentStep.id;
            var confirmedField = CurrentStep.namePrompt;
            onNameConfirmed.Invoke(confirmedField);
            onDialogueRead.Invoke(confirmedId);
        }
        public void OpenSkip()
        {
            if (CurrentStep == null || !CurrentStep.IsPractice || ExternalModal || skipDialog.activeSelf) return;
            if (IsTyping && !ExternalModal) onTypingStopped.Invoke();
            skipDialog.SetActive(true); RefreshArrow(); RefreshModal();
        }
        public void CancelSkip() { bool wasOpen = skipDialog.activeSelf; skipDialog.SetActive(false); if (wasOpen && IsTyping && !ExternalModal) onTypingStarted.Invoke(); RefreshArrow(); RefreshModal(); }
        public void ConfirmSkip()
        {
            if (!skipDialog.activeSelf || ExternalModal) return;
            skipDialog.SetActive(false); RefreshModal(); RefreshArrow();
            // Only request. The main program must accept, clean practice objects and report the next step.
            onSkipPracticeRequested.Invoke();
        }
        public void SetExternalModal(bool value)
        {
            if (value != ExternalModal && IsTyping && !skipDialog.activeSelf)
            { if (value) onTypingStopped.Invoke(); else onTypingStarted.Invoke(); }
            ExternalModal = value; continueButton.interactable = !value; skipButton.interactable = !value;
            RefreshArrow(); ValidateName();
        }
        public void ResetPresentation()
        {
            StopTyping(); typingSuspended = false; CurrentStep = null; pages.Clear(); DialogueRead = false;
            skipDialog.SetActive(false); namePanel.SetActive(false); taskStrip.Present("隐藏", "", 0);
            RefreshArrow(); RefreshModal(); RefreshOrderSuppression();
        }
        void RefreshOrderSuppression()
        {
            bool suppress = isActiveAndEnabled && CurrentStep != null && CurrentStep.HasTask;
            if (suppress == wasOrderSuppressed) return;
            wasOrderSuppressed = suppress; onOrderCardSuppressionChanged.Invoke(suppress);
        }
        void RefreshArrow() => guideArrow.Bind(target, targetCamera, arrowLabel, !ExternalModal && !skipDialog.activeSelf && CurrentStep != null && CurrentStep.target != "隐藏");
        void RefreshModal()
        {
            bool value = ModalVisible;
            if (value == wasModal) return;
            wasModal = value; onModalRequested.Invoke(value);
        }
        void OnDisable()
        {
            typingSuspended = IsTyping;
            StopTyping();
            if (wasModal) { wasModal = false; onModalRequested.Invoke(false); }
            if (wasOrderSuppressed) { wasOrderSuppressed = false; onOrderCardSuppressionChanged.Invoke(false); }
        }
        void OnEnable()
        {
            if (typingSuspended && CurrentStep != null)
            {
                typingSuspended = false; IsTyping = true;
                if (!ExternalModal && !skipDialog.activeSelf) onTypingStarted.Invoke();
            }
            if (namePanel && skipDialog) { RefreshModal(); RefreshOrderSuppression(); }
        }
    }
}
