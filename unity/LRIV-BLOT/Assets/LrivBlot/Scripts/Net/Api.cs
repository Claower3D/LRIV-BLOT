using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace LrivBlot.Net
{
    /// <summary>
    /// Адрес сервера и аккаунт. Тот же сервер и та же база, что у сайта:
    /// вход в приложении — это вход в аккаунт сайта (фишки и рейтинг общие).
    /// </summary>
    public static class Api
    {
        public const string DefaultServer = "https://lriv-blot-production.up.railway.app";

        public static string Server
        {
            get => PlayerPrefs.GetString("server", DefaultServer).TrimEnd('/');
            set { PlayerPrefs.SetString("server", value.Trim().TrimEnd('/')); PlayerPrefs.Save(); }
        }

        public static string Token
        {
            get => PlayerPrefs.GetString("token", "");
            set { PlayerPrefs.SetString("token", value ?? ""); PlayerPrefs.Save(); }
        }

        public static PlayerInfo Me { get; private set; }

        public static int Target
        {
            get => 355; // по правилам партия всегда до 355
            set { PlayerPrefs.SetInt("target", value); PlayerPrefs.Save(); }
        }

        /// wss://сервер/ws/game?token=…
        public static string GameSocketUrl()
        {
            var baseUrl = Server.Replace("https://", "wss://").Replace("http://", "ws://");
            var url = baseUrl + "/ws/game";
            if (!string.IsNullOrEmpty(Token)) url += "?token=" + Uri.EscapeDataString(Token);
            return url;
        }

        static UnityWebRequest Json(string method, string path, string body)
        {
            var req = new UnityWebRequest(Server + path, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 15
            };
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            if (!string.IsNullOrEmpty(Token)) req.SetRequestHeader("Authorization", "Bearer " + Token);
            return req;
        }

        static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");

        static string ErrorOf(UnityWebRequest req)
        {
            if (req.result == UnityWebRequest.Result.ConnectionError) return "Нет связи с сервером. Проверьте интернет.";
            try
            {
                var e = JsonUtility.FromJson<ErrorResponse>(req.downloadHandler.text);
                if (!string.IsNullOrEmpty(e?.error)) return e.error;
            }
            catch { /* не JSON */ }
            return "Ошибка сервера (" + req.responseCode + ")";
        }

        /// Вход по почте и паролю. done(ошибка или null).
        public static IEnumerator Login(string email, string password, Action<string> done)
        {
            using var req = Json("POST", "/api/auth/login", "{\"email\":\"" + Esc(email) + "\",\"password\":\"" + Esc(password) + "\"}");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                done(ErrorOf(req));
                yield break;
            }
            var r = JsonUtility.FromJson<LoginResponse>(req.downloadHandler.text);
            Token = r.token;
            Me = r.player;
            done(null);
        }

        /// Обновить данные игрока (имя, фишки). Если токен устарел — выходим.
        public static IEnumerator RefreshMe(Action done = null)
        {
            if (string.IsNullOrEmpty(Token)) { Me = null; done?.Invoke(); yield break; }
            using var req = Json("GET", "/api/me", null);
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
                Me = JsonUtility.FromJson<PlayerInfo>(req.downloadHandler.text);
            else if (req.responseCode == 401)
            {
                Token = "";
                Me = null;
            }
            done?.Invoke();
        }

        /// Сервер отвечает? Короткая проверка при запуске.
        public static bool Online { get; private set; }

        public static IEnumerator Health(Action<bool> done = null)
        {
            using var req = new UnityWebRequest(Server + "/api/health", "GET") { downloadHandler = new DownloadHandlerBuffer(), timeout = 6 };
            yield return req.SendWebRequest();
            Online = req.result == UnityWebRequest.Result.Success;
            done?.Invoke(Online);
        }

        public static void Logout()
        {
            Token = "";
            Me = null;
        }
    }
}
