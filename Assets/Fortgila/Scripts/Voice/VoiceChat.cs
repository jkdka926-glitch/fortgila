// Push-to-talk voice chat: captures the microphone as 16 kHz mono PCM16,
// sends 40 ms frames to the server (binary WebSocket frames) and plays the
// relayed frames of other players as short spatial audio clips.
using System.Collections.Generic;
using UnityEngine;

namespace Fortgila
{
    public class VoiceChat : MonoBehaviour
    {
        public static VoiceChat I;
        const int Rate = 16000;
        const int FrameSamples = 640;    // 40 ms
        const int BatchSamples = 1920;   // 120 ms playback batch
        NetClient net;
        AudioClip micClip;
        AudioSource[] sources;
        readonly Dictionary<int, List<short>> inBuf = new Dictionary<int, List<short>>();
        readonly List<short> outBuf = new List<short>();
        float[] readBuf;
        bool micOn;
        int lastRead, nextSource;
        float nextMicTry;
        bool matchActive;
        public bool Talking { get; private set; }

        public void Init(NetClient netClient)
        {
            I = this;
            net = netClient;
            readBuf = new float[Rate];
            sources = new AudioSource[8];
            for (int i = 0; i < sources.Length; i++)
            {
                var go = new GameObject("VoiceSource" + i);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0.8f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 2.5f;
                s.maxDistance = 45f;
                s.dopplerLevel = 0f;
                sources[i] = s;
            }
        }

        public void ClearMatch()
        {
            matchActive = false;
            Talking = false;
            inBuf.Clear();
            outBuf.Clear();
            if (micOn) { Microphone.End(null); micOn = false; }
            if (sources != null)
                for (int i = 0; i < sources.Length; i++) if (sources[i] != null) sources[i].Stop();
        }

        public void BeginMatch()
        {
            ClearMatch();
            matchActive = true;
            TryStartMic();
        }

        void TryStartMic()
        {
            nextMicTry = Time.unscaledTime + 1.5f;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                return;
            }
#endif
            if (Microphone.devices == null || Microphone.devices.Length == 0) return;
            micClip = Microphone.Start(null, true, 1, Rate);
            if (micClip == null) return;
            micOn = true;
            lastRead = 0;
        }

        public void Tick()
        {
            if (!matchActive) return;
            if (!micOn)
            {
                if (Time.unscaledTime >= nextMicTry) TryStartMic();
                return;
            }
            if (micClip == null || net == null) return;

            float now = Time.unscaledTime;
            int pos = Microphone.GetPosition(null);
            if (pos < 0) return;

            var rig = VRRig.I;
            var gm = GameManager.I;
            bool wantTalk = gm != null && gm.state == GameState.Playing && gm.player != null && gm.player.alive
                            && rig != null && rig.left.trigger && (BuildSystem.I == null || !BuildSystem.I.active);
            Talking = wantTalk;
            if (!wantTalk)
            {
                lastRead = pos;
                outBuf.Clear();
                return;
            }
            if (pos == lastRead) return;

            micClip.GetData(readBuf, 0);
            float sum = 0f; int n = 0;
            int i = lastRead;
            int guard = 0;
            while (i != pos && guard++ < Rate)
            {
                float s = readBuf[i];
                sum += s * s; n++;
                i++; if (i >= Rate) i = 0;
            }
            lastRead = i;
            float rms = n > 0 ? Mathf.Sqrt(sum / n) : 0f;
            if (rms < 0.0025f) { outBuf.Clear(); return; }

            i = pos - n; if (i < 0) i += Rate;
            for (int k = 0; k < n; k++)
            {
                float s = Mathf.Clamp(readBuf[i] * 2.4f, -1f, 1f);
                outBuf.Add((short)(s * 30000f));
                i++; if (i >= Rate) i = 0;
            }
            if (outBuf.Count > FrameSamples * 8) outBuf.RemoveRange(0, outBuf.Count - FrameSamples * 8);

            while (outBuf.Count >= FrameSamples)
            {
                var frame = new byte[1 + FrameSamples * 2];
                frame[0] = 1;
                for (int k = 0; k < FrameSamples; k++)
                {
                    short v = outBuf[k];
                    frame[1 + k * 2] = (byte)(v & 0xff);
                    frame[2 + k * 2] = (byte)((v >> 8) & 0xff);
                }
                outBuf.RemoveRange(0, FrameSamples);
                net.SendBinary(frame);
            }
        }

        // Called by GameManager for every binary frame from the server:
        // [0x01, speakerHi, speakerLo, pcm16le...].
        public void OnVoice(byte[] data)
        {
            if (data == null || data.Length < 3 + 2 || data[0] != 1) return;
            int id = (data[1] << 8) | data[2];
            int n = (data.Length - 3) / 2;
            if (!inBuf.TryGetValue(id, out var list)) { list = new List<short>(); inBuf[id] = list; }
            for (int k = 0; k < n; k++)
            {
                short v = (short)(data[3 + k * 2] | (data[4 + k * 2] << 8));
                list.Add(v);
            }
            if (list.Count >= BatchSamples) Flush(id, list);
            else if (list.Count > BatchSamples * 6) list.RemoveRange(0, list.Count - BatchSamples * 2);
        }

        void Flush(int id, List<short> list)
        {
            int n = BatchSamples;
            var f = new float[n];
            for (int k = 0; k < n; k++) f[k] = list[k] / 32768f;
            list.RemoveRange(0, n);

            var clip = AudioClip.Create("voice", n, 1, Rate, false);
            clip.SetData(f, 0);
            var src = sources[nextSource++ % sources.Length];
            RemotePlayer rp = RemotePlayers.I != null ? RemotePlayers.I.Get(id) : null;
            Vector3 p = rp != null ? rp.transform.position + Vector3.up * 1.4f : (VRRig.I != null ? VRRig.I.cam.transform.position : Vector3.zero);
            src.transform.position = p;
            src.PlayOneShot(clip, 0.9f);
            Destroy(clip, 0.6f);
        }
    }
}
