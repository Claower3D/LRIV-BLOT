using System.Collections;
using LrivBlot.Fx;
using LrivBlot.Net;
using LrivBlot.Table;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.Screens
{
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
            panel.Place(new Vector2(.5f, .5f), Vector2.zero, new Vector2(1000, 900));
            var title = UI.Label(panel, "Настройки", Theme.Display, 64, Theme.GoldHi);
            title.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -80), new Vector2(900, 90));

            // Партия всегда до 355 (по правилам)
            var tLabel = UI.Label(panel, "Партия идёт до <color=#fff1bd><b>355</b></color> очков", Theme.BodyBold, 34, Theme.Text, TextAnchor.MiddleLeft);
            tLabel.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -200), new Vector2(860, 60));
            var tNote = UI.Label(panel, "Обратный капут сразу проигрывает партию, капут с контрой — сразу выигрывает.", Theme.Body, 26, Theme.Muted, TextAnchor.MiddleLeft);
            tNote.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -255), new Vector2(860, 50));

            // Аккаунт
            var acc = UI.Label(panel, Api.Me != null ? $"Аккаунт: <b>{Api.Me.nickname}</b>" : "Вы играете как гость", Theme.Body, 32, Theme.Text, TextAnchor.MiddleLeft);
            acc.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -350), new Vector2(860, 50));
            var accBtn = Api.Me != null
                ? UI.Btn(panel, "Выйти из аккаунта", () => { Api.Logout(); App.Toast("Вы вышли из аккаунта"); App.Show<SettingsScreen>(); }, UI.BtnStyle.Ghost, 30)
                : UI.Btn(panel, "Войти", () => App.Show<LoginScreen>(), UI.BtnStyle.Gold, 30);
            ((RectTransform)accBtn.transform).Place(new Vector2(.5f, 1), new Vector2(-215, -430), new Vector2(430, 84));
            var site = UI.Btn(panel, "Правила на сайте", () => Application.OpenURL(Api.Server + "/rules"), UI.BtnStyle.Ghost, 30);
            ((RectTransform)site.transform).Place(new Vector2(.5f, 1), new Vector2(215, -430), new Vector2(430, 84));

            // Звук
            var sndLabel = UI.Label(panel, "Звуки", Theme.BodyBold, 32, Theme.Text, TextAnchor.MiddleLeft);
            sndLabel.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -530), new Vector2(860, 50));
            var on = UI.Btn(panel, "Вкл", () => { Sfx.Enabled = true; App.Show<SettingsScreen>(); }, Sfx.Enabled ? UI.BtnStyle.Gold : UI.BtnStyle.Ghost, 30);
            ((RectTransform)on.transform).Place(new Vector2(.5f, 1), new Vector2(110, -530), new Vector2(180, 72));
            var off = UI.Btn(panel, "Выкл", () => { Sfx.Enabled = false; App.Show<SettingsScreen>(); }, Sfx.Enabled ? UI.BtnStyle.Ghost : UI.BtnStyle.Gold, 30);
            ((RectTransform)off.transform).Place(new Vector2(.5f, 1), new Vector2(310, -530), new Vector2(180, 72));

            // Сервер — для разработки (локальный сервер на компьютере)
            var sLabel = UI.Label(panel, "Сервер игры", Theme.BodyBold, 28, Theme.Muted, TextAnchor.MiddleLeft);
            sLabel.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -615), new Vector2(860, 44));
            var server = UI.Field(panel, Api.DefaultServer, InputField.ContentType.Standard);
            server.text = Api.Server;
            ((RectTransform)server.transform).Place(new Vector2(.5f, 1), new Vector2(-110, -690), new Vector2(640, 84));
            var save = UI.Btn(panel, "Сохранить", () =>
            {
                Api.Server = string.IsNullOrWhiteSpace(server.text) ? Api.DefaultServer : server.text;
                Api.Logout();
                App.Toast("Сервер сохранён: " + Api.Server);
            }, UI.BtnStyle.Ghost, 28);
            ((RectTransform)save.transform).Place(new Vector2(.5f, 1), new Vector2(330, -690), new Vector2(200, 84));

            var version = UI.Label(panel, "LRIV BLOT " + Application.version, Theme.Body, 24, Theme.Muted);
            version.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 50), new Vector2(860, 40));

            var back = UI.Btn(root, "‹ Меню", () => App.Show<MenuScreen>(), UI.BtnStyle.Dark, 30);
            ((RectTransform)back.transform).Place(new Vector2(0, 1), new Vector2(24, -24), new Vector2(200, 76), new Vector2(0, 1));
        }
    }
}
