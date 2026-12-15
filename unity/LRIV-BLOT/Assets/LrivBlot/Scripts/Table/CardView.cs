using System;
using System.Collections;
using LrivBlot.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.Table
{
    /// Игральная карта из UI-элементов: лицо (индексы по углам, масть или фигура) или рубашка.
    public static class CardView
    {
        public const float Ratio = 1.4f;
        const float ArtPad = 10f; // прозрачная кайма в Resources/Cards (px исходника 500×700)

        static readonly System.Collections.Generic.Dictionary<string, Sprite> art = new();

        /// Сколько пикселей экрана в одной единице интерфейса (высота интерфейса — 1080).
        /// 0 — посчитать по экрану; проверка качества задаёт своё.
        public static float PixelScale;
        static float Scale => PixelScale > 0 ? PixelScale : Mathf.Max(1, Screen.height) / 1080f;

        /// <summary>
        /// Нарисованная карта (Resources/Cards/JC.png, back.png), заранее уменьшенная
        /// ровно под размер на экране. Видеокарта сама уменьшает картинку в 3–5 раз плохо:
        /// мешает два уровня мип-карт — получается мыло и ступеньки. Поэтому уменьшаем сами,
        /// честным усреднением площади, и рисуем пиксель в пиксель. null — нет картинки.
        /// </summary>
        public static Sprite Art(string code, float widthUnits = 150)
        {
            int px = Mathf.RoundToInt(widthUnits * (1 + 2 * ArtPad / 500f) * Scale);
            string key = code + "@" + px;
            // после выхода из Play Unity уничтожает созданные картинки, а словарь может остаться
            if (art.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            var src = Resources.Load<Texture2D>("Cards/" + code);
            if (src == null) return null;
            Texture2D tex;
            if (px >= src.width || !src.isReadable) tex = src; // увеличивать не нужно — рисуем исходник
            else
            {
                int ph = Mathf.RoundToInt(px * (float)src.height / src.width);
                tex = Downscale(src, px, ph);
                tex.name = key;
            }
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            art[key] = s;
            return s;
        }

        /// То же уменьшение, но результат остаётся читаемым (для проверки качества).
        public static Texture2D DownscaleReadable(Texture2D src, int dw, int dh) => Downscale(src, dw, dh, true);

        /// Уменьшение усреднением площади (box/area) с учётом прозрачности — как эталон в проверке качества.
        public static Texture2D Downscale(Texture2D src, int dw, int dh, bool keepReadable = false)
        {
            var sp = src.GetPixels32();
            int sw = src.width, sh = src.height;
            // по горизонтали: sw → dw, премультиплицированные каналы
            var tmp = new float[sh * dw * 4];
            float fx = (float)sw / dw;
            for (int x = 0; x < dw; x++)
            {
                float a0 = x * fx, a1 = a0 + fx;
                int i0 = (int)a0, i1 = Mathf.Min(sw - 1, (int)Mathf.Ceil(a1) - 1);
                for (int y = 0; y < sh; y++)
                {
                    float r = 0, g = 0, b = 0, al = 0;
                    int row = y * sw;
                    for (int i = i0; i <= i1; i++)
                    {
                        float wgt = Mathf.Min(a1, i + 1) - Mathf.Max(a0, i);
                        var c = sp[row + i];
                        float ca = c.a * wgt;
                        r += c.r * ca; g += c.g * ca; b += c.b * ca; al += ca;
                    }
                    int o = (y * dw + x) * 4;
                    tmp[o] = r; tmp[o + 1] = g; tmp[o + 2] = b; tmp[o + 3] = al;
                }
            }
            // по вертикали: sh → dh
            var dst = new Color32[dw * dh];
            float fy = (float)sh / dh;
            float norm = 1f / (fx * fy);
            for (int y = 0; y < dh; y++)
            {
                float a0 = y * fy, a1 = a0 + fy;
                int j0 = (int)a0, j1 = Mathf.Min(sh - 1, (int)Mathf.Ceil(a1) - 1);
                for (int x = 0; x < dw; x++)
                {
                    float r = 0, g = 0, b = 0, al = 0;
                    for (int j = j0; j <= j1; j++)
                    {
                        float wgt = Mathf.Min(a1, j + 1) - Mathf.Max(a0, j);
                        int o = (j * dw + x) * 4;
                        r += tmp[o] * wgt; g += tmp[o + 1] * wgt; b += tmp[o + 2] * wgt; al += tmp[o + 3] * wgt;
                    }
                    if (al <= 0) { dst[y * dw + x] = new Color32(0, 0, 0, 0); continue; }
                    dst[y * dw + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r / al), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g / al), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b / al), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(al * norm), 0, 255));
                }
            }
            var t = new Texture2D(dw, dh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 1 };
            t.SetPixels32(dst);
            t.Apply(false, !keepReadable); // на видеокарту, копию в памяти не держим
            return t;
        }

        public static RectTransform Create(Transform parent, string code, bool faceUp, float width, string name = null)
        {
            var drawn = Art(faceUp ? code : "back", width);
            if (drawn != null)
            {
                // объёмная карта: мягкая тень на столе, золочёный торец (толщина) и лицо сверху.
                // Корень — прозрачная картинка: ловит нажатия, детей можно затемнять (Dim).
                var holder = UI.Img(parent, null, new Color(1, 1, 1, 0), name ?? (faceUp ? code : "Back"));
                var rt0 = holder.rectTransform;
                rt0.sizeDelta = new Vector2(width, width * Ratio);

                var shadowImg = UI.Img(rt0, Theme.Image("card-shadow"), new Color(1, 1, 1, .8f), "Shadow");
                // картинка тени больше карты на 70 px исходника с каждой стороны (из 500)
                float pad = width * 70f / 500f;
                shadowImg.rectTransform.Stretch(-pad + width * .02f, -pad - width * .05f, -pad - width * .02f, -pad + width * .01f);

                float t = Mathf.Max(2f, width * .028f); // толщина
                // торец — тот же силуэт с прозрачной каймой и тоже уменьшен под экран,
                // иначе нижний край повёрнутой карты рисуется ступеньками
                float em = width * ArtPad / 500f;
                var edge = UI.Img(rt0, Art("edge", width) ?? Theme.Image("card-edge"), Color.white, "Edge");
                edge.rectTransform.Stretch(-em + t * .45f, -em - t, -em - t * .45f, -em + t);

                var face = UI.Img(rt0, drawn, Color.white, "Face");
                // в картинке карты прозрачная кайма 10 px (из 500) — края повёрнутой карты сглаживаются
                float m = width * ArtPad / 500f;
                face.rectTransform.Stretch(-m, -m, -m, -m);
                return rt0;
            }
            var img = UI.Img(parent, faceUp ? Theme.CardFace() : Theme.CardBack(), Color.white, name ?? (faceUp ? code : "Back"));
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(width, width * Ratio);
            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .45f);
            shadow.effectDistance = new Vector2(0, -width * .04f);

            if (!faceUp)
            {
                var medal = UI.Img(rt, Theme.Circle(), Theme.Gold, "Medal");
                medal.rectTransform.Place(new Vector2(.5f, .5f), Vector2.zero, new Vector2(width * .42f, width * .42f));
                var lb = UI.Label(medal.rectTransform, "LB", Theme.Display, Mathf.RoundToInt(width * .15f), Theme.Ink);
                lb.rectTransform.Stretch();
                return rt;
            }

            char suit = Cards.Suit(code);
            var color = Theme.SuitColor(suit);
            string rank = Cards.RankLabel(code);

            Corner(rt, rank, suit, color, width, false);
            Corner(rt, rank, suit, color, width, true);

            if (Cards.IsFace(code))
            {
                var frame = UI.Img(rt, Theme.RoundFrame(10, 3), new Color(Theme.GoldLo.r, Theme.GoldLo.g, Theme.GoldLo.b, .8f), "Frame");
                frame.rectTransform.Place(new Vector2(.5f, .5f), Vector2.zero, new Vector2(width * .56f, width * .78f));
                var tint = UI.Img(frame.rectTransform, Theme.RoundRect(10), new Color(Theme.Gold.r, Theme.Gold.g, Theme.Gold.b, .14f), "Tint");
                tint.rectTransform.Stretch(3, 3, 3, 3);
                var letter = UI.Label(rt, rank, Theme.Display, Mathf.RoundToInt(width * .36f), color);
                letter.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(0, width * .08f), new Vector2(width * .6f, width * .5f));
                var small = UI.Img(rt, Theme.Suit(suit), color, "Suit");
                small.rectTransform.Place(new Vector2(.5f, .5f), new Vector2(0, -width * .22f), new Vector2(width * .2f, width * .2f));
            }
            else
            {
                var big = UI.Img(rt, Theme.Suit(suit), color, "Pip");
                big.rectTransform.Place(new Vector2(.5f, .5f), Vector2.zero, new Vector2(width * .5f, width * .5f));
            }
            return rt;
        }

        static void Corner(RectTransform card, string rank, char suit, Color color, float w, bool flipped)
        {
            var c = UI.Node(flipped ? "CornerBR" : "CornerTL", card);
            c.Place(flipped ? new Vector2(1, 0) : new Vector2(0, 1),
                flipped ? new Vector2(-w * .15f, w * .26f) : new Vector2(w * .15f, -w * .26f),
                new Vector2(w * .26f, w * .42f));
            if (flipped) c.localRotation = Quaternion.Euler(0, 0, 180);
            var t = UI.Label(c, rank, Theme.Display, Mathf.RoundToInt(w * .2f), color);
            t.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -w * .1f), new Vector2(w * .3f, w * .22f));
            var s = UI.Img(c, Theme.Suit(suit), color, "Suit");
            s.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -w * .3f), new Vector2(w * .14f, w * .14f));
        }
    }

    /// Простые анимации на корутинах (без сторонних библиотек).
    public static class Tween
    {
        public static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

        public static IEnumerator Move(RectTransform rt, Vector2 to, float seconds, float rotTo = float.NaN, float scaleTo = float.NaN)
        {
            if (rt == null) yield break;
            Vector2 from = rt.anchoredPosition;
            float r0 = rt.localEulerAngles.z, s0 = rt.localScale.x;
            if (r0 > 180) r0 -= 360;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                float k = EaseOut(t / seconds);
                rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k);
                if (!float.IsNaN(rotTo)) rt.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(r0, rotTo, k));
                if (!float.IsNaN(scaleTo)) rt.localScale = Vector3.one * Mathf.Lerp(s0, scaleTo, k);
                yield return null;
            }
            if (rt == null) yield break;
            rt.anchoredPosition = to;
            if (!float.IsNaN(rotTo)) rt.localRotation = Quaternion.Euler(0, 0, rotTo);
            if (!float.IsNaN(scaleTo)) rt.localScale = Vector3.one * scaleTo;
        }

        public static IEnumerator Fade(CanvasGroup g, float to, float seconds, Action done = null)
        {
            if (g == null) yield break;
            float from = g.alpha;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (g == null) yield break;
                g.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            if (g != null) g.alpha = to;
            done?.Invoke();
        }
    }
}
