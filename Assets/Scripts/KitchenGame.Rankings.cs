using System;
using System.Collections.Generic;
using System.Linq;
using NiniUI.RankingsPullTabs;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        internal RankingsKitchenBridge rankingsUi;

        internal void InstallRankingsUi(Canvas canvas, TabletView programs)
        {
            var prefab = Resources.Load<GameObject>("UI/RankingsPage");
            if (!prefab || model.Business == null) return;
            var controller = new GameObject("美食大赛接入");
            controller.transform.SetParent(transform, false);
            controller.SetActive(false);
            var screen = new GameObject("美食大赛整页", typeof(RectTransform), typeof(Image));
            var full = (RectTransform)screen.transform;
            full.SetParent(canvas.transform, false);
            full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one;
            full.offsetMin = full.offsetMax = Vector2.zero;
            screen.GetComponent<Image>().color = Color.clear;
            var instance = Instantiate(prefab, full, false);
            instance.name = "妮妮美食大赛";
            instance.SetActive(false);
            screen.SetActive(false);
            rankingsUi = controller.AddComponent<RankingsKitchenBridge>();
            rankingsUi.Bind(this, programs, canvas, full, instance.GetComponent<RankingsPage>());
            // Remove the replaced fixed-999 page instead of leaving it behind the new page.
            var old = programs.Frame.Find(TabletLayout.TabletUi.PageOf(TabletApp.Ranking));
            if (old) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
            controller.SetActive(true);
        }
    }

    internal sealed class RankingsKitchenData : IRankingsData
    {
        readonly KitchenGame game;
        string signature;
        public event Action Changed;
        internal RankingsKitchenData(KitchenGame owner) { game = owner; }
        internal static BusinessBoard BusinessBoardOf(RankBoard board) => board == RankBoard.Affection ? BusinessBoard.Satisfaction : BusinessBoard.Wealth;
        static RankedShop Row(RankRow row) => new RankedShop {
            id = row.id, name = row.name + (row.ownShop ? "（我的店铺）" : ""), value = row.score, rank = row.rank, player = row.ownShop
        };
        public RankedShop PlayerRow(RankBoard board) => Row(game.BusinessRanking(BusinessBoardOf(board)).self);
        public List<RankedShop> TopTen(RankBoard board) => game.BusinessRanking(BusinessBoardOf(board)).topTen.Select(Row).ToList();
        public string LastDisplayed(RankBoard board) => game.BusinessRanking(BusinessBoardOf(board)).previousRank;
        public bool RememberDisplayed(RankBoard board, string rank) => game.AcknowledgeBusinessRank(BusinessBoardOf(board), rank);

        internal void Poll()
        {
            var data = game.model.Business.data;
            string next = data.runId + "|" + game.model.BusinessDay + "|" + game.ShopDisplayName + "|" +
                data.affection + "|" + game.model.balance + "|" + data.registered + "|" + data.npcVersion + "|" +
                data.lastSatisfaction + "|" + data.lastWealth + "|" +
                string.Join(";", data.competitors.Select(n => n.id + ":" + n.name + ":" + n.satisfaction + ":" + n.wealth));
            if (next == signature) return;
            signature = next; Changed?.Invoke();
        }
    }

    [DefaultExecutionOrder(2100)]
    internal sealed class RankingsKitchenBridge : MonoBehaviour
    {
        KitchenGame game;
        TabletView programs;
        Canvas canvas;
        RectTransform screen;
        RankingsKitchenData data;
        internal RankingsPage Page { get; private set; }
        internal bool IsVisible => Page && Page.IsOpen && screen.gameObject.activeInHierarchy;

        internal void Bind(KitchenGame owner, TabletView existing, Canvas host, RectTransform fullScreen, RankingsPage page)
        {
            game = owner; programs = existing; canvas = host; screen = fullScreen; Page = page;
            data = new RankingsKitchenData(game);
            Page.onBack.AddListener(Back);
        }
        void Back()
        {
            if (game.CurrentDayPhase == DayPhase.EndOptions) game.DismissBusinessSummary();
            game.tablet.Back(); game.RefreshCursor(); Sync();
            programs.Refresh(true); game.tabletDesktop?.Sync();
        }
        void LateUpdate() => Sync();
        internal void Sync()
        {
            bool show = game && game.started && game.model.Business != null && !game.IsBankrupt && !game.BusinessSaveBlocked &&
                !game.menuOpen && game.tablet.IsOpen && game.tablet.Current == TabletApp.Ranking;
            if (!show)
            {
                if (Page.IsOpen || screen.gameObject.activeSelf) { Page.Close(); screen.gameObject.SetActive(false); }
                return;
            }
            data.Poll();
            if (!Page.IsOpen) { screen.gameObject.SetActive(true); Page.Open(data); }
            var rect = (RectTransform)Page.transform;
            var size = ((RectTransform)canvas.transform).rect.size;
            rect.localScale = Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f);
            screen.SetAsLastSibling();
            if (programs.Frame) programs.Frame.gameObject.SetActive(false);
            var scrim = programs.transform.Find(TabletLayout.TabletUi.Scrim);
            if (scrim) scrim.gameObject.SetActive(false);
        }
        void OnDisable()
        {
            if (Page) Page.Close();
            if (screen) screen.gameObject.SetActive(false);
        }
    }
}
