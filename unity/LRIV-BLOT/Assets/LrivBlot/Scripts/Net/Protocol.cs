using System;

namespace LrivBlot.Net
{
    // Классы-зеркала JSON-сообщений сервера (docs/PROTOCOL.md).
    // JsonUtility создаёт пустые объекты вместо отсутствующих полей,
    // поэтому «нет контракта» проверяем по value == 0, «нет события» — по пустому kind.

    [Serializable]
    public class EventMsg
    {
        public string kind;
        public int seat;
        public int value;
        public string trump;
        public string card;
        public int team;
        public string bid;    // вид заявки: normal | capot | kananch
        public string reason; // redeal: passes | sevens; match_end: reverse_capot | capot_contra
        public bool Has => !string.IsNullOrEmpty(kind);
    }

    [Serializable]
    public class PlayerMsg
    {
        public string name;
        public bool bot;
        public int cards;
        public int team;
    }

    [Serializable]
    public class BidMsg
    {
        public int seat;
        public string action; // bid | pass | contra | recontra
        public int value;
        public string kind;   // normal | capot | kananch
        public string trump;
    }

    [Serializable]
    public class ContractMsg
    {
        public int seat;
        public int value;
        public string trump;  // S H D C, NT (бой), AT (все козыря)
        public string kind;   // normal | capot | kananch
        public int @double;
        public bool capot;
        public bool Has => value > 0;
    }

    [Serializable]
    public class PlayedMsg
    {
        public int seat;
        public string card;
    }

    [Serializable]
    public class ComboMsg
    {
        public int seat;
        public string kind; // terz | fifty | hundred | four
        public int points;
        public string[] cards;
    }

    [Serializable]
    public class ResultMsg
    {
        public bool made;
        public bool capot;
        public bool kananch;
        public bool reverseCapot;
        public bool endsMatch;
        public int[] cardPoints;
        public int[] comboPoints;
        public int[] score;
        public int bidderTeam;
    }

    [Serializable]
    public class LegalMsg
    {
        public string[] cards;
        public int minBid;
        public int maxBid;
        public int capotBid;   // наименьшее число для капута (0 — нельзя)
        public int kananchBid; // для кананча — можно и вне очереди
        public bool canPass;
        public bool canContra;
        public bool canRecontra;
    }

    [Serializable]
    public class StateMsg
    {
        public string t;
        public string message; // для t == "error"
        public EventMsg @event;
        public string phase; // lobby | bidding | play | done | match_end
        public int you;
        public int dealer;
        public int turn;
        public PlayerMsg[] players;
        public string[] hand;
        public BidMsg[] bids;
        public ContractMsg contract;
        public PlayedMsg[] trick;
        public PlayedMsg[] lastTrick;
        public int lastWinner;
        public int[] tricksWon;
        public ComboMsg[] combos;
        public int comboTeam;
        public int belaSeat;
        public int[] belaSeats;
        public string endedBy; // reverse_capot | capot_contra
        public ResultMsg result;
        public int[] scores;
        public int target;
        public int winner;
        public long stake;   // ставка за партию
        public long prize;   // выигрыш пары за победу
        public long balance; // баланс фишек после ставки/выигрыша (0 — не пришёл)
        public LegalMsg legal;
    }

    // ---------- REST ----------

    [Serializable]
    public class PlayerInfo
    {
        public long id;
        public string nickname;
        public string email;
        public long chips;
        public int rating;
    }

    [Serializable]
    public class LoginResponse
    {
        public PlayerInfo player;
        public string token;
        public string error;
    }

    [Serializable]
    public class ErrorResponse
    {
        public string error;
    }

    /// Коды карт: достоинство 7 8 9 T J Q K A + масть S H D C.
    public static class Cards
    {
        public static char Suit(string code) => code[1];
        public static char Rank(string code) => code[0];

        /// Как пишем достоинство на карте: русские буквы, как на сайте.
        public static string RankLabel(string code) => code[0] switch
        {
            'T' => "10", 'J' => "В", 'Q' => "Д", 'K' => "К", 'A' => "Т", _ => code[0].ToString()
        };

        public static bool IsFace(string code) => code[0] == 'J' || code[0] == 'Q' || code[0] == 'K';
    }
}
