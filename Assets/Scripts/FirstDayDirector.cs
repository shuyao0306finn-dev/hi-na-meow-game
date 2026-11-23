using System;

namespace MeowKitchen
{
    /// <summary>命名阶段当前要采集的字段；None 表示没有文本框。</summary>
    public enum FirstDayNameField
    {
        None = 0,
        Boss = 1,
        Shop = 2,
    }

    /// <summary>教程叠层当前应优先显示的事实；数值越小优先级越高。</summary>
    public enum FirstDayFocus
    {
        None = 0,
        Fire = 1,
        Burnt = 2,
        Cooked = 3,
        Practice = 4,
        Door = 5,
    }

    /// <summary>
    /// M4-T1/T2：首日开门前导演。只读模型事实推进阶段，不写库存、订单、评价或收款；
    /// 练习结束后的动态物件回收由游戏层显式调用模型 API，导演只发一次请求。
    ///
    /// 阶段：OpeningDialogue → NameEntry（老板名）→ OpeningDialogue（TXT-OPEN-03）
    ///       → NameEntry（店名）→ Move → Practice → ReadyToOpen。
    /// 练习：Batter → Bake → PlateFold → Recycle → Done，事实超前时直接跳到最远步。
    /// </summary>
    public sealed class FirstDayDirector
    {
        public const string DefaultBossName = "新老板";
        public const string DefaultShopName = ShopProfile.DefaultName;
        public const int NameMaxLength = 10;
        public const string ShopSuffix = "的蛋烘糕店";
        public const string SpeakerName = "王大锤";

        public const string Open01Text =
            "喵喵咪咪!!真是新老板！／鼻涕眼泪……自从上一任店长跑路，咱咪这店关了七七四十九天啊！盼星星盼月亮，大锤终于盼到了您来 TT。";
        public const string Open02Text =
            "太激动了，忘记做自我介绍力。先认识一下，我叫王大锤，是您的小助理。／老板，我们该怎么称呼您呢？";
        public const string Open03Text =
            "好嘞，{老板名}老板！大锤从今往后定当对您鞠躬尽瘁，辅佐您拿下喵喵镇第一蛋烘糕的牌头。／要想把招牌打响，那得先起一个好名字。给这家蛋烘糕店起什么名字好呢？";

        static readonly string[] Open01Bubbles = SplitBubbles(Open01Text);
        static readonly string[] Open02Bubbles = SplitBubbles(Open02Text);
        static readonly string[] Open03Bubbles = SplitBubbles(Open03Text);

        bool active;
        PreOpenStage stage = PreOpenStage.OpeningDialogue;
        int dialogueIndex;
        FirstDayNameField nameField;
        string bossName = DefaultBossName;
        string shopName = DefaultShopName;
        bool bossNameConfirmed;
        bool shopNameConfirmed;
        float movedDistance;
        float yawDeltaDegrees;
        PracticeStep step = PracticeStep.Batter;
        bool practiceClosed;
        bool practiceSkipped;
        bool skipConfirmOpen;
        bool practiceCleanupRequested;
        bool practiceCleanupApplied;
        bool foldedCakeSeenInPractice;
        bool practiceTrashBaselineSet;
        int practiceTrashBaseline;
        int rankPosition = 1;

        public bool Active { get { return active; } }
        public PreOpenStage Stage { get { return stage; } }
        public PracticeStep Step { get { return step; } }
        public FirstDayNameField NameField { get { return nameField; } }
        public string BossName { get { return bossName; } }
        public string ShopName { get { return shopName; } }
        public bool BossNameConfirmed { get { return bossNameConfirmed; } }
        public bool ShopNameConfirmed { get { return shopNameConfirmed; } }
        public bool NamesConfirmed { get { return bossNameConfirmed && shopNameConfirmed; } }
        public float MovedDistance { get { return movedDistance; } }
        public float YawDeltaDegrees { get { return yawDeltaDegrees; } }
        public bool MoveDone { get { return IntroduceAndFridgeContract.MoveDone(movedDistance, yawDeltaDegrees); } }
        public int DialogueIndex { get { return dialogueIndex; } }
        public bool PracticeClosed { get { return practiceClosed; } }
        public bool PracticeSkipped { get { return practiceSkipped; } }
        public bool SkipConfirmOpen { get { return skipConfirmOpen; } }
        public bool NeedsPracticeCleanup { get { return practiceCleanupRequested && !practiceCleanupApplied; } }
        public bool PracticeCleanupApplied { get { return practiceCleanupApplied; } }
        public bool ModalOpen { get { return active && (stage == PreOpenStage.OpeningDialogue || stage == PreOpenStage.NameEntry); } }
        public bool CanOpenDoor { get { return active && stage == PreOpenStage.ReadyToOpen && practiceClosed && practiceCleanupApplied; } }
        public int RankPosition { get { return rankPosition; } }

        public string CurrentDialogueId
        {
            get
            {
                if (dialogueIndex <= 1) return "TXT-OPEN-01";
                if (dialogueIndex <= 3) return "TXT-OPEN-02";
                return "TXT-OPEN-03";
            }
        }

        public string CurrentRawDialogue
        {
            get
            {
                string[] bubbles = dialogueIndex <= 1 ? Open01Bubbles : dialogueIndex <= 3 ? Open02Bubbles : Open03Bubbles;
                int local = dialogueIndex <= 1 ? dialogueIndex : dialogueIndex <= 3 ? dialogueIndex - 2 : dialogueIndex - 4;
                if (local < 0 || local >= bubbles.Length) return string.Empty;
                return bubbles[local];
            }
        }

        public string CurrentDialogue { get { return FormatText(CurrentRawDialogue); } }

        public int CurrentDialogueBubbleCount
        {
            get
            {
                if (dialogueIndex <= 1) return Open01Bubbles.Length;
                if (dialogueIndex <= 3) return Open02Bubbles.Length;
                return Open03Bubbles.Length;
            }
        }

        public int CurrentDialogueBubbleNumber
        {
            get
            {
                if (dialogueIndex <= 1) return dialogueIndex + 1;
                if (dialogueIndex <= 3) return dialogueIndex - 1;
                return dialogueIndex - 3;
            }
        }

        /// <summary>重开清场：名字、阶段、移动采样、练习事实与跳过确认全部归零。</summary>
        public void Reset()
        {
            active = false;
            stage = PreOpenStage.OpeningDialogue;
            dialogueIndex = 0;
            nameField = FirstDayNameField.None;
            bossName = DefaultBossName;
            shopName = DefaultShopName;
            bossNameConfirmed = false;
            shopNameConfirmed = false;
            movedDistance = 0f;
            yawDeltaDegrees = 0f;
            step = PracticeStep.Batter;
            practiceClosed = false;
            practiceSkipped = false;
            skipConfirmOpen = false;
            practiceCleanupRequested = false;
            practiceCleanupApplied = false;
            foldedCakeSeenInPractice = false;
            practiceTrashBaselineSet = false;
            practiceTrashBaseline = 0;
            rankPosition = 1;
        }

        /// <summary>正式确认选猫后开始首日教程；默认名先填入，但尚未确认。</summary>
        public void Begin()
        {
            Reset();
            active = true;
            stage = PreOpenStage.OpeningDialogue;
            dialogueIndex = 0;
        }

        /// <summary>空格/点击只续一个气泡；读完 TXT-OPEN-02/03 后显示对应输入框。</summary>
        public bool AdvanceDialogue()
        {
            if (!active || stage != PreOpenStage.OpeningDialogue) return false;

            if (dialogueIndex < 3)
            {
                dialogueIndex++;
                return true;
            }

            if (dialogueIndex == 3)
            {
                if (bossNameConfirmed) return false;
                stage = PreOpenStage.NameEntry;
                nameField = FirstDayNameField.Boss;
                return true;
            }

            if (dialogueIndex < 5)
            {
                dialogueIndex++;
                return true;
            }

            if (dialogueIndex == 5)
            {
                if (shopNameConfirmed) return false;
                stage = PreOpenStage.NameEntry;
                nameField = FirstDayNameField.Shop;
                return true;
            }
            return false;
        }

        public bool TryConfirmBossName(string raw, out string clean, out string reason)
        {
            if (bossNameConfirmed)
            {
                clean = bossName;
                reason = string.Empty;
                return true;
            }
            if (!active || stage != PreOpenStage.NameEntry || nameField != FirstDayNameField.Boss)
            {
                clean = string.Empty;
                reason = "现在不在老板名输入步骤。";
                return false;
            }
            if (!TryNormalizeBossName(raw, out clean, out reason)) return false;

            bossName = clean;
            bossNameConfirmed = true;
            nameField = FirstDayNameField.None;
            stage = PreOpenStage.OpeningDialogue;
            dialogueIndex = 4; // TXT-OPEN-03 的第一个气泡
            return true;
        }

        public bool TryConfirmShopName(string raw, out string clean, out string reason)
        {
            if (shopNameConfirmed)
            {
                clean = shopName;
                reason = string.Empty;
                return true;
            }
            if (!active || stage != PreOpenStage.NameEntry || nameField != FirstDayNameField.Shop)
            {
                clean = string.Empty;
                reason = "现在不在店名输入步骤。";
                return false;
            }
            if (!TryNormalizeShopName(raw, out clean, out reason)) return false;

            shopName = clean;
            shopNameConfirmed = true;
            nameField = FirstDayNameField.None;
            stage = PreOpenStage.Move;
            movedDistance = 0f;
            yawDeltaDegrees = 0f;
            return true;
        }

        /// <summary>
        /// 一次提交两个名字的合同入口。已确认的名字只写一次：再次调用即使传入不同文本也不会覆盖。
        /// 两项都合法且都已确认后进入 Move；任一失败时两项都不写。
        /// </summary>
        public bool TryConfirmNames(string bossRaw, string shopRaw, out string reason)
        {
            reason = string.Empty;
            if (!active)
            {
                reason = "首日教程尚未开始。";
                return false;
            }

            if (bossNameConfirmed && shopNameConfirmed)
            {
                stage = PreOpenStage.Move;
                nameField = FirstDayNameField.None;
                return true;
            }

            string cleanBoss = bossName;
            string cleanShop = shopName;
            string fieldReason;
            if (!bossNameConfirmed && !TryNormalizeBossName(bossRaw, out cleanBoss, out fieldReason))
            {
                reason = fieldReason;
                return false;
            }
            if (!shopNameConfirmed && !TryNormalizeShopName(shopRaw, out cleanShop, out fieldReason))
            {
                reason = fieldReason;
                return false;
            }

            if (!bossNameConfirmed)
            {
                bossName = cleanBoss;
                bossNameConfirmed = true;
            }
            if (!shopNameConfirmed)
            {
                shopName = cleanShop;
                shopNameConfirmed = true;
            }

            if (bossNameConfirmed && shopNameConfirmed)
            {
                stage = PreOpenStage.Move;
                nameField = FirstDayNameField.None;
                movedDistance = 0f;
                yawDeltaDegrees = 0f;
            }
            return true;
        }

        /// <summary>累计水平位移与绝对视角变化；达到 0.5m 且 15° 后进入练习。</summary>
        public bool ObserveMovement(float horizontalDistance, float yawDelta, bool allowAdvance = true, bool requireMovement = true)
        {
            if (!active || stage != PreOpenStage.Move) return false;
            if (!float.IsNaN(horizontalDistance) && !float.IsInfinity(horizontalDistance) && horizontalDistance > 0f)
                movedDistance += horizontalDistance;
            if (!float.IsNaN(yawDelta) && !float.IsInfinity(yawDelta) && yawDelta > 0f)
                yawDeltaDegrees += Math.Abs(yawDelta);

            if (!allowAdvance || (requireMovement && !MoveDone)) return false;
            stage = PreOpenStage.Practice;
            step = PracticeStep.Batter;
            practiceClosed = false;
            practiceCleanupRequested = false;
            practiceCleanupApplied = false;
            foldedCakeSeenInPractice = false;
            practiceTrashBaselineSet = false;
            practiceTrashBaseline = 0;
            skipConfirmOpen = false;
            return true;
        }

        /// <summary>练习阶段每帧从模型事实推进；只读模型，不写库存或订单。</summary>
        public void Tick(KitchenModel model)
        {
            if (!active || model == null || stage != PreOpenStage.Practice || practiceClosed) return;

            if (!practiceTrashBaselineSet)
            {
                practiceTrashBaseline = model.TrashedFoldedCakeCount;
                practiceTrashBaselineSet = true;
            }

            PracticeStep observed = ObservePracticeStep(model);
            if ((int)observed > (int)step) step = observed;

            if (step == PracticeStep.Recycle)
            {
                if (!foldedCakeSeenInPractice) foldedCakeSeenInPractice = true;
                if (model.TrashedFoldedCakeCount > practiceTrashBaseline)
                    ClosePractice(false);
            }
        }

        /// <summary>首次点击只进入二次确认；第二次点击才真正跳过并只结算一次。</summary>
        public bool RequestSkipPractice()
        {
            if (!active || stage != PreOpenStage.Practice || practiceClosed) return false;
            if (!skipConfirmOpen)
            {
                skipConfirmOpen = true;
                return false;
            }
            return ConfirmSkipPractice();
        }

        public bool ConfirmSkipPractice()
        {
            if (!active || stage != PreOpenStage.Practice || practiceClosed || !skipConfirmOpen) return false;
            ClosePractice(true);
            return true;
        }

        public bool CompletePractice()
        {
            if (!active || stage != PreOpenStage.Practice || step != PracticeStep.Recycle) return false;
            ClosePractice(false); return true;
        }

        public void MarkPracticeCleanupApplied()
        {
            if (!practiceCleanupRequested) return;
            practiceCleanupApplied = true;
            practiceCleanupRequested = false;
        }

        /// <summary>练习完成后必须由游戏层调用一次模型清理，再允许开门。</summary>
        public bool ConsumePracticeCleanupRequest()
        {
            if (!practiceCleanupRequested) return false;
            practiceCleanupRequested = false;
            return true;
        }

        public FirstDayFocus FocusOf(KitchenModel model)
        {
            if (!active || model == null) return FirstDayFocus.None;
            int pan = PanPhase(model);
            if (model.IsFire) return FirstDayFocus.Fire;
            if (pan == 3) return FirstDayFocus.Burnt;
            if (pan >= 2) return FirstDayFocus.Cooked;
            if (stage == PreOpenStage.Practice) return FirstDayFocus.Practice;
            if (stage == PreOpenStage.ReadyToOpen) return FirstDayFocus.Door;
            return FirstDayFocus.None;
        }

        /// <summary>进度只在练习阶段显示；回收步仍算 3/3。</summary>
        public string ProgressLabel
        {
            get
            {
                if (!active || stage != PreOpenStage.Practice || practiceClosed) return string.Empty;
                if (step == PracticeStep.Batter) return "1 / 3";
                if (step == PracticeStep.Bake) return "2 / 3";
                if (step == PracticeStep.PlateFold || step == PracticeStep.Recycle) return "3 / 3";
                return string.Empty;
            }
        }

        public string FormatText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string boss = string.IsNullOrEmpty(bossName) ? DefaultBossName : bossName;
            string shop = string.IsNullOrEmpty(shopName) ? DefaultShopName : shopName;
            return text
                .Replace("{老板名}", boss)
                .Replace("{店名}", shop)
                .Replace("{名次}", "第" + rankPosition + "名");
        }

        public static string[] SplitBubbles(string text)
        {
            if (string.IsNullOrEmpty(text)) return Array.Empty<string>();
            string[] raw = text.Split(new[] { '／' }, StringSplitOptions.None);
            for (int i = 0; i < raw.Length; i++) raw[i] = raw[i].Trim();
            return raw;
        }

        public static bool TryNormalizeBossName(string raw, out string clean, out string reason)
        {
            return TryNormalizeName(raw, "老板名", out clean, out reason);
        }

        public static bool TryNormalizeShopName(string raw, out string clean, out string reason)
        {
            string baseName;
            if (!TryNormalizeName(raw, "店名", out baseName, out reason))
            {
                clean = string.Empty;
                return false;
            }
            clean = baseName.EndsWith(ShopSuffix, StringComparison.Ordinal)
                ? baseName
                : baseName + ShopSuffix;
            return true;
        }

        static bool TryNormalizeName(string raw, string label, out string clean, out string reason)
        {
            clean = string.Empty;
            reason = string.Empty;
            string value;
            if (!NiniUI.Shared.NiniNameRules.TryValidate(raw, out value))
            { reason = label + "请输入1–10个可见字符，不含换行和控制字符。"; return false; }
            clean = value;
            return true;
        }

        void ClosePractice(bool skipped)
        {
            practiceClosed = true;
            practiceSkipped = skipped;
            skipConfirmOpen = false;
            step = PracticeStep.Done;
            stage = PreOpenStage.ReadyToOpen;
            practiceCleanupRequested = true;
            practiceCleanupApplied = false;
        }

        static PracticeStep ObservePracticeStep(KitchenModel model)
        {
            if (HasFoldedPotatoOnPlate(model)) return PracticeStep.Recycle;
            if (PanPhase(model) >= 2) return PracticeStep.PlateFold;
            if (HasKind(model, Kind.Batter)) return PracticeStep.Bake;
            return PracticeStep.Batter;
        }

        static bool HasFoldedPotatoOnPlate(KitchenModel model)
        {
            if (model == null) return false;
            if (model.onFloor != null)
                foreach(var plate in model.onFloor)
                    if(plate!=null && plate.kind==Kind.Plate && plate.cakes.Exists(c=>c!=null && c.kind==Kind.FoldedCake && !c.burnt && c.contents.Contains(Ingredient.Potato)))return true;
            if (model.slots != null)
            {
                foreach (var pair in model.slots)
                {
                    Item plate = pair.Value;
                    if (plate == null || plate.kind != Kind.Plate) continue;
                    for (int i = 0; i < plate.cakes.Count; i++)
                    {
                        Item cake = plate.cakes[i];
                        if (cake != null && cake.kind == Kind.FoldedCake && !cake.burnt && cake.contents.Contains(Ingredient.Potato))
                            return true;
                    }
                }
            }
            if (model.held != null && model.held.kind == Kind.Plate)
            {
                for (int i = 0; i < model.held.cakes.Count; i++)
                {
                    Item cake = model.held.cakes[i];
                    if (cake != null && cake.kind == Kind.FoldedCake && !cake.burnt && cake.contents.Contains(Ingredient.Potato))
                        return true;
                }
            }
            return false;
        }

        static bool HasKind(KitchenModel model, Kind kind)
        {
            if (model.held != null && model.held.kind == kind) return true;
            if (model.slots != null)
                foreach (var pair in model.slots)
                    if (pair.Value != null && pair.Value.kind == kind) return true;
            if (model.onFloor != null)
                for (int i = 0; i < model.onFloor.Count; i++)
                    if (model.onFloor[i] != null && model.onFloor[i].kind == kind) return true;
            return false;
        }

        static int PanPhase(KitchenModel model)
        {
            if (model == null) return -1;
            int a = model.PanPhase(Spot.Pan);
            int b = model.PanPhase(Spot.Pan2);
            return a > b ? a : b;
        }
    }

    /// <summary>
    /// T1/T2 输入矩阵的纯判据，供运行时与检查脚本共用。
    /// 模态（开场/命名）只吃空格续气泡和文本；练习中空格不推进，F/E 照常。
    /// </summary>
    public static class FirstDayInputRules
    {
        public static bool IsModal(PreOpenStage stage)
        {
            return stage == PreOpenStage.OpeningDialogue || stage == PreOpenStage.NameEntry;
        }

        public static bool SpaceAdvancesDialogue(PreOpenStage stage, bool nameFieldFocused)
        {
            return stage == PreOpenStage.OpeningDialogue && !nameFieldFocused;
        }

        public static bool SceneActionAllowed(PreOpenStage stage, bool nameFieldFocused)
        {
            if (nameFieldFocused || IsModal(stage)) return false;
            return stage == PreOpenStage.Move || stage == PreOpenStage.Practice || stage == PreOpenStage.ReadyToOpen;
        }

        public static bool CanSubmitName(bool nameFieldFocused, string compositionString)
        {
            return nameFieldFocused && string.IsNullOrEmpty(compositionString);
        }
    }
}