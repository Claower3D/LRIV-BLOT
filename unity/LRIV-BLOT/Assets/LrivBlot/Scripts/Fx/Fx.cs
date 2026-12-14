using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace LrivBlot.Fx
{
    /// Кривые плавности для анимаций интерфейса.
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float OutCubic(float t) => 1 - Mathf.Pow(1 - t, 3);
        public static float OutQuint(float t) => 1 - Mathf.Pow(1 - t, 5);
        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1) / 2;
        public static float InCubic(float t) => t * t * t;
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
        }
    }

    /// Анимации по времени (не зависят от Time.timeScale).
    public static class Anim
    {
        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null, float delay = 0)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            ease ??= Ease.OutCubic;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                step(ease(Mathf.Clamp01(t / duration)));
                yield return null;
            }
            step(1);
        }

        public static IEnumerator Fade(CanvasGroup g, float from, float to, float duration, float delay = 0) =>
            Run(duration, k => { if (g) g.alpha = Mathf.LerpUnclamped(from, to, k); }, Ease.OutCubic, delay);
    }

    /// <summary>
    /// Картинка-фон, вписанная в экран: на экранах шире 16:9 картинка не обрезается,
    /// а по краям видна её размытая копия; небольшую разницу (до 8 %) закрываем обрезкой.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class ArtFit : MonoBehaviour
    {
        public float aspect = 16f / 9f;
        public float maxCrop = 1.08f;
        Vector2 lastParent;

        void LateUpdate()
        {
            var parent = transform.parent as RectTransform;
            if (parent == null) return;
            var p = parent.rect.size;
            if (p == lastParent || p.x <= 0 || p.y <= 0) return;
            lastParent = p;
            Vector2 size;
            if (p.x / p.y > aspect)
            {
                size = new Vector2(p.y * aspect, p.y);
                size *= Mathf.Min(p.x / size.x, maxCrop);
            }
            else
            {
                size = new Vector2(p.x, p.x / aspect);
                size *= Mathf.Min(p.y / size.y, maxCrop);
            }
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.sizeDelta = size;
        }
    }

    /// <summary>
    /// Блик, пробегающий по золоту. Маска — картинка (золото логотипа или кнопка),
    /// блик виден только поверх неё.
    /// </summary>
    public class Shine : MonoBehaviour
    {
        RectTransform band;
        float period, duration;
        float timer;

        public static Shine Create(Transform parent, Sprite mask, float period = 4f, float firstDelay = 1f,
            float duration = .9f, float strength = .55f, string name = "Shine")
        {
            var holder = UI.Img(parent, mask, Color.white, name);
            holder.rectTransform.Stretch();
            holder.raycastTarget = false;
            holder.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var band = UI.Img(holder.rectTransform, Theme.Image("fx-shine"), new Color(1, .98f, .88f, strength), "Band");
            band.raycastTarget = false;
            var s = holder.gameObject.AddComponent<Shine>();
            s.band = band.rectTransform;
            s.period = period;
            s.duration = duration;
            s.timer = -firstDelay;
            s.Hide();
            return s;
        }

        void Hide() => band.gameObject.SetActive(false);

        /// Запустить блик прямо сейчас.
        public void Play() => timer = 0;

        void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (timer < 0) return;
            var r = ((RectTransform)transform).rect;
            float k = timer / duration;
            if (k >= 1)
            {
                Hide();
                if (timer >= period) timer = 0;
                return;
            }
            band.gameObject.SetActive(true);
            float h = r.height * 1.6f, w = Mathf.Max(r.height * .55f, 60);
            band.anchorMin = band.anchorMax = new Vector2(.5f, .5f);
            band.sizeDelta = new Vector2(w, h);
            band.localRotation = Quaternion.Euler(0, 0, -22);
            float x = Mathf.Lerp(-r.width / 2 - w, r.width / 2 + w, Ease.InOutSine(k));
            band.anchoredPosition = new Vector2(x, 0);
        }
    }

    /// Мерцающие искры в заданных точках (координаты в долях прямоугольника, 0..1, y снизу).
    public class Sparkles : MonoBehaviour
    {
        class Spark { public RectTransform rt; public Image img; public float t, life, wait, size; }
        readonly List<Spark> sparks = new();
        Vector2[] points;

        public static Sparkles Create(RectTransform parent, Vector2[] points, float size = 46)
        {
            var holder = UI.Node("Sparkles", parent).Stretch();
            var s = holder.gameObject.AddComponent<Sparkles>();
            s.points = points;
            var sprite = Theme.Image("fx-sparkle");
            foreach (var _ in points)
            {
                var img = UI.Img(holder, sprite, Color.white, "Spark");
                img.raycastTarget = false;
                var sp = new Spark { rt = img.rectTransform, img = img, size = size * Random.Range(.7f, 1.25f), wait = Random.Range(.3f, 3.5f), life = Random.Range(.7f, 1.1f) };
                sp.rt.anchorMin = sp.rt.anchorMax = Vector2.zero;
                img.color = new Color(1, 1, 1, 0);
                s.sparks.Add(sp);
            }
            return s;
        }

        void Update()
        {
            var r = ((RectTransform)transform).rect;
            for (int i = 0; i < sparks.Count; i++)
            {
                var s = sparks[i];
                if (s.wait > 0) { s.wait -= Time.unscaledDeltaTime; continue; }
                s.t += Time.unscaledDeltaTime;
                float k = s.t / s.life;
                if (k >= 1)
                {
                    s.t = 0;
                    s.wait = Random.Range(1.2f, 4.5f);
                    s.img.color = new Color(1, 1, 1, 0);
                    continue;
                }
                float a = Mathf.Sin(k * Mathf.PI);
                s.rt.anchoredPosition = new Vector2(points[i].x * r.width, points[i].y * r.height);
                s.rt.sizeDelta = Vector2.one * s.size * (.3f + .7f * a);
                s.rt.localRotation = Quaternion.Euler(0, 0, k * 70);
                s.img.color = new Color(1, 1, 1, a);
            }
        }
    }

    /// Золотая пыль: медленно поднимающиеся светящиеся частицы.
    public class GoldDust : MonoBehaviour
    {
        class Mote { public RectTransform rt; public Image img; public Vector2 pos; public float speed, sway, phase, size, life, age; }
        readonly List<Mote> motes = new();

        public static GoldDust Create(RectTransform parent, int count = 34)
        {
            var holder = UI.Node("GoldDust", parent).Stretch();
            var d = holder.gameObject.AddComponent<GoldDust>();
            var sprite = Theme.Image("fx-glow");
            for (int i = 0; i < count; i++)
            {
                var img = UI.Img(holder, sprite, Color.clear, "Mote");
                img.raycastTarget = false;
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = Vector2.zero;
                var m = new Mote { rt = img.rectTransform, img = img };
                d.Respawn(m, true);
                d.motes.Add(m);
            }
            return d;
        }

        void Respawn(Mote m, bool anywhere)
        {
            m.pos = new Vector2(Random.value, anywhere ? Random.value : -.05f);
            m.speed = Random.Range(.018f, .05f);
            m.sway = Random.Range(.004f, .015f);
            m.phase = Random.value * 10;
            m.size = Random.Range(8f, 22f);
            m.life = Random.Range(7f, 14f);
            m.age = anywhere ? Random.value * m.life : 0;
        }

        void Update()
        {
            var r = ((RectTransform)transform).rect;
            float dt = Time.unscaledDeltaTime;
            foreach (var m in motes)
            {
                m.age += dt;
                m.pos.y += m.speed * dt;
                if (m.age > m.life || m.pos.y > 1.05f) { Respawn(m, false); continue; }
                float x = m.pos.x + Mathf.Sin(m.age * .9f + m.phase) * m.sway;
                float fade = Mathf.Clamp01(m.age / 1.5f) * Mathf.Clamp01((m.life - m.age) / 2f);
                float flicker = .75f + .25f * Mathf.Sin(m.age * 6 + m.phase);
                m.rt.anchoredPosition = new Vector2(x * r.width, m.pos.y * r.height);
                m.rt.sizeDelta = Vector2.one * m.size;
                m.img.color = new Color(1, .82f, .42f, .55f * fade * flicker);
            }
        }
    }

    /// Отклик на нажатие: кнопка «проседает», темнеет и щёлкает; после отпускания пружинит.
    public class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Action onClick;
        public float pressedScale = .94f;
        Graphic[] graphics;
        Color[] baseColors;
        Vector3 baseScale = Vector3.one;
        bool down;
        Coroutine anim;

        public static PressFx Add(GameObject go, Action onClick)
        {
            var p = go.AddComponent<PressFx>();
            p.onClick = onClick;
            return p;
        }

        void Start() => baseScale = transform.localScale == Vector3.zero ? Vector3.one : transform.localScale;

        void Cache()
        {
            if (graphics != null) return;
            graphics = GetComponentsInChildren<Graphic>(true);
            baseColors = new Color[graphics.Length];
            for (int i = 0; i < graphics.Length; i++) baseColors[i] = graphics[i].color;
        }

        void Tint(float k)
        {
            Cache();
            for (int i = 0; i < graphics.Length; i++)
                if (graphics[i] && graphics[i].GetComponentInParent<Shine>() == null)
                    graphics[i].color = new Color(baseColors[i].r * k, baseColors[i].g * k, baseColors[i].b * k, baseColors[i].a);
        }

        public void OnPointerDown(PointerEventData e)
        {
            down = true;
            Sfx.Play("tap", .8f);
            Animate(pressedScale, .08f, Ease.OutCubic);
            Tint(.82f);
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) { if (down) Release(); }

        void Release()
        {
            down = false;
            Animate(1f, .32f, Ease.OutBack);
            Tint(1f);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (onClick != null) StartCoroutine(ClickSoon());
        }

        IEnumerator ClickSoon()
        {
            yield return new WaitForSecondsRealtime(.07f); // даём увидеть отклик
            onClick?.Invoke();
        }

        void Animate(float to, float dur, Func<float, float> ease)
        {
            if (anim != null) StopCoroutine(anim);
            var from = transform.localScale.x / Mathf.Max(baseScale.x, .0001f);
            anim = StartCoroutine(Anim.Run(dur, k => transform.localScale = baseScale * Mathf.LerpUnclamped(from, to, k), ease));
        }
    }

    /// Звуки интерфейса. Выключаются в настройках.
    public static class Sfx
    {
        static AudioSource source;
        static readonly Dictionary<string, AudioClip> clips = new();

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt("sound", 1) == 1;
            set { PlayerPrefs.SetInt("sound", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void Init(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            foreach (var n in new[] { "tap", "chime", "whoosh" }) clips[n] = Resources.Load<AudioClip>("Sounds/" + n);
        }

        public static void Play(string name, float volume = 1f)
        {
            if (!Enabled || source == null) return;
            if (clips.TryGetValue(name, out var c) && c != null) source.PlayOneShot(c, volume);
        }
    }
}
