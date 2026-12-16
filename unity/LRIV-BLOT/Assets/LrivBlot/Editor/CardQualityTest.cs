using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LrivBlot.Table;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.EditorTools
{
    /// <summary>
    /// Проверка качества карт: «LRIV BLOT → Проверка качества карт».
    /// 1) Настройки импорта всех карт (мип-карты, размер, фильтр, сжатие, качество текстур).
    /// 2) Рисует руку и стол в точных разрешениях телефона — мимо окна Game, его масштаб не влияет.
    /// 3) Сравнивает каждую карту с эталоном (исходник, честно уменьшенный усреднением):
    ///    PSNR — похожесть, «резкость» — отношение мелких деталей (меньше 0,7 — мыло, больше 1,3 — пиксели/рябь).
    /// Результат: Builds/QA/report.txt и картинки рядом. Также запускается, если появится файл Logs/qa-request.
    /// </summary>
    [InitializeOnLoad]
    public static class CardQualityTest
    {
        static readonly Color Bg = new(.16f, .02f, .03f, 1);
        static readonly string[] Hand = { "7S", "8H", "TH", "TD", "JC", "KC", "AH", "AC" };
        static readonly (int w, int h, string name)[] Screens =
        {
            (2400, 1080, "телефон 20:9 (1080p)"),
            (1920, 1080, "экран 16:9 (1080p)"),
            (1600, 720, "телефон 720p"),
            (3200, 1440, "телефон 1440p"),
        };

        static double nextPoll;

        static CardQualityTest() => EditorApplication.update += Poll;

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 2;
            var req = Path.Combine(Root, "Logs", "qa-request");
            if (!File.Exists(req)) return;
            File.Delete(req);
            try { Run(); }
            catch (Exception e) { File.WriteAllText(Path.Combine(Root, "Logs", "qa-done"), "ERROR " + e); }
        }

        [MenuItem("LRIV BLOT/Проверка качества карт")]
        public static void Run()
        {
            var dir = Path.Combine(Root, "Builds", "QA");
            Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
            var r = new StringBuilder();
            int problems = 0;
            r.AppendLine("LRIV BLOT — проверка качества карт  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            r.AppendLine($"Unity {Application.unityVersion}, цветовое пространство {PlayerSettings.colorSpace}, платформа {EditorUserBuildSettings.activeBuildTarget}");
            r.AppendLine();

            // ---------- 1. Импорт ----------
            r.AppendLine("1. НАСТРОЙКИ ИМПОРТА КАРТ");
            var files = Directory.GetFiles(Path.Combine(Application.dataPath, "Resources", "Cards"), "*.png").OrderBy(x => x).ToArray();
            foreach (var file in files)
            {
                var ap = "Assets/Resources/Cards/" + Path.GetFileName(file);
                var ti = (TextureImporter)AssetImporter.GetAtPath(ap);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
                var bad = new List<string>();
                if (ti == null || tex == null) { r.AppendLine($"  {Path.GetFileName(file)}: НЕ НАЙДЕНА"); problems++; continue; }
                if (!ti.isReadable) bad.Add("не читаемая (приложение не сможет уменьшить сама)");
                if (ti.npotScale != TextureImporterNPOTScale.None) bad.Add("сжимается в квадрат (npotScale)");
                if (tex.format != TextureFormat.RGBA32 && tex.format != TextureFormat.ARGB32) bad.Add("сжатый формат " + tex.format);
                ti.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                if (tex.width != sw || tex.height != sh) bad.Add($"текстура {tex.width}×{tex.height} вместо {sw}×{sh}");
                foreach (var plat in new[] { "Android", "iPhone", "Standalone" })
                {
                    var ps = ti.GetPlatformTextureSettings(plat);
                    if (ps.overridden && ps.maxTextureSize < Mathf.Max(sw, sh)) bad.Add($"{plat}: макс. размер {ps.maxTextureSize}");
                }
                if (ti.maxTextureSize < Mathf.Max(sw, sh)) bad.Add("макс. размер " + ti.maxTextureSize);
                if (bad.Count > 0) { problems++; r.AppendLine($"  {Path.GetFileName(file)}: " + string.Join("; ", bad)); }
                else if (file == files[0]) r.AppendLine($"  пример {Path.GetFileName(file)}: {tex.width}×{tex.height}, мип-уровней {tex.mipmapCount}, формат {tex.format}, фильтр {tex.filterMode}, aniso {tex.anisoLevel}");
            }
            r.AppendLine($"  проверено карт: {files.Length}");

            r.AppendLine();
            r.AppendLine("2. КАЧЕСТВО ТЕКСТУР В НАСТРОЙКАХ ПРОЕКТА");
            var names = QualitySettings.names;
            int cur = QualitySettings.GetQualityLevel();
            r.AppendLine($"  текущий уровень: {names[cur]}, globalTextureMipmapLimit = {QualitySettings.globalTextureMipmapLimit} (0 — полное разрешение), anisotropic = {QualitySettings.anisotropicFiltering}");
            if (QualitySettings.globalTextureMipmapLimit != 0) { problems++; r.AppendLine("  ПРОБЛЕМА: текстуры показываются в уменьшенном разрешении"); }

            // ---------- 3. Отрисовка в разрешениях телефона ----------
            r.AppendLine();
            r.AppendLine("3. РУКА В РАЗРЕШЕНИЯХ ЭКРАНОВ (картинки hand-*.png)");
            foreach (var (w, h, name) in Screens)
            {
                CardView.PixelScale = h / 1080f;
                var img = RenderScene(w, h, root => BuildTable(root));
                File.WriteAllBytes(Path.Combine(dir, $"hand-{w}x{h}.png"), img.EncodeToPNG());
                float cardPx = TableScreen.HandCardW * h / 1080f;
                r.AppendLine($"  {name} {w}×{h}: карта в руке {cardPx:0} px шириной (исходник 500 px, уменьшение ×{500 / cardPx:0.0})");
                // крупный фрагмент без сглаживания — видно каждый пиксель экрана
                var crop = Crop(img, w / 2 - (int)(cardPx * 1.6f), (int)(h * .02f), (int)(cardPx * 3.2f), (int)(cardPx * 1.7f));
                File.WriteAllBytes(Path.Combine(dir, $"hand-{w}x{h}-zoom.png"), Upscale(crop, 3).EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(img);
            }

            // ---------- 4. Сравнение с эталоном ----------
            r.AppendLine();
            r.AppendLine("4. СРАВНЕНИЕ С ЭТАЛОНОМ (ровная карта, ширина как в руке)");
            r.AppendLine("  эталон — исходник, уменьшенный точным усреднением площади. PSNR: выше 32 дБ — как эталон; резкость: 0,7…1,3 — норма, <0,7 мыло, >1,3 пиксели/рябь");
            foreach (var (w, h, name) in Screens)
            {
                foreach (var code in new[] { "JC", "KC", "7S", "AH" })
                {
                    var (psnr, sharp, pic) = Fidelity(code, w, h);
                    bool ok = psnr >= 32 && sharp >= .7 && sharp <= 1.3;
                    if (!ok) problems++;
                    r.AppendLine($"  {name,-24} {code}: PSNR {psnr:0.0} дБ, резкость {sharp:0.00}  {(ok ? "OK" : "ПРОБЛЕМА")}");
                    if (code == "JC") File.WriteAllBytes(Path.Combine(dir, $"compare-{code}-{h}p.png"), pic.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(pic);
                }
            }

            // ---------- 5. Края повёрнутой карты ----------
            r.AppendLine();
            r.AppendLine("5. КРАЯ ПОВЁРНУТОЙ КАРТЫ (тень + торец + лицо, наклон как в веере)");
            r.AppendLine("  эталон — та же сцена в 4 раза крупнее, честно уменьшенная. Ступеньки по краям снижают PSNR края; норма — выше 30 дБ");
            foreach (var (w, h, name) in Screens)
            {
                foreach (var angle in new[] { 7.7f, 3.3f })
                {
                    var (edgePsnr, pic) = EdgeTest("7S", angle, w, h);
                    bool ok = edgePsnr >= 30;
                    if (!ok) problems++;
                    r.AppendLine($"  {name,-24} наклон {angle:0.0}°: PSNR края {edgePsnr:0.0} дБ  {(ok ? "OK" : "ПРОБЛЕМА")}");
                    if (angle > 5 && h == 1080 && w == 2400) File.WriteAllBytes(Path.Combine(dir, "edge-7S-1080p.png"), pic.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(pic);
                }
            }

            CardView.PixelScale = 0;
            r.AppendLine();
            r.AppendLine(problems == 0 ? "ИТОГ: проблем не найдено" : $"ИТОГ: найдено проблем: {problems}");
            File.WriteAllText(Path.Combine(dir, "report.txt"), r.ToString());
            File.WriteAllText(Path.Combine(Root, "Logs", "qa-done"), DateTime.Now.ToString("O"));
            Debug.Log("Проверка качества карт: " + Path.Combine(dir, "report.txt") + "\n" + r);
        }

        // ---------- сцены ----------

        static void BuildTable(RectTransform root)
        {
            var velvet = UI.Img(root, Theme.Image("table-velvet"), Color.white, "Velvet");
            velvet.rectTransform.Stretch();
            var hand = UI.Node("Hand", root);
            hand.Place(new Vector2(.5f, 0), new Vector2(0, TableScreen.HandY), new Vector2(10, 10));
            int n = Hand.Length;
            float spacing = Mathf.Min(118, 1000f / n); // как в TableScreen.RenderHand
            for (int i = 0; i < n; i++)
            {
                var card = CardView.Create(hand, Hand[i], true, TableScreen.HandCardW);
                float off = i - (n - 1) / 2f;
                card.anchoredPosition = new Vector2(off * spacing, -Mathf.Abs(off) * Mathf.Abs(off) * 3);
                card.localRotation = Quaternion.Euler(0, 0, -off * 2.2f);
            }
        }

        /// Рисует интерфейс в текстуру w×h. 1 единица интерфейса = h/1080 пикселя, как в приложении.
        static Texture2D RenderScene(int w, int h, Action<RectTransform> build)
        {
            var holder = new GameObject("QA") { hideFlags = HideFlags.DontSave };
            var camGo = new GameObject("QA Camera") { hideFlags = HideFlags.DontSave };
            camGo.transform.SetParent(holder.transform);
            camGo.transform.position = Vector3.zero; // далеко от нуля не ставить: не хватает точности float, кадр сдвигается на полпикселя
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Bg;
            cam.cullingMask = 1 << 5;
            cam.orthographic = true;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
            rt.Create();
            cam.targetTexture = rt;

            var canvasGo = new GameObject("QA Canvas", typeof(RectTransform)) { hideFlags = HideFlags.DontSave, layer = 5 };
            canvasGo.transform.SetParent(holder.transform);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10;
            canvas.pixelPerfect = false;

            float s = h / 1080f;
            var root = UI.Node("Root", canvasGo.transform);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.sizeDelta = new Vector2(w / s, 1080);
            root.localScale = Vector3.one * s;
            root.anchoredPosition = Vector2.zero;
            build(root);

            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(holder);
            return tex;
        }

        /// Рисует одну ровную карту ровно по пикселям и сравнивает с исходником, уменьшенным усреднением.
        static (double psnr, double sharp, Texture2D pic) Fidelity(string code, int w, int h)
        {
            float s = h / 1080f;
            CardView.PixelScale = s;
            var sprite = CardView.Art(code, TableScreen.HandCardW); // ровно та картинка, что в руке
            int dw = (int)sprite.rect.width, dh = (int)sprite.rect.height;
            var img = RenderScene(w, h, root =>
            {
                var face = UI.Img(root, sprite, Color.white, "Face");
                face.rectTransform.anchorMin = face.rectTransform.anchorMax = new Vector2(.5f, .5f);
                face.rectTransform.pivot = Vector2.zero;
                face.rectTransform.sizeDelta = new Vector2(dw / s, dh / s);
                face.rectTransform.anchoredPosition = Vector2.zero;
            });
            int x0 = w / 2, y0 = h / 2;

            // эталон: исходный PNG, точное усреднение площади (идеальное уменьшение) поверх фона
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes(Path.Combine(Application.dataPath, "Resources", "Cards", code + ".png")));
            var small = CardView.Downscale(src, dw, dh);
            var rtmp = RenderTexture.GetTemporary(dw, dh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(small, rtmp);
            var prevRt = RenderTexture.active;
            RenderTexture.active = rtmp;
            var smallRead = new Texture2D(dw, dh, TextureFormat.RGBA32, false);
            smallRead.ReadPixels(new Rect(0, 0, dw, dh), 0, 0);
            smallRead.Apply();
            RenderTexture.active = prevRt;
            RenderTexture.ReleaseTemporary(rtmp);
            var reference = new Color[dw * dh];
            for (int y = 0; y < dh; y++)
            for (int x = 0; x < dw; x++)
            {
                var c = smallRead.GetPixel(x, y);
                reference[y * dw + x] = new Color(c.r * c.a + Bg.r * (1 - c.a), c.g * c.a + Bg.g * (1 - c.a), c.b * c.a + Bg.b * (1 - c.a), c.a);
            }
            UnityEngine.Object.DestroyImmediate(small);
            UnityEngine.Object.DestroyImmediate(smallRead);

            // сравниваем только непрозрачную часть карты
            double se = 0; int count = 0;
            double hfR = 0, hfE = 0;
            for (int y = 1; y < dh - 1; y++)
            for (int x = 1; x < dw - 1; x++)
            {
                var e = reference[y * dw + x];
                if (e.a < .999f) continue;
                var p = img.GetPixel(x0 + x, y0 + y);
                double dr = p.r - e.r, dg = p.g - e.g, db = p.b - e.b;
                se += dr * dr + dg * dg + db * db;
                count += 3;
                // мелкие детали: лапласиан яркости
                hfR += Math.Abs(Lap(i => img.GetPixel(x0 + x + i.Item1, y0 + y + i.Item2)));
                hfE += Math.Abs(Lap(i => reference[(y + i.Item2) * dw + x + i.Item1]));
            }
            double mse = se / Math.Max(1, count);
            double psnr = mse <= 1e-12 ? 99 : 10 * Math.Log10(1 / mse);
            double sharp = hfE > 0 ? hfR / hfE : 1;

            // картинка для глаз: слева — как рисует игра, справа — эталон; увеличено ×3 без сглаживания
            var pic = new Texture2D(dw * 2 + 4, dh, TextureFormat.RGBA32, false);
            for (int y = 0; y < dh; y++)
            for (int x = 0; x < dw; x++)
            {
                pic.SetPixel(x, y, img.GetPixel(x0 + x, y0 + y));
                var e = reference[y * dw + x];
                pic.SetPixel(dw + 4 + x, y, new Color(e.r, e.g, e.b, 1));
            }
            for (int y = 0; y < dh; y++) for (int x = dw; x < dw + 4; x++) pic.SetPixel(x, y, Color.black);
            pic.Apply();
            var big = Upscale(pic, 3);
            UnityEngine.Object.DestroyImmediate(pic);
            UnityEngine.Object.DestroyImmediate(img);
            UnityEngine.Object.DestroyImmediate(src);
            return (psnr, sharp, big);
        }

        /// Одна повёрнутая карта: игра против той же сцены ×4, уменьшенной усреднением. Сравнение в полосе вдоль контура.
        static (double psnr, Texture2D pic) EdgeTest(string code, float angle, int w, int h)
        {
            const int K = 4;
            int cw = Mathf.RoundToInt(TableScreen.HandCardW * 1.9f * h / 1080f), ch = Mathf.RoundToInt(cw * 1.3f);
            Texture2D Shot(int scale)
            {
                CardView.PixelScale = h * scale / 1080f;
                var full = RenderScene((cw + 40) * scale, h * scale, root => // узкая сцена: только вокруг карты
                {
                    var card = CardView.Create(root, code, true, TableScreen.HandCardW);
                    card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
                    card.anchoredPosition = Vector2.zero;
                    card.localRotation = Quaternion.Euler(0, 0, -angle);
                });
                var c = Crop(full, 20 * scale, (h * scale - ch * scale) / 2, cw * scale, ch * scale);
                UnityEngine.Object.DestroyImmediate(full);
                return c;
            }
            var game = Shot(1);
            var bigShot = Shot(K);
            // готовый кадр непрозрачен: альфа из буфера экрана не должна влиять на усреднение
            var px = bigShot.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            bigShot.SetPixels32(px);
            bigShot.Apply();
            var refTex = CardView.DownscaleReadable(bigShot, cw, ch);
            UnityEngine.Object.DestroyImmediate(bigShot);
            CardView.PixelScale = h / 1080f;

            // полоса вдоль контура: там, где яркость в эталоне резко меняется
            double se = 0; int n = 0;
            var pic = new Texture2D(cw * 2 + 4, ch, TextureFormat.RGBA32, false);
            for (int y = 1; y < ch - 1; y++)
            for (int x = 1; x < cw - 1; x++)
            {
                var e = refTex.GetPixel(x, y);
                var g = game.GetPixel(x, y);
                pic.SetPixel(x, y, g);
                pic.SetPixel(cw + 4 + x, y, e);
                double grad = Math.Abs(Lum(refTex.GetPixel(x + 1, y)) - Lum(refTex.GetPixel(x - 1, y))) + Math.Abs(Lum(refTex.GetPixel(x, y + 1)) - Lum(refTex.GetPixel(x, y - 1)));
                if (grad < .12) continue;
                double dr = g.r - e.r, dg = g.g - e.g, db = g.b - e.b;
                se += dr * dr + dg * dg + db * db; n += 3;
            }
            pic.Apply();
            var big = Upscale(pic, 3);
            UnityEngine.Object.DestroyImmediate(pic);
            UnityEngine.Object.DestroyImmediate(game);
            UnityEngine.Object.DestroyImmediate(refTex);
            double mse = se / Math.Max(1, n);
            return (mse <= 1e-12 ? 99 : 10 * Math.Log10(1 / mse), big);
        }

        static double Lum(Color c) => .299 * c.r + .587 * c.g + .114 * c.b;

        static double Lap(Func<(int, int), Color> at) =>
            4 * Lum(at((0, 0))) - Lum(at((1, 0))) - Lum(at((-1, 0))) - Lum(at((0, 1))) - Lum(at((0, -1)));

        static Texture2D Crop(Texture2D t, int x, int y, int w, int h)
        {
            x = Mathf.Clamp(x, 0, t.width - 1); y = Mathf.Clamp(y, 0, t.height - 1);
            w = Mathf.Min(w, t.width - x); h = Mathf.Min(h, t.height - y);
            var c = new Texture2D(w, h, TextureFormat.RGBA32, false);
            c.SetPixels(t.GetPixels(x, y, w, h));
            c.Apply();
            return c;
        }

        static Texture2D Upscale(Texture2D t, int k)
        {
            var o = new Texture2D(t.width * k, t.height * k, TextureFormat.RGBA32, false);
            var src = t.GetPixels();
            var dst = new Color[o.width * o.height];
            for (int y = 0; y < o.height; y++)
            for (int x = 0; x < o.width; x++)
                dst[y * o.width + x] = src[(y / k) * t.width + x / k];
            o.SetPixels(dst);
            o.Apply();
            return o;
        }
    }
}
