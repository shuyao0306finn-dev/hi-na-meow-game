using System;
using System.Collections.Generic;
using NiniUI.Shared;
using UnityEngine;

namespace NiniUI.Tutorial
{
    [Serializable] public sealed class TutorialProgress
    {
        public string profileId, stepId, bossName, shopName;
        public int businessDay = 1;
        public string[] readSteps = Array.Empty<string>();
        public string[] completedSteps = Array.Empty<string>();
        public string[] acceptedResults = Array.Empty<string>();
    }
    public sealed class TutorialUiAdapter : MonoBehaviour
    {
        public TextAsset copySource;
        public TutorialPage page;
        public TutorialStringEvent onStepResultAccepted = new TutorialStringEvent();
        public TutorialNamesEvent onNamesCommitted = new TutorialNamesEvent();
        public TutorialCopy Copy { get; private set; }
        readonly HashSet<string> read = new HashSet<string>();
        readonly HashSet<string> completed = new HashSet<string>();
        readonly HashSet<string> acceptedResults = new HashSet<string>();
        string profile = "";
        int day = 1;
        void Awake()
        {
            Copy = TutorialCopy.Read(copySource);
            page.onDialogueRead.AddListener(id => read.Add(id));
            page.onNameConfirmed.AddListener(_ => onNamesCommitted.Invoke(page.BossName, page.ShopName));
        }
        public void Begin(string profileId, int businessDay, string bossName, string shopName)
        {
            if (!NiniNameRules.TryValidate(bossName, out _) || !NiniNameRules.TryValidate(shopName, out _))
                throw new ArgumentException("Names must contain 1–10 visible characters.");
            profile = profileId; day = businessDay; read.Clear(); completed.Clear(); acceptedResults.Clear();
            page.ResetPresentation(); page.SetNames(bossName, shopName);
        }
        public void Apply(TutorialViewState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var step = Copy.Find(state.stepId);
            if (step == null) throw new ArgumentException("Unknown tutorial id: " + state.stepId);
            if(state.dialogueOverride!=null)step=new TutorialStep {
                id=step.id,sourceId=step.sourceId,stage=step.stage,trigger=step.trigger,title=step.title,hint=step.hint,
                target=step.target,dialogue=state.dialogueOverride,completion=step.completion,namePrompt=step.namePrompt,
                practiceStage=step.practiceStage,operationNumber=step.operationNumber
            };
            page.gameObject.SetActive(true);
            page.SetNames(state.bossName ?? page.BossName, state.shopName ?? page.ShopName, state.rank);
            page.SetExternalModal(state.externalModalOpen);
            page.Present(step, state.worldTarget, state.worldCamera, state.arrowCaption);
        }
        public bool ReportSuccessfulResult(string stepId, string operationId = null)
        {
            var step = Copy.Find(stepId);
            if (step == null) throw new ArgumentException("Unknown tutorial id: " + stepId);
            if (!acceptedResults.Add(step.id + ":" + (operationId ?? "once"))) return false;
            completed.Add(step.id);
            // Main gameplay calls this only AFTER evaluating step.completion.
            // It never auto-advances a cooking step from Space or a button click.
            onStepResultAccepted.Invoke(step.id); return true;
        }
        public bool WasRead(string id) => read.Contains(Copy.Find(id)?.id ?? id);
        public bool WasCompleted(string id) => completed.Contains(Copy.Find(id)?.id ?? id);
        public TutorialProgress Capture() => new TutorialProgress
        {
            profileId = profile, businessDay = day, stepId = page.CurrentStep?.id,
            bossName = page.BossName, shopName = page.ShopName,
            readSteps = new List<string>(read).ToArray(), completedSteps = new List<string>(completed).ToArray(),
            acceptedResults = new List<string>(acceptedResults).ToArray()
        };
        public void Restore(TutorialProgress progress, TutorialViewState actualState)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            Begin(progress.profileId, progress.businessDay, progress.bossName, progress.shopName);
            foreach (var id in progress.readSteps ?? Array.Empty<string>()) read.Add(id);
            foreach (var id in progress.completedSteps ?? Array.Empty<string>()) completed.Add(id);
            foreach (var id in progress.acceptedResults ?? Array.Empty<string>()) acceptedResults.Add(id);
            // Restored inventory/order state chooses the prompt, never the stale saved step alone.
            Apply(actualState);
        }
        public void Hide() => page.gameObject.SetActive(false);
    }
}
