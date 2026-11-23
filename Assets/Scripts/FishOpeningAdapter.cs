
using NiniUI;
using UnityEngine;

namespace MeowKitchen
{
    // Card order differs from PlayerId enum order; map identities explicitly.
    public enum FishCatChoice { Cow, Tabby, OrangeWhite, Siamese }

    public sealed class FishOpeningAdapter : MonoBehaviour
    {
        KitchenGame game;
        FishSelectionPage page;
        RectTransform root;
        RectTransform canvasRect;

        public FishSelectionPage Page => page;

        public void Bind(KitchenGame owner, Canvas canvas, GameObject prefab)
        {
            game = owner;
            canvasRect = (RectTransform)canvas.transform;
            page = Instantiate(prefab, transform, false).GetComponent<FishSelectionPage>();
            root = (RectTransform)page.transform;
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one * .5f;
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(1920f, 1080f);
            page.SelectionChanged += Select;
            page.StartRequested += StartShift;
            Select(page.Selected);
        }

        void Select(int index) => game.SelectFishCat(index);

        void StartShift(int index, string playerName, string shopName)
        {
            if (!game.StartFishShift(index, playerName, shopName))
                page.ShowFeedback("请填写老板名和店名，再试一次。");
        }

        void LateUpdate()
        {
            if (!page) return;
            root.localScale = Vector3.one * Mathf.Min(canvasRect.rect.width / 1920f, canvasRect.rect.height / 1080f);
            bool visible = game.PlayerSelectionOpen;
            if (page.gameObject.activeSelf != visible) page.gameObject.SetActive(visible);
        }
    }

    public partial class KitchenGame
    {
        internal FishOpeningAdapter fishOpening;
        public FishCatChoice SelectedFishCat { get; private set; }
        public FishCatChoice? ConfirmedFishCat { get; private set; }
        string namedPlayer;

        internal void SelectFishCat(int index)
        {
            if (PlayerSelectionOpen && index >= 0 && index < 4) {
                SelectedFishCat = (FishCatChoice)index;
                SelectPlayer(CatModels.PlayerForCard(index));
            }
        }

        internal bool StartFishShift(int index, string playerName, string shopName)
        {
            if (!PlayerSelectionOpen || fishOpening == null || index < 0 || index >= 4 ||
                playerStartInputGate || PlayerStartsAccepted != 0 ||
                string.IsNullOrWhiteSpace(playerName) || string.IsNullOrWhiteSpace(shopName)) return false;
            playerName = playerName.Trim();
            shopName = shopName.Trim();
            if (!NiniUI.Shared.NiniNameRules.TryValidate(playerName,out playerName) || !NiniUI.Shared.NiniNameRules.TryValidate(shopName,out shopName) || !world || !world.catVisual) return false;
            PlayerId player=CatModels.PlayerForCard(index);
            if(!ReplaceIntegratedPlayer(player))return false;
            SelectedFishCat = (FishCatChoice)index;
            SelectedPlayerId=player;
            ConfirmedFishCat = SelectedFishCat;
            namedPlayer = playerName;
            model.shop.ownerName = playerName;
            model.shop.shopName = shopName.EndsWith("的蛋烘糕店") ? shopName : shopName + "的蛋烘糕店";
            ConfirmedPlayerId = player;
            started = true;
            PlayerStartsAccepted++;
            menuOpen = confirmRestart = false;
            tablet.Close();
            playerStartInputGate = blockHeldKey = true;
            if (!tutorialIntegrationCheck && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-opening-ui-smoke") < 0 &&
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cooking-hud-check") < 0 &&
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-settings-ui-check") < 0)
            {
                PlayerPrefs.SetString("hina.opening.v1.playerName", namedPlayer);
                PlayerPrefs.SetString("hina.opening.v1.shopName", model.shop.shopName);
                PlayerPrefs.SetInt("hina.opening.v1.fishCat", index);
                PlayerPrefs.Save();
            }
            if (TutorialRuntimeEnabled) { model.BeginPreOpenDay(); BeginFirstDay(); }
            RefreshCursor();
            RefreshVisuals(true);
            return true;
        }

        bool ReplaceIntegratedPlayer(PlayerId id)
        {
            if(!world || !world.TryReplacePlayerCat(id))return false;
            catMotion=world.catVisual.GetComponentInChildren<Animation>(true);
            var chop=Resources.Load<AnimationClip>("Cat/Animations/PanChop");
            if(chop)catMotion.AddClip(chop,"PanChop");
            currentCatMotion="Idle";catActionUntil=0;
            catMotion.Play("Idle");
            return true;
        }
    }
}
