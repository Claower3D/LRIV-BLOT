using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LrivBlot.Net;
using LrivBlot.Screens;
using UnityEngine;
using UnityEngine.UI;

namespace LrivBlot.Table
{
    /// <summary>
    /// Игровой стол: игрок внизу (место 0), партнёр сверху (2), соперники слева (1) и справа (3).
    /// Экран ничего не решает сам — он рисует состояние от сервера и отправляет действия игрока.
    /// </summary>
    public class TableScreen : ScreenBase
    {
        /// ставка, выбранная на экране «Играть» (0 — тренировка)
        public static long Stake;

        public const float HandCardW = 150, TrickCardW = 126, BackCardW = 64;
        public const float HandY = 176; // центр веера над нижней планкой рамки

        // где на столе лежат карты каждого места (от центра)
        static readonly Vector2[] TrickSlot = { new(0, -95), new(-175, 15), new(0, 125), new(175, 15) };
        static readonly float[] TrickRot = { 0, -8, 3, 8 };

        RectTransform root, tableArea, handArea, trickArea, panelArea;
        RectTransform[] plates = new RectTransform[4];
        Text[] plateNames = new Text[4], bubbles = new Text[4];
        Image[] plateGlow = new Image[4];
        RectTransform[] backs = new RectTransform[4];
        Text scoreText, contractText, hintText;
        Image contractSuit;
        Button contraBtn, kananchBtn;
        bool kananchOpen;            // панель кананча вне очереди открыта
        string bidKind = "normal";   // normal | capot | kananch

        GameSocket socket;
        StateMsg state;
        readonly Dictionary<string, RectTransform> trickCards = new();
        bool waitingForServer;
        bool comboShown;

        // выбор в базаре
        int bidValue;
        string bidTrump = "H";

        public override void Build(RectTransform r)
        {
            root = r;
            socket = App.Socket;

            // фон стола: бархат с золотой надписью на весь экран + рамка, которая тянется по краям
            var velvet = UI.Cover(r, Theme.Image("table-velvet"), "Velvet");
            velvet.raycastTarget = false;
            const float framePx = 1441f / 1080f; // исходник рамки — 1441 px в высоту экрана
            var frame = UI.Img(r, Theme.ImageSliced("table-frame", new Vector4(270, 270, 270, 270)), Color.white, "Frame");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = framePx;
            frame.rectTransform.Stretch();
            var gem = UI.Img(r, Theme.Image("table-frame-gem"), Color.white, "FrameGem");
            gem.rectTransform.Place(new Vector2(.5f, 0), Vector2.zero, new Vector2(230, 125) / framePx, new Vector2(.5f, 0));

            tableArea = UI.Node("TableArea", r).Stretch();

            trickArea = UI.Node("Trick", tableArea);
            trickArea.Place(new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(10, 10));

            BuildSeats();
            BuildHud();

            handArea = UI.Node("Hand", r);
            handArea.Place(new Vector2(.5f, 0), new Vector2(0, HandY), new Vector2(10, 10));
            hintText = UI.Label(r, "", Theme.BodyBold, 30, Theme.GoldHi);
            hintText.rectTransform.Place(new Vector2(.5f, 0), new Vector2(0, 300), new Vector2(900, 48));

            panelArea = UI.Node("Panels", r).Stretch();

            contraBtn = UI.Btn(r, "Контра!", () => { socket.Contra(); contraBtn.gameObject.SetActive(false); }, UI.BtnStyle.Gold, 34);
            ((RectTransform)contraBtn.transform).Place(new Vector2(1, 0), new Vector2(-40, 330), new Vector2(260, 92), new Vector2(1, .5f));
            contraBtn.gameObject.SetActive(false);

            // кананч можно объявить вне очереди
            kananchBtn = UI.Btn(r, "Кананч", () => { kananchOpen = true; bidKind = "kananch"; panelArea.Clear(); ShowBidPanel(state); }, UI.BtnStyle.Dark, 30);
            ((RectTransform)kananchBtn.transform).Place(new Vector2(1, 0), new Vector2(-40, 440), new Vector2(260, 84), new Vector2(1, .5f));
            kananchBtn.gameObject.SetActive(false);

            socket.OnState += OnState;
            socket.OnError += OnError;
            socket.OnDisconnected += OnDisconnected;
            StartCoroutine(Connect());
        }

        void OnDestroy()
        {
            if (socket == null) return;
            socket.OnState -= OnState;
            socket.OnError -= OnError;
            socket.OnDisconnected -= OnDisconnected;
            socket.Close();
        }

        IEnumerator Connect()
        {
            ShowMessage("Подключаемся к столу…", null);
            var task = socket.Connect(Api.GameSocketUrl());
            while (!task.IsCompleted) yield return null;
            if (!task.Result)
            {
                ShowMessage("Не удалось подключиться к серверу.\nПроверьте интернет.", "Попробовать снова", () => StartCoroutine(Connect()));
            }
        }

        // ---------- Места игроков ----------

        void BuildSeats()
        {
            var anchors = new[] { new Vector2(0, 0), new Vector2(0, .5f), new Vector2(.5f, 1), new Vector2(1, .5f) };
            var pos = new[] { new Vector2(150, 70), new Vector2(150, 150), new Vector2(0, -70), new Vector2(-150, 150) };
            for (int s = 0; s < 4; s++)
            {
                var plate = UI.Node("Seat" + s, root);
                plate.Place(anchors[s], pos[s], new Vector2(250, 78));
                plateGlow[s] = UI.Img(plate, Theme.RoundRect(39), new Color(Theme.Gold.r, Theme.Gold.g, Theme.Gold.b, .0f), "Glow");
                plateGlow[s].rectTransform.Stretch(-8, -8, -8, -8);
                var bg = UI.Img(plate, Theme.RoundRect(39), new Color(0, 0, 0, .6f), "Bg");
                bg.rectTransform.Stretch();
                var frame = UI.Img(plate, Theme.RoundFrame(39, 2), s % 2 == 0 ? Theme.Gold : Theme.Hex("#8a8a8a"), "Frame");
                frame.rectTransform.Stretch();
                plateNames[s] = UI.Label(plate, "", Theme.BodyBold, 30, Theme.Text);
                plateNames[s].rectTransform.Stretch(14, 4, 14, 4);
                plates[s] = plate;

                // пузырь с репликой базара
                var bubble = UI.Img(root, Theme.RoundRect(30), Theme.Ivory, "Bubble" + s);
                var bubbleOffset = s switch { 0 => new Vector2(0, 80), 1 => new Vector2(0, 80), 2 => new Vector2(0, -80), _ => new Vector2(0, 80) };
                bubble.rectTransform.Place(anchors[s], pos[s] + bubbleOffset, new Vector2(220, 64));
                bubbles[s] = UI.Label(bubble.rectTransform, "", Theme.BodyBold, 30, Theme.Ink);
                bubbles[s].rectTransform.Stretch(10, 2, 10, 2);
                bubble.gameObject.SetActive(false);

                if (s != 0)
                {
                    backs[s] = UI.Node("Backs" + s, root);
                    var backOffset = s switch { 1 => new Vector2(110, -100), 2 => new Vector2(330, -70), _ => new Vector2(-110, -100) };
                    var anchor = anchors[s];
                    backs[s].Place(anchor, pos[s] + backOffset, new Vector2(10, 10));
                }
            }
        }

        void BuildHud()
        {
            var score = UI.Panel(root, "Score", 28);
            score.Place(new Vector2(0, 1), new Vector2(24, -24), new Vector2(330, 130), new Vector2(0, 1));
            scoreText = UI.Label(score, "", Theme.BodyBold, 30, Theme.Text);
            scoreText.rectTransform.Stretch(16, 8, 16, 8);

            var menu = UI.Btn(root, "Меню", Leave, UI.BtnStyle.Dark, 30);
            ((RectTransform)menu.transform).Place(new Vector2(1, 1), new Vector2(-24, -24), new Vector2(170, 72), new Vector2(1, 1));

            var contract = UI.Panel(root, "Contract", 28);
            contract.Place(new Vector2(1, 1), new Vector2(-24, -112), new Vector2(330, 110), new Vector2(1, 1));
            contractSuit = UI.Img(contract, Theme.Suit('H'), Theme.SuitRed, "Suit");
            contractSuit.rectTransform.Place(new Vector2(0, .5f), new Vector2(60, 0), new Vector2(64, 64));
            var suitBg = UI.Img(contract, Theme.Circle(), Theme.Ivory, "SuitBg");
            suitBg.rectTransform.Place(new Vector2(0, .5f), new Vector2(60, 0), new Vector2(84, 84));
            suitBg.transform.SetSiblingIndex(contractSuit.transform.GetSiblingIndex());
            contractText = UI.Label(contract, "", Theme.BodyBold, 28, Theme.Text, TextAnchor.MiddleLeft);
            contractText.rectTransform.Stretch(116, 6, 12, 6);
            contract.gameObject.SetActive(false);
        }

        void Leave()
        {
            socket.Close();
            App.Show<MenuScreen>();
        }

        // ---------- Состояние от сервера ----------

        void OnState(StateMsg s)
        {
            var prev = state;
            state = s;
            waitingForServer = false;
            panelArea.Clear();

            if (s.balance > 0 && Api.Me != null) Api.Me.chips = s.balance;
            if (s.phase == "lobby")
            {
                if (!startRefused) socket.StartMatch(Api.Target, Stake);
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                var p = s.players[i];
                plateNames[i].text = i == 0 ? (p.name + " (вы)") : p.bot && i == 2 ? p.name + " · партнёр" : p.name;
                bool turn = (s.phase == "bidding" || s.phase == "play") && s.turn == i;
                plateGlow[i].color = new Color(Theme.Gold.r, Theme.Gold.g, Theme.Gold.b, turn ? .9f : 0f);
                if (i != 0) RenderBacks(i, p.cards);
            }

            scoreText.text = $"Мы <color=#fff1bd><b>{s.scores[0]}</b></color>   Они <color=#fff1bd><b>{s.scores[1]}</b></color>\n<size=24><color=#c6a888>партия до {s.target}{(s.stake > 0 ? " · ставка " + PlayScreen.FormatChips(s.stake) : "")}</color></size>";

            RenderContract(s);
            RenderBubbles(s);
            RenderHand(s, prev);
            RenderTrick(s);

            contraBtn.gameObject.SetActive(s.legal != null && s.legal.canContra);
            bool myBidTurn = s.phase == "bidding" && s.legal != null && s.legal.minBid + s.legal.capotBid > 0;
            bool canKananch = s.phase == "bidding" && s.legal != null && s.legal.kananchBid > 0;
            if (!canKananch) kananchOpen = false;
            kananchBtn.gameObject.SetActive(canKananch && !myBidTurn && !kananchOpen);
            if (s.@event != null && s.@event.kind == "redeal")
                App.Toast(s.@event.reason == "sevens" ? "Четыре семёрки — пересдача" : "Все спасовали — пересдача");
            hintText.text = s.phase == "play" && s.turn == 0 ? "Ваш ход" : "";

            if (s.phase == "play" && !comboShown && s.combos != null && s.combos.Length > 0)
            {
                comboShown = true;
                AnnounceCombos(s);
            }
            if (s.@event != null && s.@event.kind == "deal") comboShown = false;

            if (s.phase == "bidding")
            {
                if (s.legal.canRecontra) ShowRecontra(s);
                else if (s.legal.minBid + s.legal.capotBid > 0 || (kananchOpen && s.legal.kananchBid > 0)) ShowBidPanel(s);
            }
            else if (s.phase == "done" && s.result != null && s.result.score != null && s.result.score.Length == 2) ShowResult(s);
            else if (s.phase == "match_end") ShowMatchEnd(s);
        }

        bool startRefused;

        void OnError(string message)
        {
            waitingForServer = false;
            if (state == null || state.phase == "lobby" || state.phase == "match_end")
            {
                // сервер не начал партию (например, не хватает фишек на ставку)
                startRefused = true;
                ShowMessage(message, "Другая ставка", () => { socket.Close(); App.Show<PlayScreen>(); });
                return;
            }
            App.Toast(message);
        }

        void OnDisconnected() =>
            ShowMessage("Связь с сервером потеряна.", "Начать заново", () => StartCoroutine(Connect()));

        // ---------- Отрисовка ----------

        void RenderBacks(int seat, int count)
        {
            var area = backs[seat];
            if (area == null) return;
            if (area.childCount == count) return;
            area.Clear();
            bool vertical = seat != 2;
            for (int i = 0; i < count; i++)
            {
                var b = CardView.Create(area, null, false, BackCardW);
                float off = (i - (count - 1) / 2f) * 22;
                b.anchoredPosition = vertical ? new Vector2(0, -off) : new Vector2(off, 0);
                b.localRotation = Quaternion.Euler(0, 0, vertical ? 90 : 0);
            }
        }

        void RenderContract(StateMsg s)
        {
            var panel = contractText.transform.parent.gameObject;
            bool has = s.contract != null && s.contract.Has && s.phase != "lobby";
            panel.SetActive(has);
            if (!has) return;
            var c = s.contract;
            bool suit = c.trump.Length == 1;
            contractSuit.gameObject.SetActive(suit);
            if (suit)
            {
                contractSuit.sprite = Theme.Suit(c.trump[0]);
                contractSuit.color = Theme.SuitColor(c.trump[0]);
            }
            string value = KindName(c.kind, c.value);
            string game = suit ? "" : " " + UI.SuitName(c.trump);
            string dbl = c.@double == 1 ? "  <color=#ff8a9a>контра</color>" : c.@double == 2 ? "  <color=#ff8a9a>реконтра</color>" : "";
            string who = c.seat % 2 == 0 ? "у нас" : "у них";
            contractText.text = $"<size=40><b>{value}</b></size>{game}{dbl}\n<size=24><color=#c6a888>{s.players[c.seat].name} · {who}</color></size>";
        }

        static string KindName(string kind, int value) => kind switch
        {
            "capot" => "Капут " + value,
            "kananch" => "Кананч " + value,
            _ => value.ToString()
        };

        void RenderBubbles(StateMsg s)
        {
            for (int i = 0; i < 4; i++) bubbles[i].transform.parent.gameObject.SetActive(false);
            if (s.phase != "bidding" || s.bids == null) return;
            foreach (var b in s.bids)
            {
                string text = b.action switch
                {
                    "pass" => "Пас",
                    "contra" => "Контра!",
                    "recontra" => "Реконтра!",
                    _ => KindName(b.kind, b.value) + " " + UI.SuitName(b.trump)
                };
                bubbles[b.seat].text = text;
                bubbles[b.seat].transform.parent.gameObject.SetActive(true);
            }
        }

        void RenderHand(StateMsg s, StateMsg prev)
        {
            handArea.Clear();
            var hand = SortHand(s.hand ?? new string[0]);
            var legal = new HashSet<string>(s.legal?.cards ?? new string[0]);
            bool myPlay = s.phase == "play" && s.turn == 0;
            int n = hand.Length;
            float spacing = Mathf.Min(118, 1000f / Mathf.Max(1, n));
            bool newDeal = s.@event != null && s.@event.kind == "deal";
            for (int i = 0; i < n; i++)
            {
                string code = hand[i];
                var card = CardView.Create(handArea, code, true, HandCardW);
                float off = i - (n - 1) / 2f;
                bool canPlay = myPlay && legal.Contains(code);
                var target = new Vector2(off * spacing, -Mathf.Abs(off) * Mathf.Abs(off) * 3 + (canPlay ? 26 : 0));
                card.localRotation = Quaternion.Euler(0, 0, -off * 2.2f);
                var img = card.GetComponent<Image>();
                if (myPlay && !canPlay) Dim(card);
                if (canPlay)
                {
                    img.raycastTarget = true;
                    var btn = card.gameObject.AddComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    string c = code;
                    btn.onClick.AddListener(() => PlayCard(c));
                }
                if (newDeal)
                {
                    card.anchoredPosition = new Vector2(0, 520);
                    card.localScale = Vector3.one * .6f;
                    StartCoroutine(DelayedMove(card, target, .06f * i, .35f));
                }
                else card.anchoredPosition = target;
            }
        }

        /// Карты в руке — от младшей к старшей: 7, 8, 9, 10, В, Д, К, Т; одинаковые — по мастям.
        static string[] SortHand(string[] hand)
        {
            const string ranks = "789TJQKA", suits = "SHDC";
            var list = new List<string>(hand);
            list.Sort((a, b) =>
            {
                int r = ranks.IndexOf(a[0]).CompareTo(ranks.IndexOf(b[0]));
                return r != 0 ? r : suits.IndexOf(a[a.Length - 1]).CompareTo(suits.IndexOf(b[b.Length - 1]));
            });
            return list.ToArray();
        }

        static void Dim(RectTransform card)
        {
            foreach (var g in card.GetComponentsInChildren<Graphic>())
                g.color = Color.Lerp(g.color, new Color(.35f, .3f, .3f, g.color.a), .5f);
        }

        IEnumerator DelayedMove(RectTransform rt, Vector2 to, float delay, float dur)
        {
            yield return new WaitForSeconds(delay);
            yield return Tween.Move(rt, to, dur, float.NaN, 1f);
        }

        void PlayCard(string code)
        {
            if (waitingForServer || state == null || state.phase != "play" || state.turn != 0) return;
            waitingForServer = true;
            socket.Play(code);
        }

        void RenderTrick(StateMsg s)
        {
            var ev = s.@event;
            PlayedMsg[] show;
            if (ev != null && ev.kind == "trick")
            {
                // взятку забирает победитель — карты улетают к нему
                int w = ev.seat;
                var from = new List<RectTransform>(trickCards.Values);
                trickCards.Clear();
                foreach (var rt in from) StartCoroutine(Collect(rt, w));
                return;
            }
            if (ev != null && ev.kind == "play" && (s.trick == null || s.trick.Length == 0) && s.lastTrick != null && s.lastTrick.Length == 4)
                show = s.lastTrick; // четвёртая карта — взятка ещё лежит на столе
            else
                show = s.trick ?? new PlayedMsg[0];

            var keep = new HashSet<string>(show.Select(p => p.card));
            foreach (var k in trickCards.Keys.ToList())
            {
                if (keep.Contains(k)) continue;
                if (trickCards[k] != null) Destroy(trickCards[k].gameObject);
                trickCards.Remove(k);
            }
            foreach (var p in show)
            {
                if (trickCards.ContainsKey(p.card)) continue;
                var card = CardView.Create(trickArea, p.card, true, TrickCardW);
                trickCards[p.card] = card;
                card.anchoredPosition = SeatOrigin(p.seat);
                card.localScale = Vector3.one * (p.seat == 0 ? 1.15f : .6f);
                StartCoroutine(Tween.Move(card, TrickSlot[p.seat], .28f, TrickRot[p.seat], 1f));
            }
        }

        /// Откуда прилетает карта места (в координатах центра стола).
        static Vector2 SeatOrigin(int seat) => seat switch
        {
            0 => new Vector2(0, -420),
            1 => new Vector2(-760, 0),
            2 => new Vector2(0, 420),
            _ => new Vector2(760, 0)
        };

        IEnumerator Collect(RectTransform rt, int winner)
        {
            yield return Tween.Move(rt, SeatOrigin(winner) * .8f, .35f, 0, .5f);
            if (rt != null) Destroy(rt.gameObject);
        }

        void AnnounceCombos(StateMsg s)
        {
            var parts = new List<string>();
            foreach (var c in s.combos)
            {
                bool counts = s.comboTeam == c.seat % 2;
                string kind = c.kind switch { "terz" => "терц", "fifty" => "50", "hundred" => "100", "four" => "четвёрка", _ => c.kind };
                parts.Add($"{s.players[c.seat].name}: {kind} {c.points}{(counts ? "" : " (не засчитан)")}");
            }
            if (s.belaSeats != null)
                foreach (var b in s.belaSeats) parts.Add($"{s.players[b].name}: блот-реблот 20");
            if (parts.Count > 0) App.Toast(string.Join("   ·   ", parts), 3.5f);
        }

        // ---------- Панели ----------

        void ShowBidPanel(StateMsg s)
        {
            var L = s.legal;
            bool myTurn = L.minBid + L.capotBid > 0;
            if (!myTurn) bidKind = "kananch";
            int MinFor(string k) => k == "capot" ? L.capotBid : k == "kananch" ? L.kananchBid : L.minBid;
            if (MinFor(bidKind) == 0) bidKind = L.minBid > 0 ? "normal" : L.capotBid > 0 ? "capot" : "kananch";
            int min = MinFor(bidKind);
            if (bidValue < min || bidValue > L.maxBid) bidValue = min;

            var p = UI.Panel(panelArea, "BidPanel", 32);
            p.Place(new Vector2(.5f, 0), new Vector2(0, 420), new Vector2(1200, 230));

            // число
            var minus = UI.Btn(p, "−", () => { bidValue = Mathf.Max(min, bidValue - 1); Refresh(); }, UI.BtnStyle.Ghost, 44);
            ((RectTransform)minus.transform).Place(new Vector2(0, 1), new Vector2(36, -26), new Vector2(84, 76), new Vector2(0, 1));
            var val = UI.Label(p, bidValue.ToString(), Theme.Display, 60, Theme.GoldHi);
            val.rectTransform.Place(new Vector2(0, 1), new Vector2(166, -64), new Vector2(110, 80));
            var plus = UI.Btn(p, "+", () => { bidValue = Mathf.Min(L.maxBid, bidValue + 1); Refresh(); }, UI.BtnStyle.Ghost, 44);
            ((RectTransform)plus.transform).Place(new Vector2(0, 1), new Vector2(226, -26), new Vector2(84, 76), new Vector2(0, 1));

            // козырь: масти, бой, все козыря
            string[] suits = { "S", "H", "D", "C" };
            for (int i = 0; i < 4; i++)
            {
                string su = suits[i];
                var b = UI.Btn(p, "", () => { bidTrump = su; Refresh(); }, bidTrump == su ? UI.BtnStyle.Gold : UI.BtnStyle.Dark, 30);
                ((RectTransform)b.transform).Place(new Vector2(0, 1), new Vector2(340 + i * 100, -26), new Vector2(90, 76), new Vector2(0, 1));
                var icon = UI.Img(b.transform, Theme.Suit(su[0]), bidTrump == su ? Theme.SuitColor(su[0]) : (su == "H" || su == "D" ? Theme.Hex("#ff6b7f") : Color.white), "Suit");
                icon.rectTransform.Place(new Vector2(.5f, .5f), Vector2.zero, new Vector2(46, 46));
            }
            var boy = UI.Btn(p, "Бой", () => { bidTrump = "NT"; Refresh(); }, bidTrump == "NT" ? UI.BtnStyle.Gold : UI.BtnStyle.Dark, 28);
            ((RectTransform)boy.transform).Place(new Vector2(0, 1), new Vector2(746, -26), new Vector2(120, 76), new Vector2(0, 1));
            var all = UI.Btn(p, "Все козыря", () => { bidTrump = "AT"; Refresh(); }, bidTrump == "AT" ? UI.BtnStyle.Gold : UI.BtnStyle.Dark, 26);
            ((RectTransform)all.transform).Place(new Vector2(0, 1), new Vector2(876, -26), new Vector2(288, 76), new Vector2(0, 1));

            // вид заявки
            string[] kinds = { "normal", "capot", "kananch" };
            string[] kindNames = { "Обычная", "Капут", "Кананч" };
            for (int i = 0; i < 3; i++)
            {
                string k = kinds[i];
                bool allowed = MinFor(k) > 0;
                var kb = UI.Btn(p, kindNames[i], () => { bidKind = k; Refresh(); }, bidKind == k ? UI.BtnStyle.Gold : UI.BtnStyle.Dark, 26);
                ((RectTransform)kb.transform).Place(new Vector2(0, 0), new Vector2(36 + i * 160, 24), new Vector2(150, 76), new Vector2(0, 0));
                kb.interactable = allowed;
                if (!allowed) foreach (var g in kb.GetComponentsInChildren<Graphic>()) g.color = new Color(g.color.r, g.color.g, g.color.b, .35f);
            }

            string label = $"Заявить {KindName(bidKind, bidValue)} {UI.SuitName(bidTrump)}";
            var go = UI.Btn(p, label, () => { kananchOpen = false; Act(() => socket.Bid(bidValue, bidTrump, bidKind)); }, UI.BtnStyle.Gold, 28);
            ((RectTransform)go.transform).Place(new Vector2(0, 0), new Vector2(530, 24), new Vector2(400, 76), new Vector2(0, 0));
            var pass = myTurn
                ? UI.Btn(p, "Пас", () => Act(socket.Pass), UI.BtnStyle.Ghost, 30)
                : UI.Btn(p, "Отмена", () => { kananchOpen = false; bidKind = "normal"; panelArea.Clear(); OnState(state); }, UI.BtnStyle.Ghost, 30);
            ((RectTransform)pass.transform).Place(new Vector2(1, 0), new Vector2(-36, 24), new Vector2(220, 76), new Vector2(1, 0));

            void Refresh() { panelArea.Clear(); ShowBidPanel(state); }
        }

        void Act(System.Action send)
        {
            if (waitingForServer) return;
            waitingForServer = true;
            panelArea.Clear();
            send();
        }

        void ShowRecontra(StateMsg s)
        {
            var p = UI.Panel(panelArea, "Recontra", 32);
            p.Place(new Vector2(.5f, 0), new Vector2(0, 410), new Vector2(900, 200));
            var t = UI.Label(p, "Соперники сказали «контра». Ответить реконтрой?", Theme.BodyBold, 32, Theme.GoldHi);
            t.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -50), new Vector2(840, 60));
            var re = UI.Btn(p, "Реконтра", () => Act(socket.Recontra), UI.BtnStyle.Gold, 32);
            ((RectTransform)re.transform).Place(new Vector2(.5f, 0), new Vector2(-200, 30), new Vector2(360, 80), new Vector2(.5f, 0));
            var no = UI.Btn(p, "Играть так", () => Act(socket.Pass), UI.BtnStyle.Ghost, 32);
            ((RectTransform)no.transform).Place(new Vector2(.5f, 0), new Vector2(200, 30), new Vector2(360, 80), new Vector2(.5f, 0));
        }

        void ShowResult(StateMsg s)
        {
            var r = s.result;
            bool ours = r.bidderTeam == 0;
            var p = UI.Panel(panelArea, "Result", 36);
            p.Place(new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(860, 560));
            string title = r.reverseCapot ? "Обратный капут!"
                : r.made && r.kananch ? "Кананч!"
                : r.made && r.capot ? "Капут!"
                : r.made ? "Контракт выполнен" : "Контракт провален";
            string who = ours ? "Наш контракт" : "Контракт соперников";
            var tt = UI.Label(p, title, Theme.Display, 60, r.made == ours ? Theme.GoldHi : Theme.Hex("#ff8a9a"));
            tt.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -70), new Vector2(800, 80));
            var sub = UI.Label(p, who, Theme.Body, 28, Theme.Muted);
            sub.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -130), new Vector2(800, 44));

            // таблица: строка × (название, мы, они)
            string[] names = { "", "Очки во взятках", "Бонусы", "Записываем" };
            int[][] vals = { null, r.cardPoints, r.comboPoints, r.score };
            for (int row = 0; row < names.Length; row++)
            {
                float y = -190 - row * 56;
                bool head = row == 0, total = row == 3;
                var n = UI.Label(p, names[row], total ? Theme.BodyBold : Theme.Body, 32, Theme.Text, TextAnchor.MiddleLeft);
                n.rectTransform.Place(new Vector2(.5f, 1), new Vector2(-130, y), new Vector2(380, 50));
                for (int col = 0; col < 2; col++)
                {
                    string v = head ? (col == 0 ? "Мы" : "Они") : vals[row][col].ToString();
                    var cell = UI.Label(p, v, head ? Theme.Body : (total ? Theme.Display : Theme.BodyBold), total ? 40 : 32,
                        head ? Theme.Muted : Theme.GoldHi);
                    cell.rectTransform.Place(new Vector2(.5f, 1), new Vector2(150 + col * 140, y), new Vector2(130, 50));
                }
            }
            var match = UI.Label(p, $"Счёт партии  <b>{s.scores[0]} : {s.scores[1]}</b>   (до {s.target})", Theme.Body, 30, Theme.Text);
            match.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -420), new Vector2(780, 50));
            var next = UI.Btn(p, "Дальше", () => { panelArea.Clear(); socket.Next(); }, UI.BtnStyle.Gold, 34);
            ((RectTransform)next.transform).Place(new Vector2(.5f, 0), new Vector2(0, 40), new Vector2(420, 86), new Vector2(.5f, 0));
        }

        void ShowMatchEnd(StateMsg s)
        {
            bool won = s.winner == 0;
            var p = UI.Panel(panelArea, "MatchEnd", 36);
            p.Place(new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(860, 480));
            var chips = UI.Img(p, Theme.Chip(won ? "yellow" : "black"), Color.white, "Chip");
            chips.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -90), new Vector2(128, 104));
            var t = UI.Label(p, won ? "Победа!" : "Поражение", Theme.Display, 72, won ? Theme.GoldHi : Theme.Hex("#ff8a9a"));
            t.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -200), new Vector2(800, 96));
            string why = s.endedBy == "reverse_capot" ? "\n<size=26><color=#c6a888>Обратный капут — партия окончена досрочно</color></size>"
                : s.endedBy == "capot_contra" ? "\n<size=26><color=#c6a888>Капут с контрой — партия окончена досрочно</color></size>" : "";
            string chipsLine = s.stake <= 0 ? ""
                : won ? $"\n<color=#fff1bd><b>+{PlayScreen.FormatChips(s.prize)}</b> фишек</color>"
                : $"\n<color=#ff8a9a>Ставка {PlayScreen.FormatChips(s.stake)} проиграна</color>";
            var sc = UI.Label(p, $"Мы {s.scores[0]} : {s.scores[1]} Они{why}{chipsLine}", Theme.BodyBold, 36, Theme.Text);
            sc.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -275), new Vector2(800, 56));
            var again = UI.Btn(p, "Ещё партию", () => { panelArea.Clear(); comboShown = false; socket.StartMatch(Api.Target, Stake); }, UI.BtnStyle.Gold, 34);
            ((RectTransform)again.transform).Place(new Vector2(.5f, 0), new Vector2(-200, 40), new Vector2(360, 86), new Vector2(.5f, 0));
            var menu = UI.Btn(p, "В меню", Leave, UI.BtnStyle.Ghost, 34);
            ((RectTransform)menu.transform).Place(new Vector2(.5f, 0), new Vector2(200, 40), new Vector2(360, 86), new Vector2(.5f, 0));
        }

        void ShowMessage(string text, string button, UnityEngine.Events.UnityAction action = null)
        {
            panelArea.Clear();
            var p = UI.Panel(panelArea, "Message", 36);
            p.Place(new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(820, button == null ? 220 : 340));
            var t = UI.Label(p, text, Theme.BodyBold, 36, Theme.GoldHi);
            t.rectTransform.Place(new Vector2(.5f, 1), new Vector2(0, -110), new Vector2(760, 140));
            if (button == null) return;
            var b = UI.Btn(p, button, action, UI.BtnStyle.Gold, 32);
            ((RectTransform)b.transform).Place(new Vector2(.5f, 0), new Vector2(-180, 40), new Vector2(330, 84), new Vector2(.5f, 0));
            var m = UI.Btn(p, "В меню", Leave, UI.BtnStyle.Ghost, 32);
            ((RectTransform)m.transform).Place(new Vector2(.5f, 0), new Vector2(180, 40), new Vector2(330, 84), new Vector2(.5f, 0));
        }
    }
}
