using System.Collections;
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

        IEnumerator Start()
        {
            Show<SplashScreen>();
            yield return Api.RefreshMe();
        }

        public T Show<T>() where T : ScreenBase
        {
            if (current != null) Destroy(current.gameObject);
            var rt = UI.Node(typeof(T).Name, Root).Stretch();
            var s = rt.gameObject.AddComponent<T>();
            current = s;
            s.Build(rt);
            return s;
        }

        /// Короткое сообщение внизу экрана.
        public void Toast(string text, float seconds = 2.6f) => StartCoroutine(ToastRoutine(text, seconds));

        IEnumerator ToastRoutine(string text, float seconds)
        {
            var panel = UI.Panel(Overlay, "Toast", 30);
            panel.Place(new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(980, 96));
            var label = UI.Label(panel, text, Theme.BodyBold, 32, Theme.GoldHi);
            label.rectTransform.Stretch(24, 6, 24, 6);
            var g = panel.Group();
            g.blocksRaycasts = false;
            for (float t = 0; t < .2f; t += Time.unscaledDeltaTime) { g.alpha = t / .2f; yield return null; }
            g.alpha = 1;
            yield return new WaitForSecondsRealtime(seconds);
            for (float t = 0; t < .3f; t += Time.unscaledDeltaTime) { g.alpha = 1 - t / .3f; yield return null; }
            Destroy(panel.gameObject);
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
