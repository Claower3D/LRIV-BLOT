using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.Fx
{
    /// <summary>
    /// «Живая» картинка: натянута на сетку, отдельные области плавно двигаются
    /// (дыхание, наклон головы, взмах крыла). Координаты — в пикселях исходного макета,
    /// y вниз, как в графическом редакторе.
    /// </summary>
    public class LivingImage : MaskableGraphic
    {
        public Sprite sprite;
        public Vector2 designSize = new(100, 100);
        public int cols = 40, rows = 46;

        public delegate void Motion(float t, out Vector2 move, out float angle, out Vector2 scale);

        public class Region
        {
            public Vector2 center, radii, pivot;
            public float core = .5f;     // доля радиуса, внутри которой область движется целиком
            public Motion motion;
            internal Vector2 move, scale = Vector2.one;
            internal float angle;
        }

        public readonly List<Region> regions = new();
        float time;

        /// Поле смещения для канала весов: смещение точки p при полном весе.
        public delegate Vector2 Field(float t, Vector2 p);
        int wCols, wRows, wCh;
        byte[] weights;
        Field[] fields;

        /// Карта весов (подготовлена заранее): для каждой точки сетки — насколько она
        /// принадлежит голове, листьям, гриве, крылу… Позволяет двигать только нужные части.
        public void LoadWeights(byte[] data)
        {
            if (data == null || data.Length < 12) return;
            wCols = System.BitConverter.ToInt32(data, 0);
            wRows = System.BitConverter.ToInt32(data, 4);
            wCh = System.BitConverter.ToInt32(data, 8);
            weights = new byte[data.Length - 12];
            System.Array.Copy(data, 12, weights, 0, weights.Length);
            cols = wCols;
            rows = wRows;
            fields = new Field[wCh];
        }

        public void SetField(int channel, Field f) { if (fields != null && channel < fields.Length) fields[channel] = f; }

        float WeightAt(int c, Vector2 p)
        {
            float fx = Mathf.Clamp01(p.x / designSize.x) * wCols, fy = Mathf.Clamp01(1 - p.y / designSize.y) * wRows;
            int x0 = Mathf.Min((int)fx, wCols - 1), y0 = Mathf.Min((int)fy, wRows - 1);
            float tx = fx - x0, ty = fy - y0;
            float W(int x, int y) => weights[(y * (wCols + 1) + x) * wCh + c] / 255f;
            return Mathf.Lerp(Mathf.Lerp(W(x0, y0), W(x0 + 1, y0), tx), Mathf.Lerp(W(x0, y0 + 1), W(x0 + 1, y0 + 1), tx), ty);
        }

        Vector2 FieldOffset(Vector2 p, int vertexIndex)
        {
            if (weights == null) return Vector2.zero;
            var d = Vector2.zero;
            for (int c = 0; c < wCh; c++)
            {
                if (fields[c] == null) continue;
                float w = vertexIndex >= 0 ? weights[vertexIndex * wCh + c] / 255f : WeightAt(c, p);
                if (w > .004f) d += fields[c](time, p) * w;
            }
            return d;
        }

        public override Texture mainTexture => sprite != null ? sprite.texture : s_WhiteTexture;

        public Region Add(Vector2 center, Vector2 radii, Vector2 pivot, float core, Motion motion)
        {
            var r = new Region { center = center, radii = radii, pivot = pivot, core = core, motion = motion };
            regions.Add(r);
            return r;
        }

        void Update()
        {
            time += Time.unscaledDeltaTime;
            foreach (var r in regions) r.motion(time, out r.move, out r.angle, out r.scale);
            SetVerticesDirty();
        }

        static float Weight(Region r, Vector2 p)
        {
            var d = new Vector2((p.x - r.center.x) / r.radii.x, (p.y - r.center.y) / r.radii.y).magnitude;
            if (d >= 1) return 0;
            if (d <= r.core) return 1;
            float k = (d - r.core) / (1 - r.core);
            return 1 - k * k * (3 - 2 * k); // smoothstep
        }

        /// Куда сейчас сдвинута точка макета (для накладок, например век).
        public Vector2 Deform(Vector2 p) => Deform(p, -1);

        Vector2 Deform(Vector2 p, int vertexIndex)
        {
            var q = p + FieldOffset(p, vertexIndex);
            foreach (var r in regions)
            {
                float w = Weight(r, p);
                if (w <= 0) continue;
                var v = p - r.pivot;
                v = new Vector2(v.x * Mathf.Lerp(1, r.scale.x, w), v.y * Mathf.Lerp(1, r.scale.y, w));
                float a = -r.angle * w * Mathf.Deg2Rad; // y вниз — знак угла меняется
                float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                v = new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
                q += (r.pivot + v - p) + r.move * w;
            }
            return q;
        }

        /// Точка макета → локальная позиция в этом RectTransform.
        public Vector2 ToLocal(Vector2 designPoint)
        {
            var rect = rectTransform.rect;
            return new Vector2(rect.xMin + designPoint.x / designSize.x * rect.width,
                rect.yMin + (1 - designPoint.y / designSize.y) * rect.height);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (sprite == null) return;
            // координаты всей картинки (без обрезки прозрачных краёв, которую делает Unity)
            var tex = sprite.texture;
            var sr = sprite.rect;
            var uv = new Vector4(sr.xMin / tex.width, sr.yMin / tex.height, sr.xMax / tex.width, sr.yMax / tex.height);
            var c = (Color32)color;
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= cols; i++)
            {
                float u = (float)i / cols, v = (float)j / rows;
                var p = new Vector2(u * designSize.x, (1 - v) * designSize.y);
                var pos = ToLocal(Deform(p, weights != null ? j * (cols + 1) + i : -1));
                vh.AddVert(pos, c, new Vector2(Mathf.Lerp(uv.x, uv.z, u), Mathf.Lerp(uv.y, uv.w, v)));
            }
            int stride = cols + 1;
            for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                int a = j * stride + i;
                vh.AddTriangle(a, a + stride, a + stride + 1);
                vh.AddTriangle(a, a + stride + 1, a + 1);
            }
        }
    }

    /// Моргание: кадры века (приоткрыто → закрыто) сменяются за доли секунды
    /// и следуют за движением головы. Оба глаза моргают одновременно (общие часы).
    public class Blink : MonoBehaviour
    {
        public LivingImage host;
        public Vector2 designCenter;     // центр накладки в пикселях макета
        public Vector2 offset;           // поправка положения, пиксели макета
        public Image overlay;
        public Sprite[] frames;          // 1 — чуть прикрыт … последний — закрыт

        const float close = .08f, hold = .06f, open = .12f;
        static int frameStamp = -1;
        static float next = 2.2f, t = -1, phase; // phase: 0 — открыт, 1 — закрыт
#if UNITY_EDITOR
        static bool debugHold;
        static float debugCheck;
#endif

        static void Tick()
        {
            if (frameStamp == Time.frameCount) return;
            frameStamp = Time.frameCount;
#if UNITY_EDITOR
            // отладка: файл Logs/blink-hold держит глаза закрытыми
            debugCheck -= Time.unscaledDeltaTime;
            if (debugCheck <= 0) { debugCheck = .5f; debugHold = System.IO.File.Exists(Application.dataPath + "/../Logs/blink-hold"); }
            if (debugHold) { phase = 1; return; }
#endif
            next -= Time.unscaledDeltaTime;
            if (next <= 0 && t < 0) t = 0;
            if (t < 0) { phase = 0; return; }
            t += Time.unscaledDeltaTime;
            phase = t < close ? t / close
                : t < close + hold ? 1
                : 1 - Mathf.Clamp01((t - close - hold) / open);
            if (t >= close + hold + open)
            {
                t = -1;
                phase = 0;
                next = Random.value < .2f ? .25f : Random.Range(2.6f, 5.5f); // иногда дважды подряд
            }
        }

        void LateUpdate()
        {
            if (host == null || overlay == null || frames == null || frames.Length == 0) return;
            Tick();
            ((RectTransform)overlay.transform).anchoredPosition = host.ToLocal(host.Deform(designCenter + offset));
            int n = frames.Length;
            int idx = Mathf.Clamp(Mathf.CeilToInt(phase * n) - 1, -1, n - 1);
            overlay.enabled = idx >= 0;
            if (idx >= 0) overlay.sprite = frames[idx];
        }
    }

    /// <summary>
    /// «Сцена» для экрана любой ширины: высота всегда 1080 единиц, ширина — не меньше 1920.
    /// На узких экранах (планшеты) сцена целиком уменьшается, на широких — растягивается вширь,
    /// и элементы, привязанные к краям, расходятся.
    /// </summary>
    public class Stage : MonoBehaviour
    {
        public const float DesignH = 1080, MinW = 1920;
        Vector2 last;
        public float Width { get; private set; } = MinW;
        public System.Action<float> onResize;

        void LateUpdate()
        {
            var parent = transform.parent as RectTransform;
            if (parent == null) return;
            var p = parent.rect.size;
            if (p == last || p.y <= 0) return;
            last = p;
            Width = Mathf.Max(p.x * DesignH / p.y, MinW);
            float scale = Mathf.Min(p.y / DesignH, p.x / Width);
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(Width, DesignH);
            rt.localScale = Vector3.one * scale;
            onResize?.Invoke(Width);
        }
    }
}
