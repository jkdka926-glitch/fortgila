// WebSocket network client (ClientWebSocket) with a background send/receive
// loop. Incoming messages are delivered on the Unity main thread in Update().
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Fortgila
{
    public class NetClient : MonoBehaviour
    {
        class Frame { public byte[] data; public bool binary; }

        ClientWebSocket ws;
        CancellationTokenSource cts;
        readonly ConcurrentQueue<Frame> outbox = new ConcurrentQueue<Frame>();
        readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        readonly ConcurrentQueue<byte[]> binInbox = new ConcurrentQueue<byte[]>();
        readonly ConcurrentQueue<string> statusQ = new ConcurrentQueue<string>();
        volatile bool connected;
        LocalServer local;
        public bool Connected { get { return connected; } }
        public bool IsLocal { get { return local != null; } }
        public string Url { get; private set; } = "";
        public string LastError { get; private set; } = "";

        public Action<string> OnJson;
        public Action<byte[]> OnBinary;
        public Action<bool, string> OnStatus;

        public void Connect(string url)
        {
            Disconnect();
            Url = url;
            // Standalone mode: the match server runs inside this app (no internet needed).
            if (url == GameManager.LocalUrl || url == "standalone" || url == "solo")
            {
                Url = GameManager.LocalUrl;
                local = new LocalServer(this);
                connected = true;
                statusQ.Enqueue("connected");
                return;
            }
            cts = new CancellationTokenSource();
            var token = cts.Token;
            Task.Run(() => RunAsync(url, token));
        }

        public void Disconnect()
        {
            local = null;
            while (outbox.TryDequeue(out _)) { }
            connected = false;
            try { if (ws != null) ws.Abort(); } catch { }
            try { if (cts != null) cts.Cancel(); } catch { }
            ws = null;
        }

        async Task RunAsync(string url, CancellationToken ct)
        {
            try
            {
                var socket = new ClientWebSocket();
                socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(8);
                ws = socket;
                await socket.ConnectAsync(new Uri(url), ct);
                connected = true;
                statusQ.Enqueue("connected");
                var send = SendLoop(socket, ct);
                var recv = ReceiveLoop(socket, ct);
                await Task.WhenAny(send, recv);
                statusQ.Enqueue("disconnected:connection closed");
            }
            catch (Exception e)
            {
                LastError = e.Message;
                statusQ.Enqueue("disconnected:" + e.Message);
            }
            connected = false;
            try { if (ws != null) ws.Abort(); } catch { }
        }

        async Task SendLoop(ClientWebSocket socket, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                if (!outbox.TryDequeue(out var f)) { await Task.Delay(4, ct); continue; }
                await socket.SendAsync(new ArraySegment<byte>(f.data), f.binary ? WebSocketMessageType.Binary : WebSocketMessageType.Text, true, ct);
            }
        }

        async Task ReceiveLoop(ClientWebSocket socket, CancellationToken ct)
        {
            var buf = new byte[32768];
            var ms = new MemoryStream();
            while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                var res = await socket.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                if (res.MessageType == WebSocketMessageType.Close) break;
                ms.Write(buf, 0, res.Count);
                if (!res.EndOfMessage) continue;
                if (res.MessageType == WebSocketMessageType.Text) inbox.Enqueue(Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length));
                else binInbox.Enqueue(ms.ToArray());
                ms.SetLength(0);
                if (ms.Capacity > 262144) ms = new MemoryStream();
            }
        }

        void Update()
        {
            if (local != null)
            {
                // Pump outgoing JSON into the in-app server and tick it.
                while (outbox.TryDequeue(out var f)) { if (!f.binary) local.Handle(Encoding.UTF8.GetString(f.data)); }
                if (local != null) local.Tick();
            }
            while (statusQ.TryDequeue(out var s))
            {
                bool ok = s == "connected";
                if (ok) LastError = "";
                OnStatus?.Invoke(ok, ok ? "connected" : s);
                if (!ok && !s.StartsWith("disconnected:")) LastError = s;
            }
            while (inbox.TryDequeue(out var json)) OnJson?.Invoke(json);
            while (binInbox.TryDequeue(out var bin)) OnBinary?.Invoke(bin);
        }

        void Enqueue(string json)
        {
            if (!connected) return;
            outbox.Enqueue(new Frame { data = Encoding.UTF8.GetBytes(json), binary = false });
        }

        public void SendRaw(string json) { Enqueue(json); }
        public void Send(object msg) { Enqueue(JsonUtility.ToJson(msg)); }

        // In-app server responses go straight into the inbox (delivered in Update).
        public void DeliverLocal(string json) { inbox.Enqueue(json); }

        public void SendBinary(byte[] data)
        {
            if (!connected || local != null) return;
            outbox.Enqueue(new Frame { data = data, binary = true });
        }

        public void SendHello(string name) { Send(new HelloOut { name = name }); }
        public void SendQueue() { Send(new TypeOut("queue")); }
        public void SendLeaveQueue() { Send(new TypeOut("leaveQueue")); }
        public void SendLeave() { Send(new TypeOut("leave")); }
        public void SendPing() { Send(new PingOut { ts = (int)(Time.realtimeSinceStartup * 1000f) }); }

        public void SendShot(string w, Vector3 o, Vector3 d)
        {
            Send(new ShotOut { w = w, o = V(o), d = V(d) });
        }

        public void SendTake(string id) { Send(new TakeOut { id = id }); }
        public void SendUse(string item) { Send(new UseOut { item = item }); }
        public void SendDrop(string k, int n, Vector3 p) { Send(new DropOut { k = k, n = n, p = V(p) }); }
        public void SendBuild(string k, string m, Vector3 p, float yaw) { Send(new BuildOut { k = k, m = m, p = V(Island.ToFlat(p)), yaw = yaw }); }
        public void SendEdit(string id, string e) { Send(new EditOut { id = id, e = e }); }
        public void SendBuildHit(string id, float dmg) { Send(new BuildHitOut { id = id, dmg = dmg }); }

        static float[] V(Vector3 v) { return new[] { v.x, v.y, v.z }; }
    }
}
