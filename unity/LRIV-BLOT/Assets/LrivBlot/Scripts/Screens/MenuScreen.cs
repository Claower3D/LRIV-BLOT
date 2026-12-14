using System;
using System.Collections;
using System.Collections.Generic;
using LrivBlot.Fx;
using LrivBlot.Net;
using LrivBlot.Table;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.Screens
{
    /// <summary>
    /// Главное меню. Макет разобран на слои (бархат, рамка, мальчик на троне с логотипом,
    /// масти, кнопки), поэтому заполняет любой экран без полос и обрезки.
    /// Мальчик «живой»: дышит, моргает, чуть поворачивает голову; дракон шевелит крылом.
    /// </summary>
    public class MenuScreen : ScreenBase
    {
        const float K = 1.2f;          // 1 пиксель исходного макета (1600×900) = 1,2 единицы экрана
        const float MW = 1600;         // ширина макета

        Stage stage;
        readonly List<(RectTransform rt, bool right, float baseX, float share)> spread = new();
        Text profileName, profileLine, avatarLetter;
        Image profileChip;

        public override void Build(RectTransform root)
        {
            // бархат на весь экран
            var plate = UI.Cover(root, Theme.Image("menu-plate"), "Velvet");
            plate.raycastTarget = false;
            StartCoroutine(Drift(plate.rectTransform));
            var glowBack = UI.Img(root, Theme.Radial(new Color(0, 0, 0, 0), new Color(0, 0, 0, .5f)), Color.white, "Vignette");
            glowBack.rectTransform.Stretch();
            glowBack.raycastTarget = false;

            var stageRt = UI.Node("Stage", root);
            stage = stageRt.gameObject.AddComponent<Stage>();
            stage.onResize = Relayout;

            BuildHero(stageRt);


            MenuButton(stageRt, "Play", "menu-btn-play", 835, 190, 1500, 378, 0, () => App.Show<PlayScreen>(), breathe: true);
            MenuButton(stageRt, "Tournament", "menu-btn-tour", 865, 375, 1500, 560, 1, () => App.Toast("Турниры откроются совсем скоро"));
            MenuButton(stageRt, "Settings", "menu-btn-settings", 875, 560, 1500, 748, 2, () => App.Show<SettingsScreen>());

            BuildProfile(stageRt);

            // рамка по краям экрана и камень сверху
            var frameSprite = Theme.ImageSliced("menu-frame", Vector4.one * FrameBorderPx());
            var frame = UI.Img(root, frameSprite, Color.white, "Frame");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = FrameBorderPx() / (150 * K);
            frame.rectTransform.Stretch();
            frame.raycastTarget = false;
            var gem = UI.Img(root, Theme.Image("menu-topgem"), Color.white, "TopGem");
            gem.rectTransform.Place(new Vector2(.5f, 1), Vector2.zero, new Vector2(250 * K, 108 * K), new Vector2(.5f, 1));
            gem.raycastTarget = false;
            Sparkles.Create(gem.rectTransform, new[] { new Vector2(.5f, .5f) }, 60);
            Sparkles.Create(frame.rectTransform, new[] { new Vector2(.012f, .985f), new Vector2(.988f, .985f), new Vector2(.012f, .015f), new Vector2(.988f, .015f) }, 50);

            GoldDust.Create(root, 22);

            var version = UI.Label(root, "v" + Application.version, Theme.Body, 22, new Color(1, 1, 1, .35f), TextAnchor.LowerRight);
            version.rectTransform.Place(new Vector2(1, 0), new Vector2(-46, 30), new Vector2(240, 34), new Vector2(1, 0));
            version.raycastTarget = false;

            Refresh();
            StartCoroutine(Api.RefreshMe(Refresh));
            StartCoroutine(PlayWhoosh());
        }

        static float FrameBorderPx()
        {
            var t = Theme.Image("menu-frame");
            return t != null ? Mathf.Round(t.rect.width * 150f / 324f) : 150; // угол = 150 px макета
        }

        IEnumerator PlayWhoosh()
        {
            yield return new WaitForSecondsRealtime(.18f);
            Sfx.Play("whoosh", .5f);
        }

        /// Бархат едва заметно «дышит» — живой свет.
        IEnumerator Drift(RectTransform rt)
        {
            float t0 = Time.unscaledTime;
            while (rt)
            {
                float t = Time.unscaledTime - t0;
                rt.localScale = Vector3.one * (1.03f + .012f * Mathf.Sin(t * .35f));
                rt.anchoredPosition = new Vector2(Mathf.Sin(t * .21f) * 10, Mathf.Cos(t * .17f) * 6);
                yield return null;
            }
        }

        // ---------- Раскладка ----------

        /// Элемент по пикселям макета; right = привязан к правому краю.
        /// share — какую долю лишней ширины экрана элемент отодвигается от края.
        RectTransform Node(Transform parent, string name, float x0, float y0, float x1, float y1, bool right, float share)
        {
            var rt = UI.Node(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(right ? 1 : 0, 1);
            rt.sizeDelta = new Vector2((x1 - x0) * K, (y1 - y0) * K);
            float baseX = right ? -(MW - x1) * K : x0 * K;
            rt.anchoredPosition = new Vector2(baseX, -y0 * K);
            spread.Add((rt, right, baseX, share));
            return rt;
        }

        Image Place(Transform parent, string name, string sprite, float x0, float y0, float x1, float y1, bool right, float share)
        {
            var rt = Node(parent, name, x0, y0, x1, y1, right, share);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Theme.Image(sprite);
            img.raycastTarget = false;
            return img;
        }

        void Relayout(float width)
        {
            float extra = width - Stage.MinW;
            foreach (var (rt, right, baseX, share) in spread)
                if (rt) rt.anchoredPosition = new Vector2(baseX + (right ? -1 : 1) * extra * share, rt.anchoredPosition.y);
        }

        // ---------- Мальчик на троне ----------

        void BuildHero(Transform parent)
        {
            const float hx = 140, hy = 8; // левый верхний угол слоя в макете
            var slot = Node(parent, "Hero", hx, hy, 915, 892, false, .25f);

            // тёплый свет за троном
            var glow = UI.Img(slot, Theme.Image("fx-glow"), new Color(1, .62f, .25f, .0f), "Backlight");
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(.5f, .62f);
            glow.rectTransform.sizeDelta = new Vector2(1100, 1100);
            glow.raycastTarget = false;
            StartCoroutine(Pulse(glow));

            var go = new GameObject("Boy", typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(slot, false);
            var hero = go.AddComponent<LivingImage>();
            hero.sprite = Theme.Image("menu-hero");
            hero.designSize = new Vector2(775, 884);
            hero.raycastTarget = false;
            hero.rectTransform.Stretch();
            hero.rectTransform.pivot = new Vector2(0, 1);

            // координаты ниже — пиксели слоя (макет минус 140, 8), y вниз
            // карта весов: 0 — голова с короной, 1 — листья лавров, 2 — грива дракона, 3 — правое крыло
            var weights = Resources.Load<TextAsset>("Data/hero-weights");
            if (weights != null) hero.LoadWeights(weights.bytes);

            // голова и корона двигаются одним целым: лёгкий наклон вокруг шеи и подъём на вдохе
            var neck = new Vector2(397, 300);
            hero.SetField(0, (t, p) =>
            {
                float a = (.8f * Mathf.Sin(t * 2 * Mathf.PI / 7.3f) + .25f * Mathf.Sin(t * 2 * Mathf.PI / 3.1f + 1)) * Mathf.Deg2Rad;
                var v = p - neck;
                float cs = Mathf.Cos(-a), sn = Mathf.Sin(-a);
                var r = new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
                return r - v + new Vector2(.6f * Mathf.Sin(t * .9f), -2f * Breath(t));
            });
            // листья: ветерок волной снизу вверх, у левой и правой ветви разная фаза
            hero.SetField(1, (t, p) =>
            {
                float side = p.x < 387 ? 0 : 1.7f;
                float lift = Mathf.Clamp01((572 - p.y) / 170);        // кончики качаются сильнее основания
                float ph = t * 2 * Mathf.PI / 3.4f + p.y * .035f + side;
                return new Vector2(2.6f * Mathf.Sin(ph), 1.1f * Mathf.Cos(ph * 1.3f)) * (.35f + .65f * lift);
            });
            // грива дракона трепещет
            hero.SetField(2, (t, p) =>
            {
                float ph = t * 2 * Mathf.PI / 1.6f + p.x * .06f + p.y * .04f;
                return new Vector2(1.8f * Mathf.Sin(ph), 1.4f * Mathf.Cos(ph * 1.2f));
            });
            // крыло взмахивает вокруг основания за троном
            var wingRoot = new Vector2(500, 245);
            hero.SetField(3, (t, p) =>
            {
                float s = Mathf.Sin(t * 2 * Mathf.PI / 3.2f);
                float a = (3.2f * s + .8f) * Mathf.Deg2Rad;
                var v = p - wingRoot;
                float cs = Mathf.Cos(-a), sn = Mathf.Sin(-a);
                var r = new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
                r.x *= 1 + .025f * s;                                     // чуть раскрывается
                return r - v;
            });
            // дыхание: грудь и плечи
            hero.Add(new Vector2(395, 400), new Vector2(190, 150), new Vector2(395, 480), .35f,
                (float t, out Vector2 m, out float a, out Vector2 s) =>
                {
                    float b = Breath(t);
                    m = new Vector2(0, -1.2f * b); a = 0; s = new Vector2(1 + .008f * b, 1 + .016f * b);
                });
            // голова дракона слева
            hero.Add(new Vector2(262, 142), new Vector2(70, 62), new Vector2(290, 225), .35f,
                (float t, out Vector2 m, out float a, out Vector2 s) =>
                {
                    m = Vector2.zero; s = Vector2.one;
                    a = 1.6f * Mathf.Sin(t * 2 * Mathf.PI / 5.7f + 1.3f);
                });

            AddBlink(hero, "menu-eye-left", new Vector2(360.5f, 219), new Vector2(46, 30));
            AddBlink(hero, "menu-eye-right", new Vector2(417, 213.5f), new Vector2(46, 30));

            // блик по золоту логотипа и искры на камнях
            var logo = UI.Node("LogoShine", slot);
            logo.anchorMin = new Vector2(10f / 775, 1 - 872f / 884);
            logo.anchorMax = new Vector2(765f / 775, 1 - 552f / 884);
            logo.offsetMin = logo.offsetMax = Vector2.zero;
            Shine.Create(logo, Theme.Image("fx-menu-logo-mask"), period: 6.5f, firstDelay: .9f, duration: 1.2f, strength: .6f);
            Sparkles.Create(slot, Points(775, 884,
                398, 32, 330, 90, 472, 90, 390, 782, 160, 640, 620, 632, 278, 492, 522, 497, 270, 142), 48);

            // появление: лёгкий наезд и проявление
            var g = slot.Group();
            g.alpha = 0;
            StartCoroutine(Anim.Fade(g, 0, 1, .6f, .05f));
            StartCoroutine(Anim.Run(1.2f, k => slot.localScale = Vector3.one * Mathf.Lerp(1.04f, 1, k), Ease.OutCubic));
        }

        static float Breath(float t) => (1 - Mathf.Cos(t * 2 * Mathf.PI / 3.8f)) / 2;

        static void AddBlink(LivingImage hero, string sprite, Vector2 center, Vector2 size)
        {
            var frames = new Sprite[4];
            for (int i = 0; i < 4; i++) frames[i] = Theme.Image(sprite + "-" + (i + 1));
            if (frames[3] == null) return;
            var img = UI.Img(hero.rectTransform, frames[3], Color.white, "Eyelid");
            img.enabled = false;
            img.raycastTarget = false;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = hero.rectTransform.pivot;
            img.rectTransform.sizeDelta = size * K;
            var b = img.gameObject.AddComponent<Blink>();
            b.host = hero;
            b.designCenter = center;
            b.overlay = img;
            b.frames = frames;
        }

        IEnumerator Pulse(Image img)
        {
            float t0 = Time.unscaledTime;
            while (img)
            {
                float t = Time.unscaledTime - t0;
                float k = Mathf.Clamp01(t / 1.5f);
                img.color = new Color(1, .62f, .25f, k * (.16f + .06f * Mathf.Sin(t * 1.3f)));
                yield return null;
            }
        }

        static Vector2[] Points(float w, float h, params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[i * 2] / w, 1 - xy[i * 2 + 1] / h);
            return p;
        }

        // ---------- Кнопки ----------

        void MenuButton(Transform parent, string name, string sprite, float x0, float y0, float x1, float y1, int index, Action action, bool breathe = false)
        {
            var slot = Node(parent, name, x0, y0, x1, y1, true, .25f);
            var mover = UI.Node("Mover", slot).Stretch();
            var g = mover.Group();
            g.alpha = 0;

            var img = UI.Img(mover, Theme.Image(sprite), Color.white, "Button");
            img.rectTransform.Stretch();
            img.raycastTarget = true; // UI.Img по умолчанию не ловит нажатия
            PressFx.Add(img.gameObject, action);
            Shine.Create(img.rectTransform, img.sprite, period: 6f, firstDelay: 1.6f + index * .22f, duration: .85f, strength: .45f);

            float delay = .22f + index * .1f;
            StartCoroutine(Anim.Run(.65f, k => mover.anchoredPosition = new Vector2(Mathf.LerpUnclamped(260, 0, k), 0), Ease.OutBack, delay));
            StartCoroutine(Anim.Fade(g, 0, 1, .35f, delay));
            if (breathe) StartCoroutine(Breathe(mover, delay + .8f));
        }

        IEnumerator Breathe(RectTransform rt, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            float t0 = Time.unscaledTime;
            while (rt)
            {
                rt.localScale = Vector3.one * (1 + .018f * (1 - Mathf.Cos((Time.unscaledTime - t0) * Mathf.PI * 2 / 2.4f)) / 2);
                yield return null;
            }
        }

        // ---------- Плашка игрока ----------

        void BuildProfile(Transform parent)
        {
            // плашка в стиле кнопок меню: золотой медальон с синим камнем + чёрная глянцевая часть
            const float H = 120;                 // высота плашки на экране
            const float ppu = 451f / H;          // пиксели картинки на единицу экрана
            var slot = Node(parent, "ProfileSlot", 1062, 30, 1512, 130, true, .25f);
            var profile = UI.Node("Profile", slot).Stretch();
            var g = profile.Group();
            g.alpha = 0;

            var plateSprite = Theme.ImageSliced("ui-profile-plate", new Vector4(600, 0, 261, 0));
            var plate = UI.Img(profile, plateSprite, Color.white, "Plate");
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = ppu;
            plate.rectTransform.Stretch();
            plate.raycastTarget = true; // нажатие на плашку открывает аккаунт
            var shine = Shine.Create(plate.rectTransform, plateSprite, period: 7f, firstDelay: 2.4f, duration: 1f, strength: .35f);
            var shineImg = shine.GetComponent<Image>();
            shineImg.type = Image.Type.Sliced;
            shineImg.pixelsPerUnitMultiplier = ppu;

            // инициал в медальоне
            var medal = UI.Node("Medal", profile);
            medal.anchorMin = medal.anchorMax = new Vector2(0, 1);
            medal.pivot = new Vector2(.5f, .5f);
            medal.anchoredPosition = new Vector2(334.6f / ppu, -219.9f / ppu);
            medal.sizeDelta = new Vector2(64, 64);
            avatarLetter = UI.Label(medal, "Г", Theme.Display, 44, Theme.GoldHi);
            avatarLetter.rectTransform.Stretch(0, 2, 0, -2);
            var sh = avatarLetter.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, .7f);
            sh.effectDistance = new Vector2(0, -3);

            // текст на чёрной части
            float left = 600 / ppu + 12, right = 261 / ppu + 6;
            profileName = UI.Label(profile, "", Theme.BodyBold, 27, Theme.Ivory, TextAnchor.LowerLeft);
            profileName.rectTransform.anchorMin = new Vector2(0, .5f);
            profileName.rectTransform.anchorMax = new Vector2(1, 1);
            profileName.rectTransform.offsetMin = new Vector2(left, 2);
            profileName.rectTransform.offsetMax = new Vector2(-right, -22);
            profileName.horizontalOverflow = HorizontalWrapMode.Overflow;

            profileChip = UI.Img(profile, Theme.Chip("yellow"), Color.white, "ChipIcon");
            profileChip.preserveAspect = true;
            profileChip.rectTransform.anchorMin = profileChip.rectTransform.anchorMax = new Vector2(0, .5f);
            profileChip.rectTransform.pivot = new Vector2(0, 1);
            profileChip.rectTransform.anchoredPosition = new Vector2(left, -4);
            profileChip.rectTransform.sizeDelta = new Vector2(34, 28);

            profileLine = UI.Label(profile, "", Theme.Display, 30, Theme.GoldHi, TextAnchor.UpperLeft);
            profileLine.rectTransform.anchorMin = new Vector2(0, 0);
            profileLine.rectTransform.anchorMax = new Vector2(1, .5f);
            profileLine.rectTransform.offsetMin = new Vector2(left + 44, 20);
            profileLine.rectTransform.offsetMax = new Vector2(-right, -2);
            profileLine.horizontalOverflow = HorizontalWrapMode.Overflow;
            var lsh = profileLine.gameObject.AddComponent<Shadow>();
            lsh.effectColor = new Color(0, 0, 0, .8f);
            lsh.effectDistance = new Vector2(0, -2);

            var hit = profile.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            PressFx.Add(profile.gameObject, OpenAccount).pressedScale = .96f;

            StartCoroutine(Anim.Run(.55f, k => profile.anchoredPosition = new Vector2(0, Mathf.LerpUnclamped(46, 0, k)), Ease.OutBack, .45f));
            StartCoroutine(Anim.Fade(g, 0, 1, .35f, .45f));
        }

        void Refresh()
        {
            if (profileName == null) return;
            var me = Api.Me;
            float left = 600 / (451f / 120) + 12;
            if (me != null)
            {
                profileName.text = me.nickname;
                profileLine.text = me.chips.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " ");
                profileLine.font = Theme.Display;
                profileLine.fontSize = 30;
                profileLine.color = Theme.GoldHi;
                profileLine.rectTransform.offsetMin = new Vector2(left + 44, 20);
                profileChip.gameObject.SetActive(true);
                avatarLetter.text = string.IsNullOrEmpty(me.nickname) ? "?" : me.nickname.Substring(0, 1).ToUpperInvariant();
            }
            else
            {
                profileName.text = "Гость";
                profileLine.text = "Войти в аккаунт  ›";
                profileLine.font = Theme.BodyBold;
                profileLine.fontSize = 24;
                profileLine.color = Theme.Gold;
                profileLine.rectTransform.offsetMin = new Vector2(left, 20);
                profileChip.gameObject.SetActive(false);
                avatarLetter.text = "Г";
            }
        }

        void OpenAccount()
        {
            if (Api.Me == null) App.Show<LoginScreen>();
            else App.Show<SettingsScreen>();
        }
    }
}
