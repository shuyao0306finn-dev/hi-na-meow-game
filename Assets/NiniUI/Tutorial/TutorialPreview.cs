using System;
using NiniUI.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace NiniUI.Tutorial
{
    // This host is deliberately excluded from the production prefab.
    public sealed class TutorialPreview : MonoBehaviour
    {
        public TutorialUiAdapter adapter;
        public Transform exampleTarget;
        public Camera worldCamera;
        public GameObject previewControls;
        public Text debugText;
        public Button previousButton, nextButton, resultButton, modalButton, restartButton;
        public int Index { get; private set; }
        public int SkipRequests { get; private set; }
        bool externalModal;
        void Start()
        {
            if (!NiniNameSession.Seed(NiniNameSession.Boss, NiniNameSession.Shop)) NiniNameSession.Seed("霸气豪喵", "豪喵蛋烘糕");
            adapter.Begin("ui-preview-only", 1, NiniNameSession.Boss, NiniNameSession.Shop);
            previousButton.onClick.AddListener(() => Select(Index - 1));
            nextButton.onClick.AddListener(() => Select(Index + 1));
            resultButton.onClick.AddListener(CompletePreviewOperation);
            restartButton.onClick.AddListener(() => Select(0));
            modalButton.onClick.AddListener(() => { externalModal = !externalModal; adapter.page.SetExternalModal(externalModal); RefreshDebug(); });
            adapter.page.onDialogueRead.AddListener(OnRead);
            adapter.page.onSkipPracticeRequested.AddListener(() => { SkipRequests++; Select(Array.FindIndex(adapter.Copy.steps, s => s.id == "TXT-OPEN-08")); });
            adapter.page.onModalRequested.AddListener(value => { Cursor.visible = true; Cursor.lockState = CursorLockMode.None; });
            Select(0); Cursor.visible = true;
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) previewControls.SetActive(!previewControls.activeSelf);
            if (!adapter.page.ModalVisible && !externalModal && Input.compositionString.Length == 0 && Input.GetKeyDown(KeyCode.F)) CompletePreviewOperation();
        }
        void OnRead(string id)
        {
            var step = adapter.Copy.Find(id);
            // Demo-only automatic story transitions. Real game chooses its actual next state.
            if (step.IsOpeningModal || id == "TXT-SUP-03" || id == "TXT-SUP-07" || id == "TXT-SUP-08") Select(Index + 1);
        }
        public void Select(int index)
        {
            Index = Mathf.Clamp(index, 0, adapter.Copy.steps.Length - 1);
            var step = adapter.Copy.steps[Index];
            adapter.Apply(new TutorialViewState { stepId = step.id, bossName = adapter.page.BossName, shopName = adapter.page.ShopName, worldTarget = step.target == "隐藏" ? null : exampleTarget, worldCamera = worldCamera, arrowCaption = step.title, externalModalOpen = externalModal });
            RefreshDebug();
        }
        public void CompletePreviewOperation()
        {
            if (externalModal || adapter.page.skipDialog.activeSelf || adapter.page.namePanel.activeSelf) return;
            adapter.ReportSuccessfulResult(adapter.Copy.steps[Index].id); Select(Index + 1);
        }
        void RefreshDebug()
        {
            var s = adapter.Copy.steps[Index];
            debugText.text = "教程 UI 独立预览　" + (Index + 1) + "/58\n" + s.sourceId + "\n" +
                "空格：读台词　F：模拟操作完成\nF1：隐藏 / 显示预览工具\n" +
                (externalModal ? "模拟外部界面已打开\n" : "") + "完成条件：" + s.completion;
        }
    }
}
