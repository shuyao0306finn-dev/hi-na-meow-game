using System;
using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// Read-only gameplay observer for kitchen sound effects. It records model facts
    /// before and after real operations, but never writes progress, money, inventory,
    /// orders, transform state or the shift clock.
    /// </summary>
    public sealed class KitchenAudioGameplayObserver
    {
        sealed class ItemSignature : IEquatable<ItemSignature>
        {
            public Kind kind;
            public int stock;
            public int contents;
            public int cakes;
            public bool coldRaw;
            public bool sharedBowl;
            public float progress;
            public string task;

            public static ItemSignature Capture(Item item)
            {
                if (item == null) return null;
                return new ItemSignature
                {
                    kind = item.kind,
                    stock = item.stock,
                    contents = item.contents != null ? item.contents.Count : 0,
                    cakes = item.cakes != null ? item.cakes.Count : 0,
                    coldRaw = item.coldRaw,
                    sharedBowl = item.sharedBowl,
                    progress = item.progress,
                    task = item.task ?? string.Empty
                };
            }

            public bool Equals(ItemSignature other)
            {
                return other != null && kind == other.kind && stock == other.stock &&
                       contents == other.contents && cakes == other.cakes &&
                       coldRaw == other.coldRaw && sharedBowl == other.sharedBowl &&
                       Mathf.Approximately(progress, other.progress) &&
                       string.Equals(task, other.task, StringComparison.Ordinal);
            }

            public override bool Equals(object obj) { return Equals(obj as ItemSignature); }
            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (int)kind;
                    hash = hash * 397 ^ stock;
                    hash = hash * 397 ^ contents;
                    hash = hash * 397 ^ cakes;
                    hash = hash * 397 ^ coldRaw.GetHashCode();
                    hash = hash * 397 ^ progress.GetHashCode();
                    return hash;
                }
            }
        }

        sealed class Snapshot
        {
            public string runId = string.Empty;
            public string orderId = string.Empty;
            public int dayIndex;
            public bool dayOpen;
            public bool waitingForCustomer;
            public bool served;
            public bool settled;
            public bool washRunning;
            public int pendingDelivered;
            public int balance;
            public int moneyOnTable;
            public int orderIndex;
            public long receipts;
            public int reviewCount;
            public int flourStock;
            public Item held;
            public ItemSignature heldSignature;
            public MagicFridgePhase fridgePhase;
            public readonly Dictionary<Spot, Item> slots = new Dictionary<Spot, Item>();
            public readonly HashSet<Item> floor = new HashSet<Item>();
            public readonly Dictionary<Item, Vector3> floorPositions = new Dictionary<Item, Vector3>();
            public readonly Dictionary<Ingredient, int> cold = new Dictionary<Ingredient, int>();
            public readonly Dictionary<Ingredient, int> shelf = new Dictionary<Ingredient, int>();
            public Item pan1;
            public Item pan2;
            public int pan1Phase;
            public int pan2Phase;

            public static Snapshot Capture(KitchenGame game)
            {
                var snap = new Snapshot();
                KitchenModel model = game != null ? game.model : null;
                if (model == null) return snap;

                snap.runId = !string.IsNullOrEmpty(model.reviews.RoundId) ? model.reviews.RoundId :
                    model.commerce != null ? model.commerce.RoundId : string.Empty;
                snap.orderId = model.Order != null ? model.Order.id : string.Empty;
                snap.dayIndex = model.dayRuntime.dayIndex;
                snap.dayOpen = model.DayOpen;
                snap.waitingForCustomer = model.WaitingForCustomer;
                snap.served = model.served;
                snap.settled = model.settled;
                snap.washRunning = model.wash.Running;
                snap.pendingDelivered = model.PendingDeliveredPlateCount;
                snap.balance = model.balance;
                snap.moneyOnTable = model.moneyOnTable;
                snap.orderIndex = model.book != null ? model.book.index : 0;
                snap.receipts = model.TodayReceipts;
                snap.reviewCount = model.reviews != null ? model.reviews.Count : 0;
                snap.flourStock = model.flourStock;
                snap.held = model.held;
                snap.heldSignature = ItemSignature.Capture(model.held);
                snap.fridgePhase = model.magicFridge.phase;

                foreach (KeyValuePair<Spot, Item> pair in model.slots)
                    snap.slots[pair.Key] = pair.Value;
                foreach (Item item in model.onFloor)
                {
                    if (item == null) continue;
                    snap.floor.Add(item);
                    snap.floorPositions[item] = game.AudioPositionForItem(item);
                }

                foreach (Ingredient id in Enum.GetValues(typeof(Ingredient)))
                {
                    snap.cold[id] = model.ColdStockOf(id);
                    int stock;
                    if (model.shelfStock.TryGetValue(id, out stock)) snap.shelf[id] = stock;
                }

                snap.pan1 = model.CakeInPan(Spot.Pan);
                snap.pan2 = model.CakeInPan(Spot.Pan2);
                snap.pan1Phase = model.PanPhase(Spot.Pan);
                snap.pan2Phase = model.PanPhase(Spot.Pan2);
                return snap;
            }
        }

        sealed class PanTrack
        {
            public Item cake;
            public int phase = -1;
        }

        sealed class WorkLoop
        {
            public string sfxId;
            public string sourceId;
            public string instanceId;
        }

        readonly Dictionary<Item, string> itemIds = new Dictionary<Item, string>();
        readonly PanTrack[] panTracks = { new PanTrack(), new PanTrack() };
        Snapshot previous;
        WorkLoop work;
        int nextItemId;
        int eventSequence;
        int orderOpenCount;

        public bool HasSnapshot { get { return previous != null; } }

        public string InstanceId(Item item)
        {
            if (item == null) return string.Empty;
            string id;
            if (!itemIds.TryGetValue(item, out id))
            {
                id = "item-" + (++nextItemId);
                itemIds[item] = id;
            }
            return id;
        }

        public bool Observe(KitchenGame game, KitchenAudioManager manager, bool allowOneShots = true)
        {
            if (game == null || game.model == null || manager == null) return false;

            Snapshot now = Snapshot.Capture(game);
            if (previous == null)
            {
                previous = now;
                ReconcilePans(game, manager, false, now);
                return false;
            }

            bool sceneChanged = !string.Equals(previous.runId, now.runId, StringComparison.Ordinal) ||
                                previous.dayIndex != now.dayIndex;
            if (sceneChanged)
            {
                manager.ClearSceneSounds(now.runId);
                ClearTrackedObjects();
                previous = now;
                ReconcilePans(game, manager, false, now);
                return false;
            }

            bool dispatched = false;
            if (allowOneShots)
            {
                if (ObserveCash(game, manager, now)) dispatched = true;
                if (ObserveMailNotify(game, manager, now)) dispatched = true;
                if (ObserveCustomerOrder(game, manager, now)) dispatched = true;
                if (ObserveHand(game, manager, now)) dispatched = true;
            }
            ReconcilePans(game, manager, allowOneShots, now);
            previous = now;
            return dispatched;
        }

        public void Reset(KitchenAudioManager manager, string runId)
        {
            if (manager != null) manager.ClearSceneSounds(runId ?? string.Empty);
            ClearTrackedObjects();
            previous = null;
        }

        public bool StartOrUpdateWork(KitchenAudioManager manager, string sfxId, string sourceId,
            string instanceId, Vector3 position, float remainingSeconds)
        {
            if (manager == null || string.IsNullOrEmpty(sfxId) || string.IsNullOrEmpty(sourceId) ||
                string.IsNullOrEmpty(instanceId))
            {
                StopWork(manager, "invalid-work");
                return false;
            }

            if (work == null || !string.Equals(work.sfxId, sfxId, StringComparison.Ordinal) ||
                !string.Equals(work.sourceId, sourceId, StringComparison.Ordinal) ||
                !string.Equals(work.instanceId, instanceId, StringComparison.Ordinal))
            {
                StopWork(manager, "work-target-changed");
                work = new WorkLoop { sfxId = sfxId, sourceId = sourceId, instanceId = instanceId };
            }

            manager.StartLoop(sfxId, sourceId, instanceId, position, Mathf.Max(0.01f, remainingSeconds));
            return true;
        }

        public void StopWork(KitchenAudioManager manager, string reason)
        {
            if (manager != null && work != null)
                manager.StopLoop(work.sourceId, work.instanceId, reason);
            work = null;
        }

        void ClearTrackedObjects()
        {
            itemIds.Clear();
            nextItemId = 0;
            for (int i = 0; i < panTracks.Length; i++)
            {
                panTracks[i].cake = null;
                panTracks[i].phase = -1;
            }
            work = null;
            eventSequence = 0;
            orderOpenCount = 0;
        }

        bool ObserveCash(KitchenGame game, KitchenAudioManager manager, Snapshot now)
        {
            // The new business flow can collect cash and charge the daily fee in
            // one mutation. Receipt growth identifies collection even when the net
            // cash balance stays unchanged or decreases after the fee.
            if ((now.receipts <= previous.receipts && now.balance <= previous.balance) || now.moneyOnTable >= previous.moneyOnTable) return false;
            string eventId = "cash:" + now.runId + ":" + now.receipts + ":" + now.balance;
            return Dispatch(manager, KitchenSfxIds.CashCollect, "cash-collect", eventId,
                game.AudioPositionFor(Spot.Delivery));
        }

        bool ObserveCustomerOrder(KitchenGame game, KitchenAudioManager manager, Snapshot now)
        {
            if (string.IsNullOrEmpty(now.orderId)) return false;
            if (now.waitingForCustomer) return false;
            bool opened = !previous.dayOpen && now.dayOpen;
            bool greeted = previous.settled && !now.settled && !now.served;
            bool arrived = previous.waitingForCustomer && !now.waitingForCustomer && now.dayOpen && !now.served && !now.settled;
            if (!opened && !greeted && !arrived) return false;
            orderOpenCount++;
            string eventId = "order:" + now.runId + ":" + now.dayIndex + ":" + now.orderId + ":" + orderOpenCount;
            return Dispatch(manager, KitchenSfxIds.CustomerOrder, "customer-order", eventId,
                game.AudioPositionFor(Spot.Delivery));
        }

        bool ObserveMailNotify(KitchenGame game, KitchenAudioManager manager, Snapshot now)
        {
            if (now.reviewCount <= previous.reviewCount) return false;
            string latest = game.model.reviews.Latest != null ? game.model.reviews.Latest.reviewId : now.reviewCount.ToString();
            string eventId = "mail-review:" + now.runId + ":" + now.dayIndex + ":" + latest;
            return Dispatch(manager, KitchenSfxIds.MailNotify, "mail-notify", eventId, Vector3.zero);
        }

        bool ObserveHand(KitchenGame game, KitchenAudioManager manager, Snapshot now)
        {
            Item beforeItem = previous.held;
            Item afterItem = now.held;
            bool pickup = false;
            bool putdown = false;

            if (beforeItem == null && afterItem != null)
            {
                pickup = true;
            }
            else if (beforeItem != null && afterItem == null)
            {
                bool delivered = (!previous.served && now.served) ||
                                 now.pendingDelivered > previous.pendingDelivered;
                if (!delivered && HasDestination(beforeItem, now)) putdown = true;
            }
            else if (beforeItem != null && ReferenceEquals(beforeItem, afterItem) &&
                     previous.heldSignature != null && !previous.heldSignature.Equals(now.heldSignature))
            {
                if (SourceStockDecreased(now) || now.held.sharedBowl && SourceSlotRemoved(now)) pickup = true;
                else if (DestinationGained(now)) putdown = true;
            }
            else if (beforeItem != null && afterItem != null && !ReferenceEquals(beforeItem, afterItem))
            {
                // The magic fridge replaces an empty bowl with the new jam, and other
                // pickup paths may replace a temporary hand object with a produced item.
                bool fridgeProduced = previous.fridgePhase == MagicFridgePhase.Done &&
                                      now.fridgePhase == MagicFridgePhase.Idle;
                if (fridgeProduced || SourceStockDecreased(now) || CameFromPreviousSource(afterItem, now))
                    pickup = true;
            }

            if (!pickup && !putdown) return false;

            string family = pickup ? "pickup" : "putdown";
            string eventId = family + ":" + now.runId + ":" + (++eventSequence);
            Vector3 position = HandEventPosition(game, now, pickup);
            return Dispatch(manager, pickup ? KitchenSfxIds.Pickup : KitchenSfxIds.Putdown,
                pickup ? "hand-pickup" : "hand-putdown", eventId, position);
        }

        Vector3 HandEventPosition(KitchenGame game, Snapshot now, bool pickup)
        {
            if (pickup && previous.fridgePhase == MagicFridgePhase.Done && now.fridgePhase == MagicFridgePhase.Idle)
                return game.AudioPositionFor(Spot.StrawberryShelf);
            if (!pickup && previous.fridgePhase == MagicFridgePhase.Idle && now.fridgePhase == MagicFridgePhase.Loaded)
                return game.AudioPositionFor(Spot.StrawberryShelf);
            if (!pickup)
            {
                if (previous.pan1 == null && now.pan1 != null) return game.AudioPositionFor(Spot.Pan);
                if (previous.pan2 == null && now.pan2 != null) return game.AudioPositionFor(Spot.Pan2);
            }
            if (pickup)
            {
                if (previous.pan1 != null && now.pan1 == null) return game.AudioPositionFor(Spot.Pan);
                if (previous.pan2 != null && now.pan2 == null) return game.AudioPositionFor(Spot.Pan2);
                if (previous.washRunning && !now.washRunning) return game.AudioPositionFor(Spot.DishSink);
            }

            foreach (KeyValuePair<Spot, Item> pair in now.slots)
            {
                Item before;
                previous.slots.TryGetValue(pair.Key, out before);
                if (pair.Value != null && (before == null || !ReferenceEquals(before, pair.Value)))
                    return game.AudioPositionFor(pair.Key);
                if (pickup && before != null && pair.Value == null)
                    return game.AudioPositionFor(pair.Key);
            }

            bool coldDecreased = false;
            bool coldIncreased = false;
            foreach (Ingredient id in Enum.GetValues(typeof(Ingredient)))
            {
                int beforeCold, afterCold;
                previous.cold.TryGetValue(id, out beforeCold);
                now.cold.TryGetValue(id, out afterCold);
                if (afterCold < beforeCold) coldDecreased = true;
                if (afterCold > beforeCold) coldIncreased = true;
            }
            if ((pickup && coldDecreased) || (!pickup && coldIncreased))
                return game.AudioPositionFor(Spot.HamShelf);
            if (pickup && now.flourStock < previous.flourStock) return game.AudioPositionFor(Spot.Flour);
            return game.AudioFallbackPosition();
        }

        bool SourceSlotRemoved(Snapshot now)
        {
            foreach (KeyValuePair<Spot, Item> pair in previous.slots)
            {
                if (pair.Value == null) continue;
                Item current;
                now.slots.TryGetValue(pair.Key, out current);
                if (current == null) return true;
            }
            return false;
        }

        bool CameFromPreviousSource(Item item, Snapshot now)
        {
            if (item == null) return false;
            foreach (KeyValuePair<Spot, Item> pair in previous.slots)
            {
                if (!ReferenceEquals(pair.Value, item)) continue;
                Item current;
                now.slots.TryGetValue(pair.Key, out current);
                if (!ReferenceEquals(current, item)) return true;
            }
            if (previous.floor.Contains(item) && !now.floor.Contains(item)) return true;
            if (previous.pan1 != null && !ReferenceEquals(previous.pan1, now.pan1) && ReferenceEquals(item, previous.pan1))
                return true;
            if (previous.pan2 != null && !ReferenceEquals(previous.pan2, now.pan2) && ReferenceEquals(item, previous.pan2))
                return true;
            return false;
        }

        bool SourceStockDecreased(Snapshot now)
        {
            if (now.flourStock < previous.flourStock) return true;
            foreach (Ingredient id in Enum.GetValues(typeof(Ingredient)))
            {
                int beforeCold, afterCold, beforeShelf, afterShelf;
                previous.cold.TryGetValue(id, out beforeCold);
                now.cold.TryGetValue(id, out afterCold);
                previous.shelf.TryGetValue(id, out beforeShelf);
                now.shelf.TryGetValue(id, out afterShelf);
                if (afterCold < beforeCold || afterShelf < beforeShelf) return true;
            }
            return false;
        }

        bool DestinationGained(Snapshot now)
        {
            foreach (KeyValuePair<Spot, Item> pair in now.slots)
            {
                Item before;
                previous.slots.TryGetValue(pair.Key, out before);
                if (pair.Value != null && (before == null || !ReferenceEquals(before, pair.Value))) return true;
            }
            if (previous.pan1 == null && now.pan1 != null) return true;
            if (previous.pan2 == null && now.pan2 != null) return true;
            foreach (Ingredient id in Enum.GetValues(typeof(Ingredient)))
            {
                int beforeCold, afterCold;
                previous.cold.TryGetValue(id, out beforeCold);
                now.cold.TryGetValue(id, out afterCold);
                if (afterCold > beforeCold) return true;
            }
            return previous.fridgePhase == MagicFridgePhase.Idle && now.fridgePhase == MagicFridgePhase.Loaded;
        }

        bool HasDestination(Item item, Snapshot now)
        {
            foreach (KeyValuePair<Spot, Item> pair in now.slots)
                if (ReferenceEquals(pair.Value, item)) return true;
            foreach (Item floorItem in now.floor)
                if (ReferenceEquals(floorItem, item)) return true;
            foreach (Ingredient id in Enum.GetValues(typeof(Ingredient)))
            {
                int beforeCold, afterCold;
                previous.cold.TryGetValue(id, out beforeCold);
                now.cold.TryGetValue(id, out afterCold);
                if (afterCold > beforeCold) return true;
            }
            return previous.fridgePhase == MagicFridgePhase.Idle && now.fridgePhase == MagicFridgePhase.Loaded;
        }

        void ReconcilePans(KitchenGame game, KitchenAudioManager manager, bool allowStateEvents, Snapshot now)
        {
            ReconcilePan(game, manager, Spot.Pan, 0, now.pan1, now.pan1Phase, allowStateEvents, now);
            ReconcilePan(game, manager, Spot.Pan2, 1, now.pan2, now.pan2Phase, allowStateEvents, now);
        }

        void ReconcilePan(KitchenGame game, KitchenAudioManager manager, Spot spot, int index, Item cake,
            int phase, bool allowStateEvents, Snapshot now)
        {
            if (cake == null)
            {
                PanTrack emptyTrack = panTracks[index];
                if (emptyTrack.cake != null)
                {
                    StopPanLoops(manager, index, emptyTrack.cake, "cake-removed");
                    emptyTrack.cake = null;
                    emptyTrack.phase = -1;
                }
                return;
            }

            PanTrack track = panTracks[index];
            string instance = "cake:" + InstanceId(cake);
            string sizzleSource = "pan-sizzle:" + index;
            string fireSource = "pan-fire:" + index;

            if (!ReferenceEquals(track.cake, cake))
            {
                if (track.cake != null) StopPanLoops(manager, index, track.cake, "cake-replaced");
                track.cake = cake;
                track.phase = phase;
            }
            else if (allowStateEvents && phase > track.phase)
            {
                if (phase >= 1 && phase <= 3)
                {
                    string stateEvent = "pan-state:" + now.runId + ":" + index + ":" + InstanceId(cake) + ":" + phase;
                    Dispatch(manager, KitchenSfxIds.PanState, "pan-state:" + index, stateEvent,
                        game.AudioPositionFor(spot));
                }
                track.phase = phase;
            }
            else if (phase > track.phase)
            {
                track.phase = phase;
            }

            Vector3 position = game.AudioPositionFor(spot);
            if (phase >= 4)
            {
                manager.StopLoop(sizzleSource, instance, "fire");
                manager.StartLoop(KitchenSfxIds.PanFire, fireSource, instance, position);
            }
            else
            {
                manager.StopLoop(fireSource, instance, "fire-ended");
                manager.StartLoop(KitchenSfxIds.PanSizzle, sizzleSource, instance, position);
            }
        }

        void StopPanLoops(KitchenAudioManager manager, int index, Item cake, string reason)
        {
            string instance = "cake:" + InstanceId(cake);
            manager.StopLoop("pan-sizzle:" + index, instance, reason);
            manager.StopLoop("pan-fire:" + index, instance, reason);
        }

        static bool Dispatch(KitchenAudioManager manager, string sfxId, string sourceId, string eventId, Vector3 position)
        {
            // A missing formal clip still counts as the event being handled so the
            // caller never replaces it with a generated placeholder tone.
            manager.PlayOneShot(sfxId, sourceId, eventId, position);
            return true;
        }
    }
}
