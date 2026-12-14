using System.Collections;
using LrivBlot.Fx;
using LrivBlot.Net;
using LrivBlot.Screens;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LrivBlot
{
    /// <summary>
    /// Точка входа. Создаётся сама при запуске любой сцены: строит Canvas,
    /// загружает тему и показывает экраны. Сцену собирать вручную не нужно.
    /// </summary>
    public class App : MonoBehaviour
    {
        public static App I { get; private set; }

        public RectTransform Root { get; private set; }   // безопасная зона экрана (без выреза камеры)
        public RectTransform Overlay { get; private set; } // всплывающие сообщения поверх экранов
        public GameSocket Socket { get; private set; }

        ScreenBase current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("LRIV BLOT App");
            DontDestroyOnLoad(go);
            go.AddComponent<App>();
        }

        void Awake()
        {
            I = this;
#if UNITY_EDITOR
            // ошибки игры в файл проекта Logs/app-errors.txt — удобно для отладки
            var log = Application.dataPath + "/../Logs/app-errors.txt";
            System.IO.File.WriteAllText(log, "");
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert || type == LogType.Warning)
                    System.IO.File.AppendAllText(log, $"[{type}] {msg}\n{stack}\n");
            };
#endif
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // только альбомная ориентация, как в макетах
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;

            Theme.Init();
            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = Theme.VelvetDeep;
            }
            BuildCanvas();
            Sfx.Init(gameObject);
            Socket = gameObject.AddComponent<GameSocket>();
        }

        void BuildCanvas()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f; // высота всегда 1080 единиц, ширина растёт на длинных экранах
            canvasGo.AddComponent<GraphicRaycaster>();

            // фон на весь экран (под вырезом камеры тоже)
            var bg = UI.Img(canvasGo.transform, Theme.Radial(Theme.Velvet, Theme.VelvetDeep), Color.white, "Background");
            bg.rectTransform.Stretch();

            Root = UI.Node("SafeArea", canvasGo.transform).Stretch();
            Root.gameObject.AddComponent<SafeArea>();
            Overlay = UI.Node("Overlay", canvasGo.transform).Stretch();

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }
        }

        void Start() => Show<SplashScreen>();

        /// Открыть экран: новый плавно проявляется поверх старого, затем старый удаляется.
        public T Show<T>() where T : ScreenBase
        {
            var old = current;
            var rt = UI.Node(typeof(T).Name, Root).Stretch();
            var s = rt.gameObject.AddComponent<T>();
            current = s;
            s.Build(rt);
            if (old != null)
            {
                var oldGroup = ((RectTransform)old.transform).Group();
                oldGroup.blocksRaycasts = false;
                oldGroup.interactable = false;
                var g = rt.Group();
                float start = g.alpha; // экран мог сам начать с прозрачности
                StartCoroutine(CrossFade(g, old.gameObject, start < 1 ? start : 0));
            }
            return s;
        }

        IEnumerator CrossFade(CanvasGroup incoming, GameObject old, float from)
        {
            var screen = incoming.gameObject;
            for (float t = 0; t < .32f; t += Time.unscaledDeltaTime)
            {
                if (!screen) break;
                incoming.alpha = Mathf.Lerp(from, 1, Ease.OutCubic(t / .32f));
                yield return null;
            }
            if (screen) incoming.alpha = 1;
            if (old) Destroy(old);
        }

        /// Короткое сообщение внизу экрана.
        public void Toast(string text, float seconds = 2.6f) => StartCoroutine(ToastRoutine(text, seconds));

        IEnumerator ToastRoutine(string text, float seconds)
        {
            Overlay.Clear(); // одно сообщение за раз
            var panel = UI.Panel(Overlay, "Toast", 44);
            panel.GetComponent<Image>().color = new Color(.06f, .01f, .02f, .94f);
            var label = UI.Label(panel, text, Theme.BodyBold, 32, Theme.GoldHi);
            label.rectTransform.Stretch(48, 6, 48, 6);
            float width = Mathf.Clamp(label.preferredWidth + 110, 420, 1400);
            panel.Place(new Vector2(.5f, 0), new Vector2(0, 120), new Vector2(width, 92));
            var g = panel.Group();
            g.blocksRaycasts = false;
            yield return Anim.Run(.35f, k =>
            {
                if (!panel) return;
                g.alpha = k;
                panel.anchoredPosition = new Vector2(0, Mathf.LerpUnclamped(70, 120, k));
            }, Ease.OutBack);
            yield return new WaitForSecondsRealtime(seconds);
            yield return Anim.Run(.25f, k => { if (panel) g.alpha = 1 - k; });
            if (panel) Destroy(panel.gameObject);
        }
    }

    /// Держит интерфейс внутри безопасной зоны (вырез камеры, закруглённые углы).
    public class SafeArea : MonoBehaviour
    {
        Rect last;
        void Update()
        {
            var sa = Screen.safeArea;
            if (sa == last || Screen.width == 0) return;
            last = sa;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// Базовый класс экрана.
    public abstract class ScreenBase : MonoBehaviour
    {
        protected App App => App.I;
        public abstract void Build(RectTransform root);
    }
}
