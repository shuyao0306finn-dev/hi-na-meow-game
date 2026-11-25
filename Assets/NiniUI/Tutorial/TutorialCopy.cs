using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace NiniUI.Tutorial
{
    [Serializable] public class TutorialStringEvent : UnityEvent<string> { }
    [Serializable] public class TutorialBoolEvent : UnityEvent<bool> { }
    [Serializable] public class TutorialNamesEvent : UnityEvent<string, string> { }
    [Serializable]
    public sealed class TutorialStep
    {
        public string id, sourceId, stage, trigger, title, hint, target, dialogue, completion, namePrompt;
        public int practiceStage;
        public int operationNumber;
        public bool HasTask => title != "隐藏" && !string.IsNullOrEmpty(title);
        public bool IsPractice => stage == "practice";
        public bool IsOpeningModal => stage == "opening" && !HasTask;
    }
    [Serializable] public sealed class TutorialCopy
    {
        public string sourceUrl, capturedAt;
        public TutorialStep[] steps;
        public static TutorialCopy Read(TextAsset source)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            var result = JsonUtility.FromJson<TutorialCopy>(source.text);
            var unique = new HashSet<string>();
            foreach (var step in result.steps)
                if (string.IsNullOrEmpty(step.id) || !unique.Add(step.id) || string.IsNullOrWhiteSpace(step.dialogue))
                    throw new InvalidOperationException("Invalid tutorial copy: " + step.id);
            return result;
        }
        public TutorialStep Find(string id) => Array.Find(steps, s => s.id == id || s.sourceId == id);
    }

    [Serializable]
    public sealed class TutorialViewState
    {
        public string stepId, bossName, shopName, dialogueOverride;
        public int rank = 999;
        // The game owns all completion decisions, stock, cash and timers.
        public bool externalModalOpen;
        public Transform worldTarget;
        public Camera worldCamera;
        public string arrowCaption;
    }
}
