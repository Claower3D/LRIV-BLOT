using System;
using System.Collections;
using System.Collections.Generic;
using LrivBlot.Fx;
using LrivBlot.Net;
using LrivBlot.Table;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LrivBlot.Screens
{
    /// <summary>
    /// «Играть»: два шага на листаемых каруселях — сначала режим игры, затем ставка (вид фишек).
    /// Ставку списывает сервер при старте партии, за победу пары начисляет вдвое больше.
    /// </summary>
    public class PlayScreen : ScreenBase
    {
        class Mode { public string id, title, text, art; public bool ready; }
        class Stake { public long value; public string title, art; }

        static readonly Mode[] Modes =
        {
            new() { id = "bots", title = "Против ботов", text = "Вы и бот-партнёр\nпротив двух ботов", art = "mode-bots", ready = true },
            new() { id = "online", title = "Онлайн 2 на 2", text = "Живые соперники\nсо всего мира", art = "mode-online" },
            new() { id = "friend", title = "С другом", text = "Свой стол\nпо приглашению", art = "mode-friend" },
            new() { id = "tour", title = "Турнир", text = "Сетка пар\nи призовой фонд", art = "mode-tour" },
        };

        // должны совпадать с game.Stakes на сервере
        static readonly Stake[] Stakes =
        {
            new() { value = 0, title = "Тренировка", art = "stake-free" },
            new() { value = 500, title = "Красные", art = "stake-red" },
            new() { value = 2_000, title = "Зелёные", art = "stake-green" },
            new() { value = 10_000, title = "Чёрные", art = "stake-black" },
            new() { value = 50_000, title = "Золотые", art = "stake-yellow" },
        };

        /// последний выбор — чтобы «Играть» открывался на той же ставке
        static int lastStake = 0;

        RectTransform root, stepArea;
        Text title, subtitle, balance;
        Image[] stepDots = new Image[2];
        Carousel carousel;
        RectTransform playBtn;
        Text playNote;
        int step; // 0 — режим, 1 — ставка
        Mode mode;

        public override void Build(RectTransform r)
        {
            root = r;
            var plate = UI.Cover(r, Theme.Image("menu-plate"), "Velvet");
            plate.raycastTarget = false;
            var vignette = UI.Img(r, Theme.Radial(new Color(0, 0, 0, 0), new Color(0, 0, 0, .65f)), Color.white, "Vignette");
            vignette.rectTransform.Stretch();

            title = UI.Label(r, "", Theme.Display, 76, Theme.GoldHi);
            title.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -86), new Vector2(1200, 100));
            title.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .7f);
            subtitle = UI.Label(r, "", Theme.Body, 30, Theme.Muted);
            subtitle.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -156), new Vector2(1200, 44));

            // шаги «1 — 2»
            for (int i = 0; i < 2; i++)
            {
                stepDots[i] = UI.Img(r, Theme.Circle(), Theme.Gold, "Step" + i);
                stepDots[i].rectTransform.Place(new Vector2(.5f, 1), new Vector2(-14 + i * 28, -196), new Vector2(14, 14));
            }

            stepArea = UI.Node("Step", r).Stretch(0, 232, 0, 212);

            var back = UI.Btn(r, "‹ Назад", Back, UI.BtnStyle.Dark, 30);
            ((RectTransform)back.transform).Place(new Vector2(0, 1), new Vector2(40, -40), new Vector2(210, 76), new Vector2(0, 1));

            // баланс
            var bal = UI.Node("Balance", r);
            bal.Place(new Vector2(1, 1), new Vector2(-40, -40), new Vector2(330, 76), new Vector2(1, 1));
            var balBg = UI.Img(bal, Theme.RoundRect(38), new Color(0, 0, 0, .55f), "Bg");
            balBg.rectTransform.Stretch();
            var balFrame = UI.Img(bal, Theme.RoundFrame(38, 2), Theme.Gold, "Frame");
            balFrame.rectTransform.Stretch();
            var chip = UI.Img(bal, Theme.Chip("yellow"), Color.white, "Chip");
            chip.rectTransform.Place(new Vector2(0, .5f), new Vector2(44, 2), new Vector2(64, 52));
            balance = UI.Label(bal, "", Theme.BodyBold, 32, Theme.GoldHi, TextAnchor.MiddleLeft);
            balance.rectTransform.Stretch(88, 0, 18, 0);

            // кнопка «Играть» (на шаге ставки)
            playBtn = UI.Node("Play", r);
            playBtn.Place(new Vector2(.5f, 0), new Vector2(0, 56), new Vector2(520, 147), new Vector2(.5f, 0));
            var playImg = UI.Img(playBtn, Theme.Image("menu-btn-play"), Color.white, "Button");
            playImg.rectTransform.Stretch();
            playImg.raycastTarget = true;
            PressFx.Add(playBtn.gameObject, StartGame);
            playNote = UI.Label(r, "", Theme.Body, 26, Theme.Muted);
            playNote.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(1100, 36));

            ShowModes(false);
            StartCoroutine(Api.RefreshMe(UpdateBalance));
        }

        void UpdateBalance()
        {
            if (!balance) return;
            balance.text = Api.Me != null ? FormatChips(Api.Me.chips) : "Гость";
            if (step == 1) carousel.Refresh();
        }

        public static string FormatChips(long v) => v.ToString("#,0").Replace(',', ' ').Replace(' ', ' ');

        void SetStep(int s)
        {
            step = s;
            for (int i = 0; i < 2; i++) stepDots[i].color = i == s ? Theme.GoldHi : new Color(Theme.Gold.r, Theme.Gold.g, Theme.Gold.b, .35f);
            playBtn.gameObject.SetActive(s == 1);
            playNote.gameObject.SetActive(s == 1);
        }

        void Back()
        {
            Sfx.Play("tap", .6f);
            if (step == 1) ShowModes(true);
            else App.Show<MenuScreen>();
        }

        // ---------- Шаг 1: режим ----------

        void ShowModes(bool animate)
        {
            SetStep(0);
            title.text = "Выберите режим";
            subtitle.text = "Листайте и нажмите на стол, за который хотите сесть";
            int start = mode != null ? Array.IndexOf(Modes, mode) : 0;
            BuildCarousel(Modes.Length, start, animate ? -1 : 0, (tile, i) => BuildModeTile(tile, Modes[i]), i =>
            {
                var m = Modes[i];
                if (!m.ready) { App.Toast($"«{m.title}» откроется совсем скоро"); return; }
                mode = m;
                ShowStakes(true);
            });
        }

        void BuildModeTile(RectTransform tile, Mode m)
        {
            var art = UI.Img(tile, Theme.Image(m.art), Color.white, "Art");
            art.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -52), new Vector2(410, 300), new Vector2(.5f, 1));
            var t = UI.Label(tile, m.title, Theme.Display, 50, Theme.GoldHi);
            t.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 170), new Vector2(420, 70));
            t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .8f);
            var d = UI.Label(tile, m.text, Theme.Body, 27, Theme.Text);
            d.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 92), new Vector2(400, 80));
            if (!m.ready)
            {
                art.color = new Color(.55f, .5f, .5f, 1);
                Ribbon(tile, "Скоро");
            }
            else
            {
                var go = UI.Label(tile, "Выбрать ›", Theme.BodyBold, 28, Theme.Gold);
                go.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 42), new Vector2(400, 40));
            }
        }

        static void Ribbon(RectTransform tile, string text)
        {
            var rib = UI.Img(tile, Theme.RoundRect(22), Theme.Ruby, "Ribbon");
            rib.rectTransform.Place(new Vector2(1, 1), new Vector2(-34, -40), new Vector2(170, 48), new Vector2(1, 1));
            rib.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .6f);
            var f = UI.Img(rib.rectTransform, Theme.RoundFrame(22, 2), Theme.GoldHi, "Frame");
            f.rectTransform.Stretch();
            var l = UI.Label(rib.rectTransform, text, Theme.BodyBold, 26, Theme.GoldHi);
            l.rectTransform.Stretch();
        }

        // ---------- Шаг 2: ставка ----------

        void ShowStakes(bool animate)
        {
            SetStep(1);
            title.text = "Выберите фишки";
            subtitle.text = $"{mode.title} · партия до 355 · победа приносит вдвое больше ставки";
            int start = Mathf.Clamp(lastStake, 0, Stakes.Length - 1);
            BuildCarousel(Stakes.Length, start, animate ? 1 : 0, (tile, i) => BuildStakeTile(tile, Stakes[i]), i =>
            {
                if (i != carousel.Index) return;
                StartGame();
            });
            carousel.onChanged = i => { lastStake = i; UpdatePlayNote(); };
            UpdatePlayNote();
        }

        string StakeProblem(Stake s)
        {
            if (s.value == 0) return null;
            if (Api.Me == null) return "Войдите в аккаунт, чтобы играть на фишки";
            if (Api.Me.chips < s.value) return "Не хватает фишек: пополните в разделе «Фишки» на сайте";
            return null;
        }

        void BuildStakeTile(RectTransform tile, Stake s)
        {
            var art = UI.Img(tile, Theme.Image(s.art), Color.white, "Art");
            art.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -58), new Vector2(360, 300), new Vector2(.5f, 1));
            var t = UI.Label(tile, s.title, Theme.Display, 44, Theme.GoldHi);
            t.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 205), new Vector2(420, 60));
            var amount = UI.Label(tile, s.value == 0 ? "Без ставки" : "Ставка " + FormatChips(s.value), Theme.BodyBold, 34, Theme.Text);
            amount.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 140), new Vector2(420, 50));
            var prize = UI.Label(tile, s.value == 0 ? "Без выигрыша, просто игра" : $"Выигрыш <color=#fff1bd><b>{FormatChips(s.value * 2)}</b></color>", Theme.Body, 28, Theme.Muted);
            prize.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 88), new Vector2(420, 44));
            if (StakeProblem(s) != null)
            {
                art.color = new Color(.5f, .45f, .45f, 1);
                Ribbon(tile, Api.Me == null ? "Вход" : "Мало фишек");
            }
        }

        void UpdatePlayNote()
        {
            if (carousel == null || step != 1) return;
            var s = Stakes[carousel.Index];
            var problem = StakeProblem(s);
            playNote.text = problem ?? (s.value == 0 ? "Партия без ставки — фишки не тратятся" : $"При старте спишется {FormatChips(s.value)}, за победу получите {FormatChips(s.value * 2)}");
            playNote.color = problem != null ? Theme.Hex("#ffb4be") : Theme.Muted;
            playBtn.GetComponentInChildren<Image>().color = problem != null ? new Color(.55f, .55f, .55f, 1) : Color.white;
        }

        void StartGame()
        {
            if (step != 1 || carousel == null) return;
            var s = Stakes[carousel.Index];
            var problem = StakeProblem(s);
            if (problem != null)
            {
                App.Toast(problem);
                if (Api.Me == null) App.Show<LoginScreen>();
                return;
            }
            Sfx.Play("chime", .7f);
            TableScreen.Stake = s.value;
            App.Show<TableScreen>();
        }

        // ---------- Карусель ----------

        void BuildCarousel(int count, int start, int slideFrom, Action<RectTransform, int> fill, Action<int> pick)
        {
            var old = carousel ? (RectTransform)carousel.transform : null;
            var node = UI.Node("Carousel", stepArea).Stretch();
            carousel = node.gameObject.AddComponent<Carousel>();
            carousel.Build(count, start, fill, pick);
            if (old != null) StartCoroutine(SwapOut(old, slideFrom));
            if (slideFrom != 0) StartCoroutine(SlideIn(node, slideFrom));
            Sfx.Play("whoosh", .35f);
        }

        IEnumerator SlideIn(RectTransform rt, int dir)
        {
            var g = rt.Group();
            yield return Anim.Run(.38f, k =>
            {
                if (!rt) return;
                rt.anchoredPosition = new Vector2(dir * 420 * (1 - k), 0);
                g.alpha = k;
            }, Ease.OutCubic);
        }

        IEnumerator SwapOut(RectTransform rt, int dir)
        {
            var g = rt.Group();
            g.blocksRaycasts = false;
            yield return Anim.Run(.28f, k =>
            {
                if (!rt) return;
                rt.anchoredPosition = new Vector2(-dir * 420 * k, 0);
                g.alpha = 1 - k;
            }, Ease.InCubic);
            if (rt) Destroy(rt.gameObject);
        }
    }

    /// <summary>
    /// Листаемая карусель плиток с примагничиванием к центру. Центральная плитка крупнее
    /// и подсвечена; нажатие на боковую прокручивает к ней, на центральную — выбирает.
    /// </summary>
    public class Carousel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        const float TileW = 460, TileH = 620, Spacing = 500;

        public int Index => Mathf.Clamp(Mathf.RoundToInt(pos), 0, count - 1);
        public Action<int> onChanged;

        readonly List<RectTransform> tiles = new();
        readonly List<Image> glows = new();
        Action<RectTransform, int> fill;
        Action<int> pick;
        int count, lastIndex = -1;
        float pos, target, velocity;
        bool dragging, moved;
        float dragStartX, dragStartPos;
        RectTransform rt;
        Image[] dots;

        public void Build(int n, int start, Action<RectTransform, int> fill, Action<int> pick)
        {
            rt = (RectTransform)transform;
            count = n;
            this.fill = fill;
            this.pick = pick;
            pos = target = start;

            // ловит перетаскивание по всей ширине
            var hit = gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);

            var frame = Theme.ImageSliced("play-tile", new Vector4(90, 90, 90, 90));
            var frameOn = Theme.ImageSliced("play-tile-on", new Vector4(90, 90, 90, 90));
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var tile = UI.Node("Tile" + i, rt);
                tile.Place(new Vector2(.5f, .5f), Vector2.zero, new Vector2(TileW, TileH));
                var glow = UI.Img(tile, frameOn, Color.white, "Glow");
                glow.type = Image.Type.Sliced;
                glow.pixelsPerUnitMultiplier = 1.2f;
                glow.rectTransform.Stretch(-14, -14, -14, -14);
                var bg = UI.Img(tile, frame, Color.white, "Frame");
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1.2f;
                bg.rectTransform.Stretch();
                bg.raycastTarget = true;
                var content = UI.Node("Content", tile).Stretch();
                fill(content, i);
                var btn = tile.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => Tap(idx));
                // перетаскивание с плитки передаём карусели
                var fwd = tile.gameObject.AddComponent<DragForward>();
                fwd.target = this;
                tiles.Add(tile);
                glows.Add(glow);
            }

            // стрелки
            Arrow("‹", -1);
            Arrow("›", 1);

            // точки
            dots = new Image[n];
            for (int i = 0; i < n; i++)
            {
                dots[i] = UI.Img(rt, Theme.Circle(), Theme.Gold, "Dot" + i);
                dots[i].rectTransform.Place(new Vector2(.5f, 0), new Vector2((i - (n - 1) / 2f) * 30, -8), new Vector2(14, 14));
            }
            Layout();
        }

        void Arrow(string glyph, int dir)
        {
            var b = UI.Btn(rt, glyph, () => Go(Index + dir), UI.BtnStyle.Dark, 64);
            var brt = (RectTransform)b.transform;
            brt.Place(new Vector2(dir < 0 ? 0 : 1, .5f), new Vector2(dir * -110, 0), new Vector2(110, 110));
            b.GetComponent<Image>().sprite = Theme.Circle();
            b.GetComponent<Image>().type = Image.Type.Simple;
            var ring = UI.Img(brt, Theme.RoundFrame(55, 3), Theme.Gold, "Ring");
            ring.rectTransform.Stretch();
            b.GetComponentInChildren<Text>().rectTransform.anchoredPosition = new Vector2(0, 6);
        }

        public void Refresh()
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                var c = tiles[i].Find("Content");
                ((Transform)c).Clear();
                StartCoroutine(Refill((RectTransform)c, i));
            }
        }

        IEnumerator Refill(RectTransform c, int i)
        {
            yield return null; // дождаться удаления старого содержимого
            if (c) fill(c, i);
        }

        void Tap(int i)
        {
            if (moved) return;
            Sfx.Play("tap", .6f);
            if (i != Index) Go(i);
            else pick?.Invoke(i);
        }

        public void Go(int i)
        {
            target = Mathf.Clamp(i, 0, count - 1);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            dragging = true;
            moved = false;
            dragStartX = e.position.x;
            dragStartPos = pos;
            velocity = 0;
        }

        public void OnDrag(PointerEventData e)
        {
            float scale = rt.lossyScale.x > 0 ? rt.lossyScale.x : 1;
            float dx = (e.position.x - dragStartX) / scale;
            if (Mathf.Abs(dx) > 18) moved = true;
            float np = dragStartPos - dx / Spacing;
            // упругие края
            if (np < 0) np *= .35f;
            if (np > count - 1) np = count - 1 + (np - (count - 1)) * .35f;
            velocity = (np - pos) / Mathf.Max(Time.unscaledDeltaTime, .001f);
            pos = target = np;
            Layout();
        }

        public void OnEndDrag(PointerEventData e)
        {
            dragging = false;
            float fling = Mathf.Clamp(velocity * .18f, -1.5f, 1.5f);
            target = Mathf.Clamp(Mathf.Round(pos + fling), 0, count - 1);
            StartCoroutine(ResetMoved());
        }

        IEnumerator ResetMoved()
        {
            yield return null;
            moved = false;
        }

        void Update()
        {
            if (!dragging && Mathf.Abs(pos - target) > .0005f)
            {
                pos = Mathf.Lerp(pos, target, 1 - Mathf.Exp(-12f * Time.unscaledDeltaTime));
                Layout();
            }
            else if (!dragging && pos != target)
            {
                pos = target;
                Layout();
            }
            // центральная плитка чуть «дышит» свечением
            if (glows.Count > 0)
            {
                float pulse = .75f + .25f * Mathf.Sin(Time.unscaledTime * 2.4f);
                for (int i = 0; i < glows.Count; i++)
                {
                    float near = Mathf.Clamp01(1 - Mathf.Abs(i - pos));
                    glows[i].color = new Color(1, 1, 1, near * pulse);
                }
            }
        }

        void Layout()
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                float d = i - pos;
                float ad = Mathf.Abs(d);
                var t = tiles[i];
                t.anchoredPosition = new Vector2(d * Spacing - Mathf.Sign(d) * Mathf.Max(0, ad - 1) * 90, -Mathf.Min(ad, 1.5f) * 18);
                float s = Mathf.Lerp(1f, .8f, Mathf.Clamp01(ad));
                t.localScale = Vector3.one * s;
                t.localRotation = Quaternion.Euler(0, 0, -Mathf.Clamp(d, -1.5f, 1.5f) * 2.5f);
                var g = t.Group();
                g.alpha = Mathf.Lerp(1f, .55f, Mathf.Clamp01(ad)) * Mathf.Clamp01(2.6f - ad);
            }
            // центральная поверх соседних
            var order = new List<int>();
            for (int i = 0; i < tiles.Count; i++) order.Add(i);
            order.Sort((a, b) => Mathf.Abs(b - pos).CompareTo(Mathf.Abs(a - pos)));
            foreach (var i in order) tiles[i].SetAsLastSibling();
            int idx = Index;
            if (dots != null)
                for (int i = 0; i < dots.Length; i++)
                {
                    dots[i].color = i == idx ? Theme.GoldHi : new Color(Theme.Gold.r, Theme.Gold.g, Theme.Gold.b, .35f);
                    dots[i].rectTransform.sizeDelta = Vector2.one * (i == idx ? 18 : 12);
                    dots[i].transform.SetAsLastSibling();
                }
            if (idx != lastIndex)
            {
                if (lastIndex >= 0) Sfx.Play("tap", .25f);
                lastIndex = idx;
                onChanged?.Invoke(idx);
            }
        }
    }

    /// Передаёт перетаскивание с плитки (кнопки) карусели, чтобы листать можно было и пальцем по плитке.
    public class DragForward : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Carousel target;
        public void OnBeginDrag(PointerEventData e) => target.OnBeginDrag(e);
        public void OnDrag(PointerEventData e) => target.OnDrag(e);
        public void OnEndDrag(PointerEventData e) => target.OnEndDrag(e);
    }
}
