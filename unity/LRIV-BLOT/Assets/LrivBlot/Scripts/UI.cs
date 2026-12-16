using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LrivBlot
{
    /// <summary>Конструктор интерфейса: весь UI собирается кодом, без ручной сборки сцен.</summary>
    public static class UI
    {
        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// Якорь и опорная точка в одной точке родителя (0..1), позиция и размер в единицах экрана 1080p.
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(.5f, .5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Img(Transform parent, Sprite sprite, Color color, string name = "Image")
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        public static Text Label(Transform parent, string text, Font font, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, string name = "Text")
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            if ((font == Theme.Display || font == Theme.DisplayBold) && color.grayscale > .45f)
                GameOutline(t);
            return t;
        }

        /// Заголовок в игровом стиле: тёмная обводка и тень вниз (как у надписей на кнопках).
        public static void GameOutline(Text t)
        {
            if (t.GetComponent<Outline>() != null) return;
            float k = Mathf.Max(1.5f, t.fontSize * .05f);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(.19f, .07f, .03f, 1);
            o.effectDistance = new Vector2(k, -k);
            var o2 = t.gameObject.AddComponent<Outline>();
            o2.effectColor = new Color(.19f, .07f, .03f, 1);
            o2.effectDistance = new Vector2(-k, k);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, .55f);
            sh.effectDistance = new Vector2(0, -k * 1.8f);
        }

        public enum BtnStyle { Gold, Ghost, Dark }

        public static Button Btn(Transform parent, string text, UnityAction onClick, BtnStyle style = BtnStyle.Gold, int fontSize = 34)
        {
            var rt = Node("Button " + text, parent);
            var img = rt.gameObject.AddComponent<Image>();
            switch (style)
            {
                case BtnStyle.Gold:
                    img.sprite = Theme.GoldPill();
                    img.color = Color.white;
                    break;
                case BtnStyle.Ghost:
                    img.sprite = Theme.RoundFrame(40, 3);
                    img.color = Theme.Gold;
                    break;
                default:
                    img.sprite = Theme.RoundRect(40);
                    img.color = new Color(0, 0, 0, .55f);
                    break;
            }
            img.type = UnityEngine.UI.Image.Type.Sliced;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.pressedColor = new Color(.8f, .8f, .8f, 1);
            colors.disabledColor = new Color(1, 1, 1, .35f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            var label = Label(rt, text, Theme.BodyBold, fontSize, style == BtnStyle.Gold ? Theme.Ink : Theme.GoldHi);
            label.rectTransform.Stretch(16, 4, 16, 4);
            return btn;
        }

        public static void SetText(this Button b, string text) => b.GetComponentInChildren<Text>().text = text;

        public static InputField Field(Transform parent, string placeholder, InputField.ContentType type = InputField.ContentType.Standard)
        {
            var rt = Node("Input " + placeholder, parent);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Theme.RoundRect(24);
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color(0, 0, 0, .5f);
            var frame = Img(rt, Theme.RoundFrame(24, 2), new Color(Theme.Gold.r, Theme.Gold.g, Theme.Gold.b, .5f), "Frame");
            frame.rectTransform.Stretch();

            var text = Label(rt, "", Theme.Body, 34, Theme.Text, TextAnchor.MiddleLeft);
            text.rectTransform.Stretch(28, 6, 28, 6);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = Label(rt, placeholder, Theme.Body, 34, new Color(Theme.Muted.r, Theme.Muted.g, Theme.Muted.b, .6f), TextAnchor.MiddleLeft, "Placeholder");
            ph.rectTransform.Stretch(28, 6, 28, 6);

            var field = rt.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = text;
            field.placeholder = ph;
            field.contentType = type;
            field.caretColor = Theme.Gold;
            field.selectionColor = new Color(Theme.Gold.r, Theme.Gold.g, Theme.Gold.b, .35f);
            return field;
        }

        /// Картинка «на весь экран с обрезкой краёв», сохраняя пропорции (как CSS cover).
        public static Image Cover(Transform parent, Sprite sprite, string name = "Cover")
        {
            var holder = Node(name, parent).Stretch();
            var mask = holder.gameObject.AddComponent<RectMask2D>();
            mask.enabled = true;
            var img = Img(holder, sprite, Color.white, "Picture");
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = sprite != null ? sprite.rect.width / sprite.rect.height : 16f / 9f;
            return img;
        }

        /// Невидимая кнопка поверх нарисованной на картинке.
        public static Button Hotspot(Transform parent, UnityEngine.Rect normalized, UnityAction onClick, string name)
        {
            var rt = Node(name, parent);
            rt.anchorMin = new Vector2(normalized.xMin, 1 - normalized.yMax);
            rt.anchorMax = new Vector2(normalized.xMax, 1 - normalized.yMin);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(1, 1, 1, 0); // прозрачная, но ловит нажатия
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = btn.colors;
            c.normalColor = new Color(1, 1, 1, 0);
            c.highlightedColor = new Color(1, 1, 1, .06f);
            c.pressedColor = new Color(1, 1, 1, .18f);
            c.selectedColor = new Color(1, 1, 1, 0);
            btn.colors = c;
            btn.onClick.AddListener(onClick);
            return btn;
        }

        public static CanvasGroup Group(this RectTransform rt)
        {
            var g = rt.GetComponent<CanvasGroup>();
            return g ? g : rt.gameObject.AddComponent<CanvasGroup>();
        }

        public static void Clear(this Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        /// Полупрозрачная панель «бархат + золотая рамка».
        public static RectTransform Panel(Transform parent, string name = "Panel", int radius = 36)
        {
            var bg = Img(parent, Theme.RoundRect(radius), new Color(.07f, .02f, .02f, .92f), name);
            bg.raycastTarget = true;
            var frame = Img(bg.transform, Theme.RoundFrame(radius, 3), Theme.Gold, "Frame");
            frame.rectTransform.Stretch();
            return bg.rectTransform;
        }

        public static string SuitName(string trump) => trump switch
        {
            "S" => "пики", "H" => "черви", "D" => "бубны", "C" => "трефы", "NT" => "бой", "AT" => "все козыря", _ => trump
        };
    }
}
