using System;
using System.Collections.Generic;
using UnityEngine;

namespace LrivBlot
{
    /// <summary>
    /// Цвета, шрифты и все картинки интерфейса. Карты, фишки, масти и стол
    /// рисуются кодом при запуске — так они чёткие на любом экране и одинаковые
    /// на Android и iOS (в шрифтах нет символов мастей).
    /// </summary>
    public static class Theme
    {
        // ---------- Цвета (как на сайте) ----------
        public static readonly Color Velvet = Hex("#2a0408");
        public static readonly Color VelvetDeep = Hex("#160104");
        public static readonly Color VelvetHi = Hex("#6e0a14");
        public static readonly Color Ruby = Hex("#b3122a");
        public static readonly Color Gold = Hex("#e9b949");
        public static readonly Color GoldHi = Hex("#fff1bd");
        public static readonly Color GoldLo = Hex("#9a6a12");
        public static readonly Color Ivory = Hex("#fbf4e4");
        public static readonly Color IvoryLo = Hex("#eedfbd");
        public static readonly Color Ink = Hex("#23140c");
        public static readonly Color Emerald = Hex("#0c3a2c");
        public static readonly Color Text = Hex("#f5e6cf");
        public static readonly Color Muted = Hex("#c6a888");
        public static readonly Color SuitRed = Hex("#b3122a");
        public static readonly Color SuitBlack = Hex("#1d120c");

        public static Font Display, DisplayBold, Body, BodyBold;

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static void Init()
        {
            // классический игровой шрифт: жирный, округлый (Nunito, с кириллицей)
            Display = Resources.Load<Font>("Fonts/Nunito-Heavy");
            DisplayBold = Resources.Load<Font>("Fonts/Nunito-Black");
            Body = Resources.Load<Font>("Fonts/Nunito-Bold");
            BodyBold = Resources.Load<Font>("Fonts/Nunito-ExtraBold");
            var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Display = Display ? Display : fallback;
            DisplayBold = DisplayBold ? DisplayBold : Display;
            Body = Body ? Body : fallback;
            BodyBold = BodyBold ? BodyBold : Body;
        }

        // ---------- Картинки из Resources ----------
        static readonly Dictionary<string, Sprite> imageCache = new();

        public static Sprite Image(string name)
        {
            if (imageCache.TryGetValue(name, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Images/" + name);
            if (tex == null) return null;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100);
            imageCache[name] = s;
            return s;
        }

        /// Картинка с неизменяемыми краями (9-slice): border = слева, снизу, справа, сверху в пикселях.
        public static Sprite ImageSliced(string name, Vector4 border)
        {
            var key = name + "#" + border;
            if (imageCache.TryGetValue(key, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Images/" + name);
            if (tex == null) return null;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, border);
            imageCache[key] = s;
            return s;
        }

        // ---------- Процедурные спрайты ----------
        static readonly Dictionary<string, Sprite> cache = new();

        static Sprite Cached(string key, Func<Sprite> make)
        {
            if (!cache.TryGetValue(key, out var s) || s == null) cache[key] = s = make();
            return s;
        }

        delegate Color PixelFn(float x, float y); // x,y в пикселях; возвращает цвет с альфой-покрытием

        /// Рисует текстуру со сглаживанием (3×3 выборки на пиксель).
        static Texture2D Paint(int w, int h, Func<float, float, float> coverage, PixelFn color)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "lriv-generated"
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float cov = 0;
                for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                    cov += coverage(x + (sx + .5f) / 3f, y + (sy + .5f) / 3f);
                cov /= 9f;
                if (cov <= 0) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                var c = color(x + .5f, y + .5f);
                c.a *= cov;
                px[y * w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static float RoundRectSdf(float x, float y, float w, float h, float r)
        {
            float px = Mathf.Abs(x - w / 2f) - (w / 2f - r);
            float py = Mathf.Abs(y - h / 2f) - (h / 2f - r);
            float outside = new Vector2(Mathf.Max(px, 0), Mathf.Max(py, 0)).magnitude;
            return outside + Mathf.Min(Mathf.Max(px, py), 0) - r;
        }

        static Sprite ToSprite(Texture2D t, Vector4 border = default) =>
            Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, border);

        /// Белый скруглённый прямоугольник (9-slice) — красится через Image.color.
        public static Sprite RoundRect(int radius) => Cached("rr" + radius, () =>
        {
            int s = radius * 2 + 4;
            var t = Paint(s, s, (x, y) => RoundRectSdf(x, y, s, s, radius) <= 0 ? 1 : 0, (x, y) => Color.white);
            return ToSprite(t, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        });

        /// Скруглённая рамка заданной толщины (9-slice).
        public static Sprite RoundFrame(int radius, int thickness) => Cached($"rf{radius}_{thickness}", () =>
        {
            int s = radius * 2 + 4;
            var t = Paint(s, s, (x, y) =>
            {
                float d = RoundRectSdf(x, y, s, s, radius);
                return d <= 0 && d > -thickness ? 1 : 0;
            }, (x, y) => Color.white);
            return ToSprite(t, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        });

        /// Золотая «капсула» кнопки с вертикальным градиентом.
        public static Sprite GoldPill() => Cached("goldpill", () =>
        {
            int h = 96, w = 200, r = 48;
            var t = Paint(w, h, (x, y) => RoundRectSdf(x, y, w, h, r) <= 0 ? 1 : 0, (x, y) =>
            {
                float k = y / h; // 0 — низ, 1 — верх
                return k > .5f ? Color.Lerp(Gold, GoldHi, (k - .5f) * 2f) : Color.Lerp(GoldLo, Gold, k * 2f);
            });
            return ToSprite(t, new Vector4(r, r, r, r));
        });

        public static Sprite Circle() => Cached("circle", () =>
        {
            int s = 128;
            var t = Paint(s, s, (x, y) => (new Vector2(x, y) - new Vector2(64, 64)).magnitude <= 62 ? 1 : 0, (x, y) => Color.white);
            return ToSprite(t);
        });

        /// Радиальный градиент для фона (растягивается на весь экран).
        public static Sprite Radial(Color inner, Color outer) => Cached("radial" + inner + outer, () =>
        {
            int w = 256, h = 144;
            var t = Paint(w, h, (x, y) => 1, (x, y) =>
            {
                float dx = (x - w / 2f) / (w / 2f), dy = (y - h * .55f) / (h / 2f);
                return Color.Lerp(inner, outer, Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * .85f));
            });
            return ToSprite(t);
        });

        /// Стол: бархатное сукно, деревянный борт, золотой кант. Овал.
        public static Sprite Table() => Cached("table", () =>
        {
            int w = 1024, h = 560;
            float cx = w / 2f, cy = h / 2f, rx = w / 2f - 4, ry = h / 2f - 4;
            Func<float, float, float> e = (x, y) => ((x - cx) / rx) * ((x - cx) / rx) + ((y - cy) / ry) * ((y - cy) / ry);
            var t = Paint(w, h, (x, y) => e(x, y) <= 1 ? 1 : 0, (x, y) =>
            {
                float d = Mathf.Sqrt(e(x, y)); // 0 центр … 1 край
                if (d > .955f) return Color.Lerp(Hex("#5a3608"), Hex("#2a1406"), (d - .955f) / .045f); // борт
                if (d > .94f) return Color.Lerp(GoldHi, Gold, (d - .94f) / .015f);               // кант
                if (d > .925f) return Hex("#3a2008");
                float n = Mathf.PerlinNoise(x * .35f, y * .35f) * .06f;                          // ворс
                var c = Color.Lerp(Hex("#9a1325"), Hex("#4a0610"), d * d * 1.1f);
                return new Color(c.r + n, c.g + n * .3f, c.b + n * .3f, 1);
            });
            return ToSprite(t);
        });

        // ---------- Масти (рисуются формой) ----------

        static bool InHeart(float x, float y) // x,y ∈ [-1.2…1.2], остриё вниз
        {
            y = y * 1.15f - .15f;
            float a = x * x + y * y - 1;
            return a * a * a - x * x * y * y * y <= 0;
        }

        static bool InSuit(char suit, float x, float y)
        {
            switch (suit)
            {
                case 'H':
                    return InHeart(x * 1.1f, y * 1.1f + .05f);
                case 'D':
                    return Mathf.Abs(x) / .78f + Mathf.Abs(y) / 1.05f <= 1;
                case 'S':
                {
                    if (InHeart(x * 1.12f, -(y - .2f) * 1.12f)) return true; // перевёрнутое сердце
                    return y < -.35f && y > -1.05f && Mathf.Abs(x) < .1f + (-.35f - y) * .45f; // ножка
                }
                case 'C':
                {
                    bool c1 = new Vector2(x, y - .45f).magnitude < .45f;
                    bool c2 = new Vector2(x - .48f, y + .12f).magnitude < .45f;
                    bool c3 = new Vector2(x + .48f, y + .12f).magnitude < .45f;
                    bool mid = Mathf.Abs(x) < .2f && y > -.2f && y < .45f;
                    bool stem = y < -.1f && y > -1.05f && Mathf.Abs(x) < .1f + (-.1f - y) * .42f;
                    return c1 || c2 || c3 || mid || stem;
                }
            }
            return false;
        }

        /// Белая маска масти: S H D C. Цвет задаётся через Image.color.
        public static Sprite Suit(char suit) => Cached("suit" + suit, () =>
        {
            int s = 128;
            var t = Paint(s, s, (x, y) => InSuit(suit, (x - 64) / 52f, (y - 64) / 52f) ? 1 : 0, (x, y) => Color.white);
            return ToSprite(t);
        });

        public static Color SuitColor(char suit) => suit == 'H' || suit == 'D' ? SuitRed : SuitBlack;

        // ---------- Карты ----------

        public const int CardW = 200, CardH = 280;

        /// Лицо карты: слоновая кость, двойная золотая рамка.
        public static Sprite CardFace() => Cached("cardface", () =>
        {
            int w = CardW, h = CardH, r = 18;
            var t = Paint(w, h, (x, y) => RoundRectSdf(x, y, w, h, r) <= 0 ? 1 : 0, (x, y) =>
            {
                float d = RoundRectSdf(x, y, w, h, r);
                if (d > -2.2f) return Hex("#b39b6c");                       // торец
                if (d > -9 && d <= -7) return new Color(GoldLo.r, GoldLo.g, GoldLo.b, 1); // рамка
                if (d > -12.5f && d <= -11.5f) return Color.Lerp(Ivory, GoldLo, .45f);
                float k = (x / w * .4f + (1 - y / h) * .6f);
                return Color.Lerp(Hex("#fffdf6"), IvoryLo, k);
            });
            return ToSprite(t);
        });

        /// Рубашка: рубин, золотая сетка, рамка.
        public static Sprite CardBack() => Cached("cardback", () =>
        {
            int w = CardW, h = CardH, r = 18;
            var t = Paint(w, h, (x, y) => RoundRectSdf(x, y, w, h, r) <= 0 ? 1 : 0, (x, y) =>
            {
                float d = RoundRectSdf(x, y, w, h, r);
                if (d > -2.2f) return Hex("#d8c7a0");
                if (d > -10) return Ivory;
                if (d > -14) return Gold;
                bool line = Mathf.Repeat(x + y, 22f) < 1.6f || Mathf.Repeat(x - y, 22f) < 1.6f;
                float k = new Vector2((x - w / 2f) / w, (y - h / 2f) / h).magnitude * 1.6f;
                var bg = Color.Lerp(Hex("#c8213a"), Hex("#6e0a14"), k);
                return line ? Color.Lerp(bg, Gold, .55f) : bg;
            });
            return ToSprite(t);
        });

        // ---------- Фишки ----------

        public static readonly Dictionary<string, (Color body, Color stripe)> ChipColors = new()
        {
            ["red"] = (Hex("#b3122a"), Color.white),
            ["black"] = (Hex("#1f1712"), Hex("#f4efe6")),
            ["green"] = (Hex("#0f6a4a"), Color.white),
            ["yellow"] = (Hex("#f2b81e"), Hex("#fff7e0")),
        };

        /// Фишка, вид сверху под наклоном (эллипс с бортиком) — «объёмная».
        public static Sprite Chip(string color) => Cached("chip" + color, () =>
        {
            var (body, stripe) = ChipColors[color];
            int w = 128, h = 104;
            float cx = 64, rx = 62, ry = 46, thick = 10;
            var t = Paint(w, h, (x, y) =>
            {
                float top = ((x - cx) / rx) * ((x - cx) / rx) + ((y - (h - ry - 2)) / ry) * ((y - (h - ry - 2)) / ry);
                bool side = Mathf.Abs(x - cx) <= rx && y >= (h - ry - 2) - thick && y <= (h - ry - 2);
                float bottom = ((x - cx) / rx) * ((x - cx) / rx) + ((y - (h - ry - 2 - thick)) / ry) * ((y - (h - ry - 2 - thick)) / ry);
                return top <= 1 || side || bottom <= 1 ? 1 : 0;
            }, (x, y) =>
            {
                float cy = h - ry - 2;
                float top = ((x - cx) / rx) * ((x - cx) / rx) + ((y - cy) / ry) * ((y - cy) / ry);
                float ang = Mathf.Atan2((y - cy) / ry, (x - cx) / rx);
                bool stripeOn = Mathf.Repeat(ang + .2f, Mathf.PI / 4f) < .32f;
                if (top > 1) // бортик
                {
                    float sx = (x - cx) / rx;
                    bool s = Mathf.Repeat(Mathf.Asin(Mathf.Clamp(sx, -1, 1)) * 2.6f + .3f, 1f) < .35f;
                    var c = s ? stripe : body;
                    return Color.Lerp(c, Color.black, .35f);
                }
                float rr = Mathf.Sqrt(top);
                if (rr > .72f) return stripeOn ? stripe : body;
                if (rr > .66f) return Color.Lerp(body, Color.white, .15f);
                if (rr > .62f) return stripe;
                return Color.Lerp(body, Color.white, .08f * (1 - rr));
            });
            return ToSprite(t);
        });
    }
}
