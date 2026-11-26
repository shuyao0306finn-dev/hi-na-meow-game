using NiniUI.BasicMotion;
using NiniUI.FoodIcons;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    public sealed class CookbookView : MonoBehaviour
    {
        static readonly Color Ink = new Color(.27f, .16f, .11f);
        [SerializeField] RectTransform book, rawIcons, steps;
        [SerializeField] Text title;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Button back;
        [SerializeField] Button[] tabs;
        KitchenGame game;
        RectTransform canvas;
        Font font;
        FoodIconCatalog icons;
        Button entry;
        string recipeId;
        int displayedCount = -1, displayedLine = -1;

        internal void Bind(KitchenGame owner, RectTransform parent, Font chineseFont)
        {
            game = owner;
            canvas = parent;
            font = chineseFont;
            icons = Resources.Load<FoodIconCatalog>("UI/FoodIconCatalog");
            foreach (var text in GetComponentsInChildren<Text>(true)) text.font = font;
            PageButtonMotion.Bind(back, () =>
            {
                if (game.TryToggleCookbook()) KitchenAudioUi.PlayAccepted(back, "cookbook-back");
            });
            for (int index = 0; index < tabs.Length; index++)
            {
                int line = index;
                var tab = tabs[line];
                PageButtonMotion.Bind(tab, () =>
                {
                    if (game.TrySelectCookbookLine(line)) KitchenAudioUi.PlayAccepted(tab, "cookbook-line");
                });
            }
            gameObject.SetActive(false);
        }

        internal void InstallEntry(RectTransform parent, RectTransform photo = null)
        {
            var rect = Node(parent, "Cookbook entry");
            if (photo)
            {
                rect.anchorMin = photo.anchorMin;
                rect.anchorMax = photo.anchorMax;
                rect.pivot = photo.pivot;
                rect.sizeDelta = photo.sizeDelta;
                rect.anchoredPosition = photo.anchoredPosition - Vector2.up * (photo.rect.height + 10);
            }
            else
            {
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.sizeDelta = new Vector2(66, 66);
                rect.anchoredPosition = new Vector2(-28, -168);
            }
            var icon = Fill(rect, Color.white);
            icon.sprite = Resources.Load<Sprite>("UI/StartButtons/Recipe");
            icon.preserveAspect = true;
            icon.raycastTarget = true;
            entry = rect.gameObject.AddComponent<Button>();
            entry.transition = Selectable.Transition.None;
            entry.navigation = new Navigation { mode = Navigation.Mode.None };
            LabelAt(rect, "菜谱", 22, rect.rect.size, Vector2.zero);
            var motion = PageButtonMotion.Bind(entry, () =>
            {
                if (!game.CookbookOpen && game.TryToggleCookbook()) KitchenAudioUi.PlayAccepted(entry, "cookbook-open");
            });
            motion.activateImmediately = true;
            SetEntryAvailable(false);
        }

        internal void SetEntryAvailable(bool available)
        {
            if (entry && entry.gameObject.activeSelf != available) entry.gameObject.SetActive(available);
        }

        internal void SetOpen(bool open)
        {
            if (open)
            {
                book.localScale = Vector3.one * Mathf.Min(canvas.rect.width / 1050f, canvas.rect.height / 700f);
                if (!gameObject.activeSelf) transform.SetAsLastSibling();
            }
            if (gameObject.activeSelf != open) gameObject.SetActive(open);
        }

        internal void Present(CookbookRecipe recipe, int count, int line)
        {
            if (displayedCount == count && displayedLine == line && recipeId == recipe?.Id) return;
            displayedCount = count;
            displayedLine = line;
            recipeId = recipe?.Id;
            for (int index = 0; index < tabs.Length; index++)
            {
                tabs[index].gameObject.SetActive(count > 1);
                tabs[index].interactable = index != line;
                tabs[index].targetGraphic.color = index == line
                    ? new Color(.95f, .67f, .36f) : new Color(.97f, .81f, .59f);
            }

            Clear(rawIcons);
            Clear(steps);
            title.text = recipe?.Name ?? (count == 0 ? CookbookRecipes.Empty : CookbookRecipes.Missing);
            if (recipe != null)
            {
                foreach (string key in CookbookRecipes.RawIconKeys(recipe))
                {
                    var image = Fill(Node(rawIcons, "Raw " + key), Color.white);
                    image.sprite = icons ? icons.RawIcon(key) : null;
                    image.preserveAspect = true;
                    if (!image.sprite)
                    {
                        image.color = new Color(.9f, .76f, .58f);
                        LabelAt((RectTransform)image.transform, "缺图", 16, new Vector2(72, 72), Vector2.zero);
                        Debug.LogWarning($"Cookbook {recipe.Id}: missing raw ingredient icon {key}");
                    }
                }
                foreach (var step in CookbookRecipes.Steps(recipe))
                {
                    Label(steps, step.title, 22, TextAnchor.UpperLeft).fontStyle = FontStyle.Bold;
                    Label(steps, step.instructions, 19, TextAnchor.UpperLeft);
                }
                Label(steps, CookbookRecipes.HeatTip, 19, TextAnchor.UpperLeft);
            }
            else if (count > 0)
                Debug.LogWarning($"Cookbook: no display mapping for order {game.model.Order?.id}, plate {line + 1}");

            LayoutRebuilder.ForceRebuildLayoutImmediate(steps);
            scroll.StopMovement();
            steps.anchoredPosition = Vector2.zero;
        }

        static void Clear(RectTransform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
        }

        static RectTransform Node(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        static void BookPosition(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        static Image Fill(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        Text Label(RectTransform parent, string message, int size, TextAnchor alignment)
        {
            var text = Node(parent, "Text").gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = Ink;
            text.alignment = alignment;
            text.text = message;
            text.raycastTarget = false;
            return text;
        }

        Text LabelAt(RectTransform parent, string message, int fontSize, Vector2 size, Vector2 position)
        {
            var text = Label(parent, message, fontSize, TextAnchor.MiddleCenter);
            BookPosition(text.rectTransform, size, position);
            return text;
        }

    }
}
