using System;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    /// <summary>
    /// The single UI-to-audio bridge. Callers report an accepted button action;
    /// this bridge never watches parent mouse input, so one physical click cannot be
    /// counted by both a panel and a child button.
    /// </summary>
    public static class KitchenAudioUi
    {
        static KitchenGame game;
        static KitchenAudioManager manager;
        static KitchenMusicController music;
        static int clickSerial;

        public static KitchenAudioManager Manager { get { return manager; } }
        public static KitchenGame Game { get { return game; } }

        public static void Attach(KitchenGame owner, KitchenAudioManager audioManager, KitchenMusicController musicController)
        {
            game = owner;
            manager = audioManager;
            music = musicController;
        }

        public static void Detach(KitchenAudioManager audioManager)
        {
            if (manager != null && manager != audioManager) return;
            game = null;
            manager = null;
            music = null;
        }

        /// <summary>
        /// True only when the button can currently accept a real click. This also
        /// rejects onClick.Invoke() in checks while the button is disabled or hidden.
        /// </summary>
        public static bool CanAccept(Button button)
        {
            if (button == null || !button.isActiveAndEnabled) return false;
            if (!button.gameObject.activeInHierarchy || !button.interactable) return false;
            for (Transform node = button.transform; node != null; node = node.parent)
            {
                CanvasGroup group = node.GetComponent<CanvasGroup>();
                if (group != null && (!group.interactable || !group.blocksRaycasts)) return false;
            }
            return true;
        }

        /// <summary>Runs an action once after the button gate accepts, then plays one click.</summary>
        public static bool Run(Button button, string sourceId, Action acceptedAction)
        {
            if (!CanAccept(button)) return false;
            acceptedAction?.Invoke();
            PlayAccepted(button, sourceId);
            return true;
        }

        /// <summary>Use after a handler has completed its own acceptance checks.</summary>
        public static bool PlayAccepted(Button button, string sourceId)
        {
            if (manager == null || button == null) return false;
            return Play(sourceId, "button:" + button.GetInstanceID());
        }

        public static bool FailureClick(Button button, string sourceId)
        {
            return CanAccept(button) && Play(sourceId, "button:" + button.GetInstanceID());
        }

        public static bool Play(string sourceId)
        {
            return Play(sourceId, "ui");
        }

        public static bool PlayTyping()
        {
            return manager != null && manager.PlayTyping();
        }

        public static bool PlayEffect(string sfxId, string sourceId)
        {
            if (manager == null || string.IsNullOrEmpty(sfxId)) return false;
            return manager.PlayOneShot(sfxId, "effect:" + (sourceId ?? "event"),
                (sourceId ?? "event") + ":" + clickSerial++, Vector3.zero);
        }

        static bool Play(string sourceId, string instanceId)
        {
            if (manager == null) return false;
            clickSerial++;
            string safeSource = string.IsNullOrEmpty(sourceId) ? "ui" : sourceId;
            string safeInstance = string.IsNullOrEmpty(instanceId) ? "ui" : instanceId;
            return manager.PlayOneShot(KitchenSfxIds.UiClick,
                "ui:" + safeSource + ":" + safeInstance,
                "ui-click:" + safeSource + ":" + safeInstance + ":" + clickSerial,
                Vector3.zero);
        }

        /// <summary>
        /// Success-only open handlers consume the real closed-to-open edge now and
        /// skip the generic click, preventing a second open sound next frame.
        /// </summary>
        public static void ObserveOpen()
        {
            if (music != null) music.ObserveOpenNow();
        }
        /// <summary>
        /// Cold-storage buttons sample successful take/put immediately. Success
        /// replaces the generic click; failed commands call FailureClick explicitly.
        /// </summary>
        public static void ObserveSuccess()
        {
            if (game != null) game.ObserveAudioNow();
        }
    }
}
