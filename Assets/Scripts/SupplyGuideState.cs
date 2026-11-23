using System;
using System.Collections.Generic;

namespace MeowKitchen
{
    /// <summary>T3：第二单供给教学的六个线性步骤；只读订单、解锁、库存、箱子和平板状态。</summary>
    public enum SupplyGuideStep
    {
        None = 0,
        OpenUnlocks = 1,
        ConfirmUnlocks = 2,
        OrderSupply = 3,
        CloseTablet = 4,
        ReceiveBox = 5,
        Ready = 6,
    }

    /// <summary>
    /// 第二单供给导演：只回答“现在该看哪一条 TXT-SUP”，不执行解锁、下单或收箱。
    /// 已足料时返回 Ready，不显示供给卡；箱子优先于再次采购。
    /// </summary>
    public sealed class SupplyGuideState
    {
        public const string Sup01Text =
            "老板老板!! 这单要多几样新配菜了喵！／先打开平板，点「上新」，大锤教您几种新口味。";
        public const string Sup03Text =
            "火腿、肉松、草莓酱、奶油和巧克力碎，今天这五样大锤都免费教您喵。";
        public const string Sup04Text =
            "会做了也得有原料喵。打开平板的「订货」。／看这儿，点加号或减号选数量，这几样可以先各来一包。看好总价，再点「确认下单」。";
        public const string Sup05Text =
            "货箱到补货处啦。关上平板，跟着箭头过去，对准箱子按 F 就能收货。";
        public const string Sup06Text =
            "箱子在这儿喵！对准它按 F，咱把新食材迎进仓库。";

        static readonly Ingredient[] FiveUnlocks = {
            Ingredient.Ham, Ingredient.Floss, Ingredient.Strawberry, Ingredient.Chocolate, Ingredient.Cream,
        };

        public SupplyGuideStep Step { get; private set; }
        public bool Active { get { return Step != SupplyGuideStep.None && Step != SupplyGuideStep.Ready; } }

        public string Id
        {
            get
            {
                switch (Step)
                {
                    case SupplyGuideStep.OpenUnlocks: return "TXT-SUP-01";
                    case SupplyGuideStep.ConfirmUnlocks: return "TXT-SUP-03";
                    case SupplyGuideStep.OrderSupply: return "TXT-SUP-04";
                    case SupplyGuideStep.CloseTablet: return "TXT-SUP-05";
                    case SupplyGuideStep.ReceiveBox: return "TXT-SUP-06";
                    default: return string.Empty;
                }
            }
        }

        public string Text
        {
            get
            {
                switch (Step)
                {
                    case SupplyGuideStep.OpenUnlocks: return Sup01Text;
                    case SupplyGuideStep.ConfirmUnlocks: return Sup03Text;
                    case SupplyGuideStep.OrderSupply: return Sup04Text;
                    case SupplyGuideStep.CloseTablet: return Sup05Text;
                    case SupplyGuideStep.ReceiveBox: return Sup06Text;
                    default: return string.Empty;
                }
            }
        }

        public TutorialCardInfo Card { get { return TutorialPresentationCatalog.Find(Id); } }

        public void Tick(KitchenModel model, TabletState tablet)
        {
            Step = Evaluate(model, tablet);
        }

        public void Reset() { Step = SupplyGuideStep.None; }

        public static SupplyGuideStep Evaluate(KitchenModel model, TabletState tablet)
        {
            if (model == null || model.commerce == null || model.book == null)
                return SupplyGuideStep.None;
            if (model.book.index != 1 || model.served || model.book.Done)
                return SupplyGuideStep.None;

            bool tabletOpen = tablet != null && tablet.IsOpen;
            TabletApp current = tablet == null ? TabletApp.Desktop : tablet.Current;

            if (!AllFiveUnlocked(model))
            {
                return tabletOpen && current == TabletApp.Unlocks
                    ? SupplyGuideStep.ConfirmUnlocks
                    : SupplyGuideStep.OpenUnlocks;
            }

            if (model.commerce.BoxWaiting)
            {
                return tabletOpen ? SupplyGuideStep.CloseTablet : SupplyGuideStep.ReceiveBox;
            }

            if (NeedsSupply(model))
                return SupplyGuideStep.OrderSupply;

            return SupplyGuideStep.Ready;
        }

        public static bool AllFiveUnlocked(KitchenModel model)
        {
            if (model == null || model.commerce == null) return false;
            for (int i = 0; i < FiveUnlocks.Length; i++)
                if (!model.commerce.Unlocked(FiveUnlocks[i])) return false;
            return true;
        }

        public static bool NeedsSupply(KitchenModel model)
        {
            if (model == null || model.commerce == null || model.Order == null) return false;
            OrderDef order = model.Order;
            if (order.cakes == null) return false;

            var need = new Dictionary<Ingredient, int>();
            for (int i = 0; i < order.cakes.Length; i++)
            {
                Ingredient[] cake = order.cakes[i];
                if (cake == null) continue;
                for (int k = 0; k < cake.Length; k++)
                {
                    int n;
                    need.TryGetValue(cake[k], out n);
                    need[cake[k]] = n + 1;
                }
            }

            foreach (KeyValuePair<Ingredient, int> pair in need)
            {
                if (!model.commerce.Unlocked(pair.Key)) return true;
                if (model.commerce.StockOfIngredient(pair.Key) < pair.Value) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// T3/T4：营业中教程的唯一显示快照。供给步骤优先于 TUT-07/08/09；
    /// 只把当前 ID 与文本交给 TutorialBubbleState，不写已播集合，也不点任何按钮。
    /// </summary>
    public sealed class BusinessTutorialState
    {
        public readonly SupplyGuideState supply = new SupplyGuideState();
        public readonly TutorialBubbleState bubbles = new TutorialBubbleState();

        public bool Active { get; private set; }
        public TutorialCardInfo Card { get; private set; }
        public string CurrentText { get { return bubbles.CurrentText; } }
        public string SourceId { get { return bubbles.SourceId; } }

        public void Reset()
        {
            Active = false;
            Card = null;
            supply.Reset();
            bubbles.Clear();
        }

        /// <summary>每帧只读采样；火情时让场景/HUD接管，供给卡不得盖过安全提示。</summary>
        public void Tick(KitchenGame game)
        {
            if (game == null || !game.formalWorld || game.model == null
                || game.CurrentDayPhase != DayPhase.Playing || game.Paused || game.model.IsFire)
            {
                ClearDisplay();
                return;
            }

            supply.Tick(game.model, game.tablet);
            string id = string.Empty;
            string text = string.Empty;
            if (supply.Active)
            {
                id = supply.Id;
                text = supply.Text;
            }
            else if (game.DisplayedTutorial != null)
            {
                id = game.DisplayedTutorial.id;
                text = game.DisplayedTutorial.text;
            }

            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(text))
            {
                ClearDisplay();
                return;
            }

            bubbles.Set(id, text);
            Card = TutorialPresentationCatalog.Find(id);
            Active = true;
        }

        public bool AdvanceBubble()
        {
            return Active && bubbles.Advance();
        }

        void ClearDisplay()
        {
            Active = false;
            Card = null;
            bubbles.Clear();
        }
    }
}