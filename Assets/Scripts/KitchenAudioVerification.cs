using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using NiniUI.Integration;

namespace MeowKitchen
{
    /// <summary>Opt-in Windows/Play Mode behavioral probe; all audio fixtures remain in memory.</summary>
    public sealed class KitchenAudioVerification : MonoBehaviour
    {
        readonly List<string> results = new List<string>();
        readonly List<AudioClip> clips = new List<AudioClip>();
        KitchenGame game;
        KitchenAudioManager manager;
        KitchenAudioConfig fixture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-audio-smoke") < 0) return;
            new GameObject("Audio behavioral verification").AddComponent<KitchenAudioVerification>();
        }

        IEnumerator Start()
        {
            IEnumerator checks = Run();
            string failure = null;
            while (true)
            {
                bool more;
                try { more = checks.MoveNext(); }
                catch (Exception error) { failure = error.ToString(); break; }
                if (!more) break;
                yield return checks.Current;
            }
            if (failure != null) results.Add("FAIL " + failure);
            results.Add("FORMAL_AUDIO_LISTENING_UNAVAILABLE: in-memory tones test lifecycle; import checks validate delivered clips separately.");
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-evidence-dir");
            string output = i >= 0 && i + 1 < args.Length ? args[i + 1] :
                Path.GetFullPath(Path.Combine(Application.dataPath, "../../outputs/resource-plan-20261124/runtime"));
            Directory.CreateDirectory(output);
            File.WriteAllLines(Path.Combine(output, "audio-runtime-checks.txt"), results, new UTF8Encoding(false));
            foreach (string result in results) Debug.Log(result);
            Debug.Log("AUDIO_RUNTIME_" + (failure == null ? "PASS" : "FAIL") + " assertions=" + (results.Count - 1));
            if (fixture) Destroy(fixture);
            foreach (AudioClip clip in clips) if (clip) Destroy(clip);
#if UNITY_EDITOR
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(failure == null ? 0 : 1);
            else UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(failure == null ? 0 : 1);
#endif
        }

        void Check(bool condition, string criterion)
        {
            if (!condition) throw new InvalidOperationException(criterion);
            results.Add("PASS " + criterion);
        }

        AudioClip Tone(string name, float seconds)
        {
            int size = Mathf.Max(1, Mathf.RoundToInt(22050 * seconds));
            var data = new float[size];
            for (int n = 0; n < size; n++) data[n] = Mathf.Sin(n * 2f * Mathf.PI * 440f / 22050f) * .02f;
            var clip = AudioClip.Create("TEST_ONLY_" + name, size, 1, 22050, false);
            clip.SetData(data, 0); clips.Add(clip); return clip;
        }

        KitchenAudioConfig CreateFixture()
        {
            var config = ScriptableObject.CreateInstance<KitchenAudioConfig>();
            config.sfx = new KitchenSfxDefinition[KitchenSfxIds.All.Length];
            for (int n = 0; n < config.sfx.Length; n++)
            {
                string id = KitchenSfxIds.All[n];
                bool ui = id == KitchenSfxIds.UiClick || id == KitchenSfxIds.TabletOpen || id == KitchenSfxIds.FreezerOpen;
                config.sfx[n] = new KitchenSfxDefinition { id = id, clip = Tone(id, .4f), spatialBlend = ui ? 0f : 1f, volume = .1f };
            }
            config.typingClip = Tone("typing", .06f);
            config.typingVolume = .1f;
            config.bgm = new[] {
                new KitchenMusicDefinition { id = "TEST-B", title = "Test second", order = 20, clip = Tone("B", 8), volume = .1f },
                new KitchenMusicDefinition { id = "TEST-A", title = "Test first", order = 10, clip = Tone("A", 8), volume = .1f },
                new KitchenMusicDefinition { id = "TEST-C", title = "Test third", order = 30, clip = Tone("C", 8), volume = .1f }
            };
            return config;
        }

        IEnumerator Run()
        {
            yield return null;
            game = FindObjectOfType<KitchenGame>();
            Check(game && game.AudioManager, "scene installs one unified audio manager");
            game.automated = true;
            game.enabled = false;
            var musicInput = game.GetComponent<KitchenMusicController>();
            if (musicInput) musicInput.enabled = false;
            game.pref = new LocalSettings(new MemoryStore());
            SettingsMasterAudio.InitializeWithStore(game.pref.Store);
            game.started = true;
            game.menuOpen = false;
            manager = game.AudioManager;
            var delivered = KitchenAudioConfig.LoadDefault();
            Check(delivered != null && delivered.FindMissingSfxIds().Count == 0 && delivered.typingClip != null &&
                  delivered.bgm != null && delivered.bgm.Length == 7,
                "scene build contains all delivered SFX and the typing clip");
            manager.Initialize(delivered);
            musicInput.Initialize(game, manager);
            Check(manager.SelectedTrackId == KitchenBgmIds.Title, "delivered BGM starts on the title theme");
            game.started = false;
            Check(musicInput.ResolveContextTrack() == KitchenBgmIds.Title, "title context selects title BGM");
            game.started = true;
            game.model.BeginPreOpenDay();
            Check(musicInput.ResolveContextTrack() == KitchenBgmIds.Kitchen, "shift context selects kitchen BGM");
            musicInput.enabled = false;
            Check(manager.PlayOneShot(KitchenSfxIds.CashCollect, "delivered-probe", "delivered-once", Vector3.zero),
                "delivered positional clip loads and plays");
            Check(manager.PlayTyping(), "delivered typing clip loads and plays");
            Check(manager.PlayOneShot(KitchenSfxIds.StartShift, "delivered-start", "delivered-start", Vector3.zero),
                "delivered shift-start sting loads and plays");
            Check(manager.PlayOneShot(KitchenSfxIds.MailNotify, "delivered-mail", "delivered-mail", Vector3.zero),
                "delivered mail notification loads and plays");
            fixture = CreateFixture();
            manager.Initialize(fixture);
            Check(FindObjectsOfType<KitchenAudioManager>().Length == 1, "reinitialization does not duplicate managers");
            Check(manager.MusicSourceCount <= 2, "BGM uses at most two sources");
            manager.SelectTrack("deleted-id");
            Check(manager.SelectedTrackId == "TEST-A", "unknown saved track falls back to first ordered valid track");
            manager.PreviousTrack(); Check(manager.SelectedTrackId == "TEST-C", "previous wraps first to last");
            manager.NextTrack(); Check(manager.SelectedTrackId == "TEST-A", "next wraps last to first");
            for (int n = 0; n < 24; n++) manager.NextTrack();
            Check(manager.SelectedTrackId == "TEST-A" && manager.MusicSourceCount <= 2, "rapid transitions keep the newest selection and bounded sources");
            manager.SetMusicEnabled(false, 0f);
            manager.NextTrack();
            Check(manager.SelectedTrackId == "TEST-B", "muted music still changes selected track");
            int count = manager.PlayedOneShotCount;
            Check(manager.PlayOneShot(KitchenSfxIds.Pickup, "fixture", "success-1", Vector3.zero), "successful SFX survives music mute");
            Check(!manager.PlayOneShot(KitchenSfxIds.Pickup, "fixture", "success-1", Vector3.zero) && manager.PlayedOneShotCount == count + 1,
                "one interaction identity plays once");
            Check(!manager.PlayOneShot("SFX-UNKNOWN", "fixture", "missing", Vector3.zero), "missing configuration never blocks gameplay");
            KitchenAudioUi.Attach(game, manager, musicInput);
            var buttonObject = new GameObject("Test accepted button", typeof(RectTransform), typeof(Button));
            var testButton = buttonObject.GetComponent<Button>();
            int accepted = 0;
            count = manager.PlayedOneShotCount;
            Check(KitchenAudioUi.Run(testButton, "probe", () => accepted++) && accepted == 1 && manager.PlayedOneShotCount == count + 1,
                "accepted ordinary button executes once and uses one generic sound");
            count = manager.PlayedOneShotCount;
            Check(KitchenAudioUi.PlayTyping() && manager.PlayedOneShotCount == count + 1,
                "tutorial typewriter uses its independent UI event");
            manager.SetSfxEnabled(false, .6f);
            count = manager.PlayedOneShotCount;
            Check(KitchenAudioUi.PlayTyping() && manager.PlayedOneShotCount == count + 1,
                "typing still advances safely while the shared SFX bus is muted");
            manager.SetSfxEnabled(true, .6f);
            testButton.interactable = false;
            Check(!KitchenAudioUi.Run(testButton, "probe", () => accepted++) && accepted == 1 && manager.PlayedOneShotCount == count + 1,
                "disabled button neither executes nor plays a sound");
            Destroy(buttonObject);
            manager.SetMusicEnabled(true, .6f);
            manager.SetScenePaused(false);
            manager.StartLoop(KitchenSfxIds.PanSizzle, "test-pan-1", "cake-1", Vector3.zero);
            manager.StartLoop(KitchenSfxIds.PanSizzle, "test-pan-2", "cake-2", Vector3.right);
            AudioSource first = manager.FindLoopSource("test-pan-1", "cake-1");
            manager.StartLoop(KitchenSfxIds.PanSizzle, "test-pan-1", "cake-1", Vector3.zero);
            Check(first && manager.ActiveLoopCount == 2 && manager.FindLoopSource("test-pan-1", "cake-1") == first,
                "dual pots remain independent and repeated start retains the same source");
            manager.StopLoop("test-pan-1", "wrong-cake", "stale event");
            Check(manager.ActiveLoopCount == 2, "stale instance cannot stop the current cake");
            yield return new WaitForSecondsRealtime(.08f);
            manager.SetScenePaused(true);
            float pausedTime = first.time;
            AudioSource musicDuringPause = manager.FindMusicSource(manager.SelectedTrackId);
            yield return new WaitForSecondsRealtime(.12f);
            Check(!first.isPlaying && Mathf.Abs(first.time - pausedTime) < .02f, "pause freezes positional loop playback position");
            Check(musicDuringPause && musicDuringPause.isPlaying, "BGM keeps playing while positional work sources are paused");
            count = manager.PlayedOneShotCount;
            Check(manager.PlayOneShot(KitchenSfxIds.UiClick, "fixture-ui", "during-pause", Vector3.zero) && manager.PlayedOneShotCount == count + 1,
                "UI effects remain available during business pause");
            manager.SetScenePaused(false);
            yield return null;
            Check(first.isPlaying, "last pause release resumes the same scene source");
            manager.StopLoop("test-pan-1", "cake-1", "taken");
            Check(manager.ActiveLoopCount == 1 && manager.FindLoopSource("test-pan-2", "cake-2"), "taking one cake leaves the second pot audible");
            manager.StartLoop(KitchenSfxIds.PanFire, "test-pan-2", "cake-2", Vector3.right);
            Check(manager.ActiveLoopCount == 1 && manager.FindLoopSource("test-pan-2", "cake-2").clip == fixture.FindSfx(KitchenSfxIds.PanFire).clip,
                "fire replaces sizzle for the correct pot without stacking");
            manager.ClearSceneSounds("new-test-run");
            Check(manager.ActiveLoopCount == 0, "run cleanup releases all previous scene loops");
            manager.StartLoop(KitchenSfxIds.Cut, "test-board", "potato-1", Vector3.zero, .08f);
            yield return new WaitForSecondsRealtime(.2f);
            Check(manager.ActiveLoopCount == 0, "processing sound stops at the remaining work duration");
            var musicChecks = VerifyMusic(fixture);
            while (musicChecks.MoveNext()) yield return musicChecks.Current;
            var gameplayChecks = VerifyGameplay();
            while (gameplayChecks.MoveNext()) yield return gameplayChecks.Current;
        }

        IEnumerator VerifyMusic(KitchenAudioConfig original)
        {
            manager.SelectTrack("TEST-A");
            yield return new WaitForSecondsRealtime(.4f);
            AudioSource current = manager.FindMusicSource("TEST-A");
            Check(current && current.isPlaying, "selected BGM actually plays after crossfade");
            manager.SetMusicEnabled(false, .6f);
            float position = current.time;
            yield return new WaitForSecondsRealtime(.12f);
            Check(!current.isPlaying && Mathf.Abs(current.time - position) < .02f, "BGM mute preserves its position");
            manager.SetMusicEnabled(true, .6f);
            yield return new WaitForSecondsRealtime(.08f);
            Check(current.isPlaying && current.time > position, "unmuting unchanged music resumes its position");
            manager.SetMusicEnabled(true, 0f);
            manager.NextTrack();
            manager.SetMusicEnabled(true, .6f);
            yield return null;
            current = manager.FindMusicSource("TEST-B");
            Check(current && current.time < .2f, "changing the selection at zero volume starts the new track from its beginning");
            var shortList = ScriptableObject.CreateInstance<KitchenAudioConfig>();
            shortList.sfx = original.sfx;
            shortList.bgm = new[] {
                new KitchenMusicDefinition { id = "SHORT-1", order = 1, clip = Tone("short1", .15f), volume = .1f },
                new KitchenMusicDefinition { id = "SHORT-2", order = 2, clip = Tone("short2", 4f), volume = .1f }
            };
            manager.Initialize(shortList);
            yield return new WaitForSecondsRealtime(.3f);
            Check(manager.SelectedTrackId == "SHORT-2", "finished track advances naturally to the next ordered track");
            shortList.bgm = new[] { shortList.bgm[1] };
            manager.Initialize(shortList);
            current = manager.FindMusicSource("SHORT-2");
            Check(manager.PlaylistCount == 1 && current && current.loop, "single delivered track loops");
            shortList.bgm = Array.Empty<KitchenMusicDefinition>();
            manager.Initialize(shortList);
            manager.NextTrack(); manager.PreviousTrack();
            Check(manager.PlaylistCount == 0 && manager.SelectedTrackId == "" && manager.MusicSourceCount == 0,
                "empty music list remains silent and navigation is safe");
            manager.Initialize(original);
            Destroy(shortList);
        }

        IEnumerator VerifyGameplay()
        {
            // Real state operations are sampled explicitly; no generated fixture is saved to Assets.
            game.Restart();
            game.ObserveAudioNow();
            game.model.reviews.Add(new ReviewEntry(
                "audio-mail-review", "audio-mail-order", "Customer01", "周一困", 5, "", null,
                false, false, false, 0, 1, new[] { new[] { Ingredient.Potato } }, false));
            int mailCount = manager.PlayedOneShotCount;
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == mailCount + 1, "new customer review dispatches one mail notification");
            game.Restart();
            game.ObserveAudioNow();
            manager.ClearSceneSounds("gameplay-test");
            int count = manager.PlayedOneShotCount;
            Check(game.model.Press(Spot.BowlShelf), "real bowl pickup succeeds");
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 1, "real pickup dispatches one sound");
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 1, "refreshing the unchanged hand does not replay pickup");
            Check(game.model.Press(Spot.Spare), "real table putdown succeeds");
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 2, "real putdown dispatches one sound");
            game.model.held = new Item(Kind.Batter);
            game.ObserveAudioNow();
            Check(game.model.Press(Spot.Pan), "first pan accepts batter");
            game.ObserveAudioNow();
            game.model.held = new Item(Kind.Batter);
            game.ObserveAudioNow();
            Check(game.model.Press(Spot.Pan2), "second pan accepts batter");
            game.ObserveAudioNow();
            Check(game.model.Press(Spot.BowlShelf), "pouring container is put away before taking a cooked cake");
            game.ObserveAudioNow();
            Check(manager.ActiveLoopCount == 2, "actual dual baking states create two loops");
            count = manager.PlayedOneShotCount;
            game.model.Tick(game.settings.bakingStageSeconds + .01f, false);
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 2, "actual bubbling transition rings once for each cake");
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 2, "resampling the same cooking phase rings neither again");
            game.model.Tick(game.settings.bakingStageSeconds, false);
            game.ObserveAudioNow();
            Check(game.model.Press(Spot.Pan), "cooked first cake can be taken");
            game.ObserveAudioNow();
            Check(manager.ActiveLoopCount == 1, "taking actual first cake stops only its loop");
            game.model.Tick(game.settings.bakingStageSeconds * 2, false);
            game.ObserveAudioNow();
            Check(game.model.FireAt(Spot.Pan2) && manager.ActiveLoopCount == 1, "actual second pot becomes fire without an extra loop");
            game.model.Tick(11f, false);
            game.ObserveAudioNow();
            Check(game.model.FireAt(Spot.Pan2) && manager.ActiveLoopCount == 1, "fire state persists beyond ten-second material duration");
            game.model.held = new Item(Kind.Extinguisher);
            game.model.Work(Spot.Pan2, game.settings.processingSeconds);
            game.ObserveAudioNow();
            Check(!game.model.FireAt(Spot.Pan2) && manager.ActiveLoopCount == 0, "actual extinguishing clears the second fire source");
            var processingChecks = VerifyProcessingAndCash();
            while (processingChecks.MoveNext()) yield return processingChecks.Current;
            yield return null;
            Check(game.settings.processingSeconds == 2 && Mathf.Approximately(game.settings.bakingStageSeconds, NiniUI.BakingTimer.BakingTiming.StageSeconds), "audio follows the latest develop gameplay timing");
        }

        IEnumerator VerifyProcessingAndCash()
        {
            game.model = new KitchenModel(game.settings, null, false, false);
            game.ObserveAudioNow();
            game.model.held = new Item(Kind.Potato);
            game.model.Press(Spot.Board);
            game.ObserveAudioNow();
            Check(!game.ObserveAudioWork(Spot.Board, true) && manager.ActiveLoopCount == 0,
                "putting a raw ingredient on the board does not start a cutting sound");
            game.model.Work(Spot.Board, .5f);
            Check(game.ObserveAudioWork(Spot.Board, true) && manager.ActiveLoopCount == 1, "actual cutting progress starts one sound");
            game.ObserveAudioWork(Spot.Board, false);
            Check(manager.ActiveLoopCount == 0 && Mathf.Approximately(game.model.At(Spot.Board).progress, .5f),
                "release stops cutting and preserves model progress");
            game.model.Work(Spot.Board, .5f);
            game.ObserveAudioWork(Spot.Board, true);
            Check(manager.ActiveLoopCount == 1 && Mathf.Approximately(game.model.At(Spot.Board).progress, 1f),
                "resumed cutting covers remaining progress with one source");
            game.menuOpen = true;
            game.RefreshCursor();
            Check(manager.ScenePaused, "accepted modal transition pauses work audio in the same frame");
            game.tablet.Open();
            manager.SetScenePaused(game.Paused);
            game.menuOpen = false;
            manager.SetScenePaused(game.Paused);
            Check(game.Paused && manager.ScenePaused, "closing one of two pause layers leaves work audio paused");
            float progress = game.model.At(Spot.Board).progress;
            yield return new WaitForSecondsRealtime(.1f);
            Check(Mathf.Approximately(game.model.At(Spot.Board).progress, progress), "audio pause does not advance processing state");
            game.tablet.Close();
            manager.SetScenePaused(game.Paused);
            Check(!manager.ScenePaused && manager.ActiveLoopCount == 1, "last pause layer restores the remaining cutting source");
            game.model.Work(Spot.Board, 1f);
            game.ObserveAudioWork(Spot.Board, true, true);
            Check(game.model.At(Spot.Board).kind == Kind.CutPotato && manager.ActiveLoopCount == 0, "completed cutting stops immediately");
            game.model.Press(Spot.Board); game.model.Press(Spot.Stove);
            game.model.Work(Spot.Stove, .25f); game.ObserveAudioWork(Spot.Stove, true);
            Check(manager.ActiveLoopCount == 1, "actual frying progress starts its continuous sound");
            game.model.Work(Spot.Stove, 1.75f); game.ObserveAudioWork(Spot.Stove, true, true);
            Check(manager.ActiveLoopCount == 0, "completed frying stops its continuous sound");
            game.model.slots[Spot.Mixing] = new Item(Kind.WetBowl);
            game.model.held = new Item(Kind.Mixer);
            game.model.Work(Spot.Mixing, .25f); game.ObserveAudioWork(Spot.Mixing, true);
            Check(manager.ActiveLoopCount == 1, "actual batter mixing starts its continuous sound");
            game.ObserveAudioWork(Spot.Mixing, false);
            Check(manager.ActiveLoopCount == 0, "batter mixing stops on release");
            game.model.slots[Spot.Mixing] = new Item(Kind.CreamBottle);
            game.model.held = new Item(Kind.Mixer);
            game.model.Work(Spot.Mixing, .25f); game.ObserveAudioWork(Spot.Mixing, true);
            Check(manager.ActiveLoopCount == 1, "actual cream whipping starts its dedicated work sound");
            game.ObserveAudioWork(Spot.Mixing, false);
            Check(manager.ActiveLoopCount == 0, "cream whipping stops on release");
            game.model = new KitchenModel(game.settings, null, false, false);
            game.ObserveAudioNow();
            game.model.SetBusinessOpen(true); game.ObserveAudioNow();
            int count = manager.PlayedOneShotCount;
            var plate = new Item(Kind.Plate);
            var cake = new Item(Kind.FoldedCake);
            cake.contents.Add(Ingredient.Potato); plate.cakes.Add(cake);
            game.model.held = plate; game.ObserveAudioNow();
            count = manager.PlayedOneShotCount;
            Check(game.model.Press(Spot.Delivery), "actual finished plate is accepted");
            game.ObserveAudioNow();
            Check(game.model.moneyOnTable > 0 && manager.PlayedOneShotCount == count + 1,
                "delivery creates one mail notification but does not ring cash collection");
            count = manager.PlayedOneShotCount;
            int balance = game.model.balance;
            Check(game.model.Press(Spot.Delivery), "actual table cash enters the balance");
            game.ObserveAudioNow();
            Check(game.model.balance > balance && manager.PlayedOneShotCount == count + 1, "cash rings only after actual receipt");
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 1, "resampling paid cash never duplicates its sound");
            Check(game.model.Press(Spot.Delivery), "next customer is actually greeted");
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 2, "new customer demand rings once at greeting");
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 2, "order refresh does not repeat the customer bell");
            game.model = new KitchenModel(game.settings, null, false, false);
            game.model.ConfigureCustomerFlow(true);
            game.model.WaitingForCustomer = true;
            game.ObserveAudioNow();
            count = manager.PlayedOneShotCount;
            game.model.SetBusinessOpen(true);
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count, "new arrival flow does not ring while the customer is walking");
            game.model.WaitingForCustomer = false;
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 1, "arrival at the counter rings the new order once");
            game.ObserveAudioNow();
            Check(manager.PlayedOneShotCount == count + 1, "arrival resampling does not ring the same order twice");
            game.model = new KitchenModel(game.settings, null, true, true);
            game.model.SetBusinessOpen(true);
            game.ObserveAudioNow();
            plate = new Item(Kind.Plate);
            cake = new Item(Kind.FoldedCake);
            cake.contents.AddRange(game.model.Order.cakes[0]);
            plate.cakes.Add(cake); game.model.held = plate;
            game.ObserveAudioNow();
            Check(game.model.Press(Spot.Delivery), "business fixture accepts a matching first plate");
            game.ObserveAudioNow();
            count = manager.PlayedOneShotCount; balance = game.model.balance;
            Check(game.model.Press(Spot.Delivery), "business fixture collects the actual table payment");
            int receipt = game.model.balance - balance;
            Check(receipt > 0 && game.model.Business.TryCash("audio-verification-fee", -receipt, "日费"), "business fee offsets collection in the same sampled mutation");
            game.ObserveAudioNow();
            Check(game.model.balance == balance && manager.PlayedOneShotCount == count + 1, "collection still rings when a fee leaves the net balance unchanged");
            var inputChecks = VerifyMusicInput();
            while (inputChecks.MoveNext()) yield return inputChecks.Current;
        }

        IEnumerator VerifyMusicInput()
        {
            var input = game.GetComponent<KitchenMusicController>();
            Check(input != null, "scene has one music input controller");
            input.Initialize(game, manager);
            game.menuOpen = true;
            manager.SelectTrack("TEST-A");
            Check(input.HandleTrackInput(true, false) && manager.SelectedTrackId == "TEST-B", "K/L music command works in an ordinary pause menu");
            string saved = input.PersistedTrackId;
            input.Initialize(game, manager);
            Check(input.PersistedTrackId == saved && saved == "TEST-B", "stable track choice persists in the injected global store");
            var inputObject = new GameObject("Test name input", typeof(RectTransform), typeof(Image), typeof(InputField));
            var textObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(inputObject.transform, false);
            var field = inputObject.GetComponent<InputField>();
            field.textComponent = textObject.GetComponent<Text>();
            field.textComponent.font = game.world.chineseFont;
            field.text = "KL";
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(inputObject);
            field.ActivateInputField();
            yield return null;
            string before = manager.SelectedTrackId;
            Check(field.isFocused && KitchenMusicController.IsTextInputFocused(), "active text field owns the music shortcut keys");
            Check(!input.HandleTrackInput(true, false) && manager.SelectedTrackId == before, "typing in an input field cannot switch tracks");
            field.DeactivateInputField();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            Destroy(inputObject);
            yield return null;
            Check(input.HandleTrackInput(true, true) && manager.SelectedTrackId == "TEST-C", "simultaneous shortcuts select one latest target");
            game.menuOpen = false;
            int count = manager.PlayedOneShotCount;
            game.tablet.Open();
            input.ObserveOpenNow();
            input.ObserveOpenNow();
            Check(manager.PlayedOneShotCount == count + 1, "opening and refreshing the tablet use one dedicated open sound");
            yield return null;
            Check(game.tablet.IsOpen && game.tabletDesktop != null &&
                  game.tabletDesktop.page.gameObject.activeInHierarchy &&
                  !game.tabletView.Frame.gameObject.activeInHierarchy,
                "opening the tablet shows the hand-drawn desktop without the legacy frame");
            game.tablet.Close();
            input.ObserveOpenNow();
            yield return null;
            Check(!game.tablet.IsOpen && !game.tabletDesktop.page.gameObject.activeInHierarchy,
                "closing the tablet hides the hand-drawn desktop");
        }
    }
}
