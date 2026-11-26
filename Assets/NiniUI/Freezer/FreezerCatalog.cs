using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace NiniUI.Freezer
{
    [Serializable] public sealed class FreezerFood
    {
        public string id, displayName;
        [TextArea] public string description;
        public Sprite icon;
        public int sortOrder;
        [Min(1)] public int capacity = 10;
        public bool requiresEmptyBowl;
        public string unlockKey;
    }
    [CreateAssetMenu(menuName = "妮妮UI/冷冻柜食材配置")]
    public sealed class FreezerCatalog : ScriptableObject
    {
        public List<FreezerFood> foods = new List<FreezerFood>();
        public FreezerFood Find(string id) => foods.Find(f => f.id == id);
        public void Validate()
        {
            var ids = new HashSet<string>();
            foreach (var food in foods)
                if (string.IsNullOrWhiteSpace(food.id) || !ids.Add(food.id) || food.capacity < 1)
                    throw new ArgumentException("Invalid freezer food: " + food.id);
        }
    }
    public enum FreezerHandKind { EmptyHands, EmptyBowl, Ingredient, OtherObject }
    [Serializable] public sealed class FreezerHand
    {
        public FreezerHandKind kind;
        public string itemId, batchId;
        public bool inBowl, processed, used;
        public int units = 1;
        public FreezerHand Clone() => (FreezerHand)MemberwiseClone();
    }
    [Serializable] public sealed class FreezerStock
    {
        public string itemId;
        public int amount, reservedSlots;
        public bool unlocked;
        public FreezerStock Clone() => (FreezerStock)MemberwiseClone();
    }
    [Serializable] public sealed class FreezerSnapshot
    {
        public long revision;
        public FreezerStock[] stocks = Array.Empty<FreezerStock>();
        public FreezerHand hand = new FreezerHand();
        public FreezerStock Find(string id) => Array.Find(stocks, s => s.itemId == id);
        public FreezerSnapshot Clone() => new FreezerSnapshot { revision = revision, hand = hand.Clone(), stocks = Array.ConvertAll(stocks, s => s.Clone()) };
    }
    public enum FreezerAction { Take, Put }
    public sealed class FreezerRequest
    {
        public string RequestId { get; }
        public string SessionId { get; }
        public string ItemId { get; }
        public long ExpectedRevision { get; }
        public FreezerAction Action { get; }
        public int Quantity => 1;
        public FreezerRequest(string session, string item, long revision, FreezerAction action)
        { RequestId = Guid.NewGuid().ToString("N"); SessionId = session; ItemId = item; ExpectedRevision = revision; Action = action; }
    }
    [Serializable] public class FreezerRequestEvent : UnityEvent<FreezerRequest> { }
    [Serializable] public class FreezerBoolEvent : UnityEvent<bool> { }
    public static class FreezerPolicy
    {
        public const string OutOfStock = "缺货啦，去平板订货喵！";
        public const string Full = "已经装得满满当当啦！";
        public const string NeedBowl = "先拿一个空小碗来喵！";
        public const string NeedHands = "先腾出双爪，再来拿喵！";
        public static string TakeError(FreezerFood food, FreezerStock stock, FreezerHand hand)
        {
            if (stock == null || !stock.unlocked) return "配菜暂未解锁，去【上新】看看喵！";
            if (stock.amount <= 0) return OutOfStock;
            if (food.requiresEmptyBowl && hand.kind != FreezerHandKind.EmptyBowl) return NeedBowl;
            if (!food.requiresEmptyBowl && hand.kind != FreezerHandKind.EmptyHands) return NeedHands;
            return "";
        }
        public static string PutError(FreezerFood food, FreezerStock stock, FreezerHand hand)
        {
            if (stock == null || !stock.unlocked) return "配菜暂未解锁，去【上新】看看喵！";
            if (hand.kind != FreezerHandKind.Ingredient || hand.itemId != food.id) return "请先拿好对应的原料喵！";
            if (hand.units != 1) return "每次只能放回 1 份原料喵！";
            if (hand.processed || hand.used || hand.inBowl != food.requiresEmptyBowl) return "只能放回未加工、未使用的同种原料喵！";
            if (stock.amount + stock.reservedSlots >= food.capacity) return Full;
            return "";
        }
    }
}
