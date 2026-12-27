using System;
using System.Collections.Generic;
using UnityEngine;

namespace HadalLine
{
    /// <summary>
    /// Push-to-talk over the tether. Received speech is band-limited and drowned in static as the line degrades,
    /// and short pieces of it are kept in memory (never on disk) so the thing in the trench can use them later.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class Voice : MonoBehaviour
    {
        const int Rate = 16000, FrameLen = 640; AudioClip mic; int micPos; readonly float[] frame = new float[FrameLen]; float[] raw; public float Level { get; private set; } public bool Talking { get; private set; } public string Status = "";
        readonly object gate = new object(); readonly float[] ring = new float[Rate * 2]; int rHead, rCount; bool primed; double readFrac; int outRate = 48000; float quality = 1, volume = 1, lp, hp, hpIn; float lastPacket = -9; public bool Receiving => Time.unscaledTime - lastPacket < .35f;
        readonly List<float[]> memory = new List<float[]>(); readonly List<float> utter = new List<float>(); AudioSource ghost; System.Random noise = new System.Random(1);

        void Awake()
        {
            outRate = AudioSettings.outputSampleRate; var a = GetComponent<AudioSource>(); a.clip = AudioClip.Create("carrier", 4800, 1, outRate, false); a.loop = true; a.spatialBlend = 0; a.Play();
            var g = new GameObject("borrowed voice"); g.transform.SetParent(transform, false); ghost = g.AddComponent<AudioSource>(); ghost.spatialBlend = 0; var e = g.AddComponent<AudioEchoFilter>(); e.delay = 170; e.decayRatio = .45f; e.wetMix = .6f; var l = g.AddComponent<AudioLowPassFilter>(); l.cutoffFrequency = 1900;
        }
        public void Open() { if (mic != null) return; if (Microphone.devices.Length == 0) { Status = "NO MICROPHONE - USE THE TELEX [T]"; return; } mic = Microphone.Start(null, true, 2, Rate); micPos = 0; Status = mic == null ? "MICROPHONE BLOCKED - USE THE TELEX [T]" : ""; }
        public void Close() { if (mic != null) { Microphone.End(null); Destroy(mic); mic = null; } memory.Clear(); utter.Clear(); Talking = false; Level = 0; lock (gate) { rCount = 0; primed = false; } }
        void OnDestroy() => Close();

        public void Tick(bool talk, float q, float vol, Action<byte[]> send)
        {
            quality = q; volume = vol; Talking = talk && mic != null; if (utter.Count > 0 && !Receiving) Remember(); if (mic == null) { Level = 0; return; }
            int now = Microphone.GetPosition(null), have = (now - micPos + mic.samples) % mic.samples, want = Mathf.Max(1, FrameLen * mic.frequency / Rate); if (!Talking) { micPos = now; Level = Mathf.MoveTowards(Level, 0, Time.unscaledDeltaTime * 3); return; }
            if (raw == null || raw.Length != want * mic.channels) raw = new float[want * mic.channels];
            while (have >= want)
            {
                mic.GetData(raw, micPos); micPos = (micPos + want) % mic.samples; have -= want; float e = 0; for (int i = 0; i < FrameLen; i++) { frame[i] = raw[Mathf.Min(want - 1, i * want / FrameLen) * mic.channels]; e += frame[i] * frame[i]; } Level = Mathf.Clamp01(Mathf.Max(Level * .7f, Mathf.Sqrt(e / FrameLen) * 7)); var b = new byte[FrameLen]; for (int i = 0; i < FrameLen; i++) b[i] = Encode(frame[i]); send(b);
            }
        }
        public void Receive(byte[] b)
        {
            if (b.Length > 4096) return; lastPacket = Time.unscaledTime; lock (gate) { foreach (var x in b) { if (rCount >= ring.Length) break; ring[(rHead + rCount) % ring.Length] = Decode(x); rCount++; } }
            if (utter.Count < Rate * 4) foreach (var x in b) utter.Add(Decode(x));
        }
        void Remember() { if (utter.Count > Rate) { memory.Add(utter.ToArray()); if (memory.Count > 6) memory.RemoveAt(0); } utter.Clear(); }
        /// <summary>Plays back something your partner really said, slightly wrong. False if it has not heard enough yet.</summary>
        public bool Mimic(float pick)
        {
            if (memory.Count == 0) return false; var m = memory[Mathf.Clamp((int)(pick * memory.Count), 0, memory.Count - 1)]; int n = Mathf.Min(m.Length, Rate * 5 / 2); var c = AudioClip.Create("borrowed", n, 1, Rate, false); var d = new float[n]; Array.Copy(m, m.Length - n, d, 0, n); c.SetData(d, 0); if (ghost.clip != null) Destroy(ghost.clip); ghost.clip = c; ghost.pitch = UnityEngine.Random.Range(.74f, .86f); ghost.volume = volume; ghost.Play(); return true;
        }

        void OnAudioFilterRead(float[] data, int ch)
        {
            lock (gate)
            {
                if (!primed && rCount > Rate / 9) primed = true; double step = Rate / (double)outRate; float q = quality;
                for (int i = 0; i < data.Length; i += ch)
                {
                    float x = 0; if (primed) { if (rCount < 2) { primed = false; } else { x = Mathf.Lerp(ring[rHead], ring[(rHead + 1) % ring.Length], (float)readFrac); readFrac += step; while (readFrac >= 1 && rCount > 0) { readFrac -= 1; rHead = (rHead + 1) % ring.Length; rCount--; } } }
                    hp = .93f * (hp + x - hpIn); hpIn = x; lp += (hp - lp) * .32f; float y = Mathf.Clamp(lp * 3.4f, -.8f, .8f); if (primed) { y = y * (.35f + .65f * q) + ((float)noise.NextDouble() - .5f) * (.03f + (1 - q) * .4f); if (q < .5f && noise.NextDouble() < .5 - q) y *= .25f; } else y = 0; y *= volume; for (int c = 0; c < ch; c++) data[i + c] = y;
                }
            }
        }
        // mu-law, 8 bits a sample
        static byte Encode(float v) { v = Mathf.Clamp(v, -1, 1); float m = Mathf.Log(1 + 255 * Mathf.Abs(v)) / Mathf.Log(256); return (byte)(Mathf.RoundToInt(m * 127) | (v < 0 ? 128 : 0)); }
        static float Decode(byte b) { float m = (b & 127) / 127f; float v = (Mathf.Pow(256, m) - 1) / 255f; return (b & 128) != 0 ? -v : v; }
    }
}
