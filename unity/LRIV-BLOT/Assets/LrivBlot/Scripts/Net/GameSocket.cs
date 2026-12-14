using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace LrivBlot.Net
{
    /// <summary>
    /// WebSocket к игровому серверу. Сеть работает в фоновом потоке,
    /// а сообщения отдаются в главный поток Unity через очередь (Update).
    /// </summary>
    public class GameSocket : MonoBehaviour
    {
        public event Action<StateMsg> OnState;
        public event Action<string> OnError;   // ошибка действия от сервера
        public event Action OnDisconnected;

        ClientWebSocket ws;
        CancellationTokenSource cts;
        readonly ConcurrentQueue<string> inbox = new();
        readonly SemaphoreSlim sendLock = new(1, 1);
        volatile bool disconnected;
        float pingTimer;

        public bool Connected => ws != null && ws.State == WebSocketState.Open;

        public async Task<bool> Connect(string url)
        {
            Close();
            disconnected = false;
            cts = new CancellationTokenSource();
            ws = new ClientWebSocket();
            ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(12));
                await ws.ConnectAsync(new Uri(url), timeout.Token);
            }
            catch (Exception e)
            {
                Debug.LogWarning("WebSocket connect failed: " + e.Message);
                return false;
            }
            _ = Task.Run(() => ReceiveLoop(ws, cts.Token));
            return true;
        }

        async Task ReceiveLoop(ClientWebSocket socket, CancellationToken ct)
        {
            var buf = new byte[16 * 1024];
            var sb = new StringBuilder();
            try
            {
                while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    var res = await socket.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                    if (res.MessageType == WebSocketMessageType.Close) break;
                    sb.Append(Encoding.UTF8.GetString(buf, 0, res.Count));
                    if (!res.EndOfMessage) continue;
                    inbox.Enqueue(sb.ToString());
                    sb.Clear();
                }
            }
            catch (Exception e)
            {
                if (!ct.IsCancellationRequested) Debug.LogWarning("WebSocket receive: " + e.Message);
            }
            if (!ct.IsCancellationRequested) disconnected = true;
        }

        public async void Send(string json)
        {
            if (!Connected) return;
            var bytes = Encoding.UTF8.GetBytes(json);
            await sendLock.WaitAsync();
            try
            {
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);
            }
            catch (Exception e)
            {
                Debug.LogWarning("WebSocket send: " + e.Message);
            }
            finally
            {
                sendLock.Release();
            }
        }

        // ---------- Действия игрока (docs/PROTOCOL.md) ----------
        public void StartMatch(int target, long stake = 0) => Send("{\"t\":\"start\",\"target\":" + target + ",\"stake\":" + stake + "}");
        public void Bid(int value, string trump, string kind = "normal") =>
            Send("{\"t\":\"bid\",\"value\":" + value + ",\"trump\":\"" + trump + "\",\"kind\":\"" + kind + "\"}");
        public void Pass() => Send("{\"t\":\"pass\"}");
        public void Contra() => Send("{\"t\":\"contra\"}");
        public void Recontra() => Send("{\"t\":\"recontra\"}");
        public void Play(string card) => Send("{\"t\":\"play\",\"card\":\"" + card + "\"}");
        public void Next() => Send("{\"t\":\"next\"}");

        void Update()
        {
            while (inbox.TryDequeue(out var msg))
            {
                StateMsg s;
                try { s = JsonUtility.FromJson<StateMsg>(msg); }
                catch (Exception e) { Debug.LogWarning("Bad message: " + e.Message); continue; }
                if (s.t == "error") OnError?.Invoke(s.message);
                else if (s.t == "state") OnState?.Invoke(s);
            }
            if (disconnected)
            {
                disconnected = false;
                OnDisconnected?.Invoke();
            }
            if (Connected && (pingTimer += Time.unscaledDeltaTime) > 20f)
            {
                pingTimer = 0;
                Send("{\"t\":\"ping\"}");
            }
        }

        public void Close()
        {
            try { cts?.Cancel(); } catch { /* уже закрыт */ }
            if (ws != null)
            {
                var old = ws;
                ws = null;
                if (old.State == WebSocketState.Open)
                    _ = old.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None)
                        .ContinueWith(_ => old.Dispose());
                else old.Dispose();
            }
        }

        void OnDestroy() => Close();
        void OnApplicationQuit() => Close();
    }
}
