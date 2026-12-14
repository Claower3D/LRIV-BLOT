using System.Collections;
using LrivBlot.Net;
using LrivBlot.Table;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.Screens
{
    /// Заставка: баннер LRIV BLOT, полоска загрузки в чёрной плашке баннера.
    public class SplashScreen : ScreenBase
    {
        public override void Build(RectTransform root)
        {
            var pic = UI.Cover(root, Theme.Image("banner"));
            // плашка на баннере: x 25–76 %, y 74.5–84 % от верха
            var bar = UI.Node("Progress", pic.transform);
            bar.anchorMin = new Vector2(.285f, 1 - .815f);
            bar.anchorMax = new Vector2(.715f, 1 - .77f);
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            var track = UI.Img(bar, Theme.RoundRect(20), new Color(0, 0, 0, .35f), "Track");
            track.rectTransform.Stretch();
            var fill = UI.Img(bar, Theme.GoldPill(), Color.white, "Fill");
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            StartCoroutine(Load(fill.rectTransform));
        }

        IEnumerator Load(RectTransform fill)
        {
            // рисуем карты и стол заранее, чтобы стол открывался мгновенно
            var warm = new System.Func<Sprite>[] { Theme.CardFace, Theme.CardBack, Theme.Table, () => Theme.Suit('S'),
                () => Theme.Suit('H'), () => Theme.Suit('D'), () => Theme.Suit('C'), () => Theme.Chip("yellow") };
            for (int i = 0; i < warm.Length; i++)
            {
                warm[i]();
                fill.anchorMax = new Vector2((i + 1f) / warm.Length, 1);
                yield return null;
            }
            yield return new WaitForSeconds(.4f);
            App.Show<MenuScreen>();
        }
    }

    /// Главное меню — точно по макету: кнопки нарисованы на картинке,
    /// поверх них лежат невидимые кнопки.
    public class MenuScreen : ScreenBase
    {
        Text account;

        public override void Build(RectTransform root)
        {
            var pic = UI.Cover(root, Theme.Image("main-menu"));
            UI.Hotspot(pic.transform, new Rect(.553f, .245f, .367f, .135f), Play, "Играть");
            UI.Hotspot(pic.transform, new Rect(.56f, .445f, .355f, .14f), () => App.Toast("Турниры откроются совсем скоро"), "Турнир");
            UI.Hotspot(pic.transform, new Rect(.56f, .65f, .355f, .14f), () => App.Show<SettingsScreen>(), "Настройки");

            // аккаунт в правом верхнем углу
            var accBtn = UI.Btn(root, "", OpenAccount, UI.BtnStyle.Dark, 28);
            ((RectTransform)accBtn.transform).Place(new Vector2(1, 1), new Vector2(-24, -24), new Vector2(460, 76), new Vector2(1, 1));
            account = accBtn.GetComponentInChildren<Text>();
            Refresh();
            StartCoroutine(Api.RefreshMe(Refresh));
        }

        void Refresh()
        {
            if (account == null) return;
            account.text = Api.Me != null
                ? $"{Api.Me.nickname}  ·  <color=#fff1bd>{Api.Me.chips:N0}</color> фишек".Replace(',', ' ')
                : "Войти в аккаунт";
        }

        void OpenAccount()
        {
            if (Api.Me == null) App.Show<LoginScreen>();
            else App.Show<SettingsScreen>();
        }

        void Play() => App.Show<TableScreen>();
    }

    /// Вход в аккаунт сайта (почта и пароль) или игра гостем.
    public class LoginScreen : ScreenBase
    {
        InputField email, password;
        Text error;
        Button submit;

        public override void Build(RectTransform root)
        {
            var panel = UI.Panel(root, "LoginPanel");
            panel.Place(new Vector2(.5f, .5f), Vector2.zero, new Vector2(920, 820));

            var title = UI.Label(panel, "Вход в LRIV BLOT", Theme.Display, 64, Theme.GoldHi);
            title.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -90), new Vector2(820, 90));
            var lead = UI.Label(panel, "Тот же аккаунт, что на сайте: фишки и рейтинг общие.", Theme.Body, 30, Theme.Muted);
            lead.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -160), new Vector2(820, 50));

            email = UI.Field(panel, "Почта", InputField.ContentType.EmailAddress);
            ((RectTransform)email.transform).Place(new Vector2(.5f, 1), new Vector2(0, -260), new Vector2(760, 96));
            password = UI.Field(panel, "Пароль", InputField.ContentType.Password);
            ((RectTransform)password.transform).Place(new Vector2(.5f, 1), new Vector2(0, -376), new Vector2(760, 96));

            error = UI.Label(panel, "", Theme.Body, 28, Theme.Hex("#ffb4be"));
            error.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -456), new Vector2(760, 50));

            submit = UI.Btn(panel, "Войти", Submit);
            ((RectTransform)submit.transform).Place(new Vector2(.5f, 1), new Vector2(0, -540), new Vector2(760, 96));

            var reg = UI.Btn(panel, "Регистрация на сайте", () => Application.OpenURL(Api.Server + "/register"), UI.BtnStyle.Ghost, 30);
            ((RectTransform)reg.transform).Place(new Vector2(.5f, 1), new Vector2(-195, -660), new Vector2(370, 84));
            var guest = UI.Btn(panel, "Играть гостем", () => App.Show<TableScreen>(), UI.BtnStyle.Ghost, 30);
            ((RectTransform)guest.transform).Place(new Vector2(.5f, 1), new Vector2(195, -660), new Vector2(370, 84));

            var back = UI.Btn(root, "‹ Меню", () => App.Show<MenuScreen>(), UI.BtnStyle.Dark, 30);
            ((RectTransform)back.transform).Place(new Vector2(0, 1), new Vector2(24, -24), new Vector2(200, 76), new Vector2(0, 1));
        }

        void Submit()
        {
            error.text = "";
            if (string.IsNullOrWhiteSpace(email.text) || string.IsNullOrEmpty(password.text))
            {
                error.text = "Введите почту и пароль";
                return;
            }
            submit.interactable = false;
            submit.SetText("Входим…");
            StartCoroutine(Api.Login(email.text.Trim(), password.text, err =>
            {
                submit.interactable = true;
                submit.SetText("Войти");
                if (err != null) { error.text = err; return; }
                App.Toast("Добро пожаловать, " + Api.Me.nickname + "!");
                App.Show<MenuScreen>();
            }));
        }
    }

    /// Настройки: длина партии, аккаунт, адрес сервера (для разработки).
    public class SettingsScreen : ScreenBase
    {
        public override void Build(RectTransform root)
        {
            var panel = UI.Panel(root, "SettingsPanel");
            panel.Place(new Vector2(.5f, .5f), Vector2.zero, new Vector2(1000, 860));
            var title = UI.Label(panel, "Настройки", Theme.Display, 64, Theme.GoldHi);
            title.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -80), new Vector2(900, 90));

            // Партия до …
            var tLabel = UI.Label(panel, "Партия до", Theme.BodyBold, 32, Theme.Text, TextAnchor.MiddleLeft);
            tLabel.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -175), new Vector2(860, 50));
            int[] targets = { 101, 151, 201, 301 };
            for (int i = 0; i < targets.Length; i++)
            {
                int v = targets[i];
                var b = UI.Btn(panel, v.ToString(), null, Api.Target == v ? UI.BtnStyle.Gold : UI.BtnStyle.Ghost, 34);
                b.onClick.AddListener(() => { Api.Target = v; App.Show<SettingsScreen>(); });
                ((RectTransform)b.transform).Place(new Vector2(.5f, 1), new Vector2(-324 + i * 216, -250), new Vector2(196, 84));
            }

            // Аккаунт
            var acc = UI.Label(panel, Api.Me != null ? $"Аккаунт: <b>{Api.Me.nickname}</b>" : "Вы играете как гость", Theme.Body, 32, Theme.Text, TextAnchor.MiddleLeft);
            acc.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -350), new Vector2(860, 50));
            var accBtn = Api.Me != null
                ? UI.Btn(panel, "Выйти из аккаунта", () => { Api.Logout(); App.Toast("Вы вышли из аккаунта"); App.Show<SettingsScreen>(); }, UI.BtnStyle.Ghost, 30)
                : UI.Btn(panel, "Войти", () => App.Show<LoginScreen>(), UI.BtnStyle.Gold, 30);
            ((RectTransform)accBtn.transform).Place(new Vector2(.5f, 1), new Vector2(-215, -430), new Vector2(430, 84));
            var site = UI.Btn(panel, "Правила на сайте", () => Application.OpenURL(Api.Server + "/rules"), UI.BtnStyle.Ghost, 30);
            ((RectTransform)site.transform).Place(new Vector2(.5f, 1), new Vector2(215, -430), new Vector2(430, 84));

            // Сервер — для разработки (локальный сервер на компьютере)
            var sLabel = UI.Label(panel, "Сервер игры", Theme.BodyBold, 28, Theme.Muted, TextAnchor.MiddleLeft);
            sLabel.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -530), new Vector2(860, 44));
            var server = UI.Field(panel, Api.DefaultServer, InputField.ContentType.Standard);
            server.text = Api.Server;
            ((RectTransform)server.transform).Place(new Vector2(.5f, 1), new Vector2(-110, -610), new Vector2(640, 84));
            var save = UI.Btn(panel, "Сохранить", () =>
            {
                Api.Server = string.IsNullOrWhiteSpace(server.text) ? Api.DefaultServer : server.text;
                Api.Logout();
                App.Toast("Сервер сохранён: " + Api.Server);
            }, UI.BtnStyle.Ghost, 28);
            ((RectTransform)save.transform).Place(new Vector2(.5f, 1), new Vector2(330, -610), new Vector2(200, 84));

            var version = UI.Label(panel, "LRIV BLOT " + Application.version, Theme.Body, 24, Theme.Muted);
            version.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 50), new Vector2(860, 40));

            var back = UI.Btn(root, "‹ Меню", () => App.Show<MenuScreen>(), UI.BtnStyle.Dark, 30);
            ((RectTransform)back.transform).Place(new Vector2(0, 1), new Vector2(24, -24), new Vector2(200, 76), new Vector2(0, 1));
        }
    }
}
