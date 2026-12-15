using System.Collections;
using LrivBlot.Fx;
using LrivBlot.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.Screens
{
    /// <summary>
    /// Загрузка: баннер оживает (медленный наезд, блики по золоту, искры, золотая пыль),
    /// в чёрной плашке — статус и золотая полоса. Полоса отражает реальные шаги:
    /// подготовка графики, связь с сервером, вход в аккаунт, загрузка меню.
    /// </summary>
    public class SplashScreen : ScreenBase
    {
        CanvasGroup group;
        RectTransform track, fill;
        Image fillImg, tip;
        Text status, percent;
        Shine barShine;
        float shown, target;

        public override void Build(RectTransform root)
        {
            group = root.Group();
            group.alpha = 0;

            // бархат на весь экран, баннер по центру (края мягко растворяются в бархате), рамка по краям
            var plate = UI.Cover(root, Theme.Image("splash-plate"), "Velvet");
            plate.raycastTarget = false;
            var vignette = UI.Img(root, Theme.Radial(new Color(0, 0, 0, 0), new Color(0, 0, 0, .45f)), Color.white, "Vignette");
            vignette.rectTransform.Stretch();
            vignette.raycastTarget = false;

            var stageRt = UI.Node("Stage", root);
            stageRt.gameObject.AddComponent<Stage>();
            var banner = UI.Img(stageRt, Theme.Image("splash-banner"), Color.white, "Banner");
            banner.raycastTarget = false;
            block = banner.rectTransform;
            block.anchorMin = block.anchorMax = new Vector2(.5f, .5f);
            block.sizeDelta = new Vector2(1600 * 1.2f, 901 * 1.2f);
            StartCoroutine(Anim.Run(10f, k => block.localScale = Vector3.one * (1 + .03f * k), Ease.InOutSine));

            Shine.Create(Rel("LogoShine", 220, 40, 1380, 660), Theme.Image("fx-banner-logo-mask"),
                period: 3.4f, firstDelay: .8f, duration: 1.15f, strength: .6f);
            Sparkles.Create(block, Pts(
                788, 72, 700, 150, 880, 150, 640, 238, 952, 252, 512, 392, 1095, 385,
                312, 318, 1290, 318, 792, 552, 792, 792), 52);

            var frameSprite = Theme.Image("menu-frame");
            float border = frameSprite != null ? Mathf.Round(frameSprite.rect.width * 150f / 324f) : 150;
            var frame = UI.Img(root, Theme.ImageSliced("menu-frame", Vector4.one * border), Color.white, "Frame");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = border / (150 * 1.2f);
            frame.rectTransform.Stretch();
            frame.raycastTarget = false;
            Sparkles.Create(frame.rectTransform, new[] { new Vector2(.012f, .985f), new Vector2(.988f, .985f), new Vector2(.012f, .015f), new Vector2(.988f, .015f) }, 50);
            GoldDust.Create(root, 26);

            BuildLoader();
            StartCoroutine(Load());
        }

        RectTransform block;

        /// Прямоугольник по пикселям баннера (1600×901).
        RectTransform Rel(string name, float x0, float y0, float x1, float y1)
        {
            var rt = UI.Node(name, block);
            rt.anchorMin = new Vector2(x0 / 1600f, 1 - y1 / 901f);
            rt.anchorMax = new Vector2(x1 / 1600f, 1 - y0 / 901f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Vector2[] Pts(params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[i * 2] / 1600f, 1 - xy[i * 2 + 1] / 901f);
            return p;
        }

        void BuildLoader()
        {
            // внутренняя часть чёрной плашки баннера: x 405–1195, y 655–780
            var box = Rel("Loader", 428, 664, 1172, 772);
            var glass = UI.Img(box, Theme.RoundRect(40), new Color(0, 0, 0, .58f), "Glass");
            glass.rectTransform.Stretch();
            glass.raycastTarget = false;

            status = UI.Label(box, "Готовим стол…", Theme.BodyBold, 30, Theme.Text, TextAnchor.MiddleLeft);
            status.rectTransform.anchorMin = new Vector2(0, .52f);
            status.rectTransform.anchorMax = new Vector2(1, 1);
            status.rectTransform.offsetMin = new Vector2(34, 0);
            status.rectTransform.offsetMax = new Vector2(-130, -4);

            percent = UI.Label(box, "0%", Theme.Display, 34, Theme.GoldHi, TextAnchor.MiddleRight);
            percent.rectTransform.anchorMin = new Vector2(0, .52f);
            percent.rectTransform.anchorMax = new Vector2(1, 1);
            percent.rectTransform.offsetMin = new Vector2(34, 0);
            percent.rectTransform.offsetMax = new Vector2(-34, -4);

            var trackImg = UI.Img(box, Theme.ImageSliced("ui-bar-track", new Vector4(28, 0, 28, 0)), Color.white, "Track");
            trackImg.type = Image.Type.Sliced;
            trackImg.raycastTarget = false;
            track = trackImg.rectTransform;
            track.anchorMin = new Vector2(0, .14f);
            track.anchorMax = new Vector2(1, .5f);
            track.offsetMin = new Vector2(30, 0);
            track.offsetMax = new Vector2(-30, 0);

            fillImg = UI.Img(track, Theme.ImageSliced("ui-bar-fill", new Vector4(28, 0, 28, 0)), Color.white, "Fill");
            fillImg.type = Image.Type.Sliced;
            fillImg.raycastTarget = false;
            fill = fillImg.rectTransform;
            fill.anchorMin = new Vector2(0, 0);
            fill.anchorMax = new Vector2(0, 1);
            fill.pivot = new Vector2(0, .5f);
            fill.offsetMin = new Vector2(3, 3);
            fill.offsetMax = new Vector2(3, -3);
            barShine = Shine.Create(fill, fillImg.sprite, period: 1.7f, firstDelay: .4f, duration: .8f, strength: .7f, name: "BarShine");
            barShine.GetComponent<Image>().type = Image.Type.Sliced;

            tip = UI.Img(track, Theme.Image("fx-glow"), new Color(1, .85f, .45f, .9f), "Tip");
            tip.raycastTarget = false;
            tip.rectTransform.anchorMin = tip.rectTransform.anchorMax = new Vector2(0, .5f);
        }

        void Update()
        {
            if (track == null) return;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * (target >= 1 ? 1.6f : .7f));
            float full = track.rect.width - 6, hgt = track.rect.height - 6;
            float width = Mathf.Lerp(hgt, full, shown);
            fill.sizeDelta = new Vector2(width, fill.sizeDelta.y);
            fill.gameObject.SetActive(shown > .005f);
            // скругление точно по высоте полосы
            if (hgt > 1) fillImg.pixelsPerUnitMultiplier = 56f / hgt;
            track.GetComponent<Image>().pixelsPerUnitMultiplier = 56f / Mathf.Max(1, track.rect.height);

            float pulse = .75f + .25f * Mathf.Sin(Time.unscaledTime * 6);
            tip.rectTransform.anchoredPosition = new Vector2(3 + width - hgt * .3f, 0);
            tip.rectTransform.sizeDelta = Vector2.one * hgt * 2.6f * pulse;
            tip.color = new Color(1, .86f, .5f, shown > .005f && shown < .999f ? .85f : 0);
            percent.text = Mathf.RoundToInt(shown * 100) + "%";
        }

        IEnumerator Load()
        {
            float started = Time.realtimeSinceStartup;
            yield return Anim.Fade(group, 0, 1, .7f);

            // 1. Графика стола: карты, масти, фишки, сукно (рисуются кодом)
            status.text = "Готовим стол…";
            var warm = new System.Func<Sprite>[] {
                Theme.CardFace, Theme.CardBack, Theme.Table,
                () => Theme.Suit('S'), () => Theme.Suit('H'), () => Theme.Suit('D'), () => Theme.Suit('C'),
                () => Theme.Chip("yellow"), () => Theme.Chip("black") };
            for (int i = 0; i < warm.Length; i++)
            {
                warm[i]();
                target = .05f + .3f * (i + 1) / warm.Length;
                yield return null;
            }

            // колода LRIV BLOT: 32 карты и рубашка
            string[] ranks = { "7", "8", "9", "T", "J", "Q", "K", "A" };
            int loaded = 0;
            foreach (var su in "SHDC")
                foreach (var r in ranks)
                {
                    LrivBlot.Table.CardView.Art(r + su, LrivBlot.Table.TableScreen.HandCardW);
                    if (++loaded % 4 == 0) { target = Mathf.Max(target, .35f + .1f * loaded / 32f); yield return null; }
                }
            LrivBlot.Table.CardView.Art("back", LrivBlot.Table.TableScreen.BackCardW);
            LrivBlot.Table.CardView.Art("edge", LrivBlot.Table.TableScreen.HandCardW);

            // 2. Связь с сервером
            status.text = "Подключаемся к серверу…";
            bool done = false;
            StartCoroutine(Api.Health(_ => done = true));
            while (!done) { target = Mathf.Min(target + Time.unscaledDeltaTime * .08f, .58f); yield return null; }
            target = .6f;

            // 3. Аккаунт
            if (Api.Online && !string.IsNullOrEmpty(Api.Token))
            {
                status.text = "Входим в аккаунт…";
                done = false;
                StartCoroutine(Api.RefreshMe(() => done = true));
                while (!done) { target = Mathf.Min(target + Time.unscaledDeltaTime * .1f, .8f); yield return null; }
            }
            target = .82f;

            // 4. Меню
            status.text = "Раскладываем колоду…";
            foreach (var n in new[] { "menu-plate", "menu-hero", "menu-frame", "menu-btn-play", "menu-btn-tour", "menu-btn-settings", "menu-suits-left", "menu-suits-right", "fx-menu-logo-mask" })
            {
                Theme.Image(n);
                yield return null;
            }

            // не короче 2,6 с — иначе заставку не успеть разглядеть
            while (Time.realtimeSinceStartup - started < 2.6f) yield return null;
            target = 1;
            while (shown < .999f) yield return null;

            status.text = !Api.Online ? "Нет связи с сервером — играть можно позже"
                : Api.Me != null ? "С возвращением, " + Api.Me.nickname + "!" : "Добро пожаловать!";
            Sfx.Play("chime", .55f);
            barShine.Play();
            var flash = UI.Img(track, Theme.ImageSliced("ui-bar-fill", new Vector4(28, 0, 28, 0)), Color.white, "Flash");
            flash.type = Image.Type.Sliced;
            flash.pixelsPerUnitMultiplier = fillImg.pixelsPerUnitMultiplier;
            flash.rectTransform.Stretch(-6, -6, -6, -6);
            flash.raycastTarget = false;
            yield return Anim.Run(.5f, k => flash.color = new Color(1, .97f, .85f, .8f * (1 - k)));
            yield return new WaitForSecondsRealtime(Api.Online ? .45f : 1.4f);
            App.Show<MenuScreen>();
        }
    }
}
