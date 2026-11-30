using System;
using System.IO;
using UnityEngine;

namespace Proyecto.EditorTools
{
    /// <summary>
    /// Sintetiza los sonidos y la música por defecto como archivos WAV, para que el proyecto
    /// tenga audio aunque todavía no se hayan importado sonidos del Asset Store.
    /// </summary>
    public static class ProceduralAudio
    {
        const int SR = 44100;
        static System.Random rng = new System.Random(1234);

        static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);
        static float Midi(int n) => 440f * Mathf.Pow(2f, (n - 69) / 12f);

        public static void WriteWav(string path, float[] samples)
        {
            Normalize(samples, 0.89f);
            using var fs = new FileStream(path, FileMode.Create);
            using var w = new BinaryWriter(fs);
            int dataBytes = samples.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(36 + dataBytes);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(SR);
            w.Write(SR * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(dataBytes);
            foreach (var s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
        }

        static void Normalize(float[] s, float peak)
        {
            float max = 0.0001f;
            foreach (var v in s) max = Mathf.Max(max, Mathf.Abs(v));
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
        }

        static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * SR)];

        static float Env(float t, float attack, float decay) =>
            (t < attack ? t / attack : 1f) * Mathf.Exp(-(t - Mathf.Min(t, attack)) * decay);

        // ---------------- Efectos ----------------

        public static float[] Laser()
        {
            var b = Buffer(0.22f);
            double ph = 0, ph2 = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float f = 1900f * Mathf.Exp(-t * 16f) + 260f;
                ph += 2 * Math.PI * f / SR;
                ph2 += 2 * Math.PI * f * 1.5 / SR;
                float s = Mathf.Sin((float)ph) + 0.35f * Mathf.Sign(Mathf.Sin((float)ph2)) + 0.1f * Noise() * Mathf.Exp(-t * 60f);
                b[i] = s * Env(t, 0.002f, 13f);
            }
            return b;
        }

        public static float[] Impact()
        {
            var b = Buffer(0.25f);
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                lp += (Noise() - lp) * 0.35f;
                b[i] = lp * Env(t, 0.001f, 28f) + 0.7f * Mathf.Sin(2 * Mathf.PI * (180f - 120f * t) * t) * Env(t, 0.001f, 22f);
            }
            return b;
        }

        public static float[] MetalHit()
        {
            var b = Buffer(0.5f);
            float[] partials = { 523f, 1187f, 1771f, 2459f };
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float s = 0;
                for (int k = 0; k < partials.Length; k++)
                    s += Mathf.Sin(2 * Mathf.PI * partials[k] * t) * Mathf.Exp(-t * (8f + k * 5f)) / (k + 1);
                s += Noise() * Mathf.Exp(-t * 90f) * 0.6f;
                b[i] = s * Env(t, 0.001f, 2f);
            }
            return b;
        }

        public static float[] Explosion()
        {
            var b = Buffer(1.4f);
            float lp = 0, lp2 = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float cutoff = Mathf.Lerp(0.5f, 0.03f, Mathf.Clamp01(t / 1.0f));
                lp += (Noise() - lp) * cutoff;
                lp2 += (lp - lp2) * cutoff;
                float boom = Mathf.Sin(2 * Mathf.PI * (45f + 50f * Mathf.Exp(-t * 7f)) * t) * Mathf.Exp(-t * 3.5f);
                float crackle = rng.NextDouble() < 0.0025 * Mathf.Exp(-t * 2f) ? Noise() * 2.5f : 0f;
                b[i] = (lp2 * 2.2f * Env(t, 0.004f, 2.8f)) + boom * 0.9f + crackle;
            }
            return b;
        }

        public static float[] EnemyDeath()
        {
            var b = Buffer(1.1f);
            double ph = 0;
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float f = 620f * Mathf.Exp(-t * 2.4f) + 55f + 40f * Mathf.Sin(2 * Mathf.PI * 17f * t);
                ph += 2 * Math.PI * f / SR;
                float saw = (float)(2.0 * (ph / (2 * Math.PI) - Math.Floor(ph / (2 * Math.PI) + 0.5)));
                float crushed = Mathf.Round(saw * 6f) / 6f;
                lp += (Noise() - lp) * 0.2f;
                b[i] = crushed * Env(t, 0.003f, 2.6f) * 0.8f + lp * Env(t, 0.001f, 9f) * 1.2f;
            }
            return b;
        }

        public static float[] Hurt()
        {
            var b = Buffer(0.3f);
            double ph = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                ph += 2 * Math.PI * (150f - 200f * t) / SR;
                b[i] = (Mathf.Sign(Mathf.Sin((float)ph)) * 0.6f + Noise() * 0.4f) * Env(t, 0.002f, 11f);
            }
            return b;
        }

        public static float[] Swoosh()
        {
            var b = Buffer(0.3f);
            float lp = 0, hp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                float c = Mathf.Lerp(0.05f, 0.4f, Mathf.Sin(Mathf.PI * t / 0.3f));
                lp += (Noise() - lp) * c;
                hp = lp - hp * 0.2f;
                b[i] = hp * Mathf.Sin(Mathf.PI * t / 0.3f);
            }
            return b;
        }

        public static float[] Jump()
        {
            var b = Buffer(0.16f);
            double ph = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                ph += 2 * Math.PI * (280f + 2600f * t) / SR;
                b[i] = Mathf.Sin((float)ph) * Env(t, 0.004f, 18f);
            }
            return b;
        }

        public static float[] Jingle(bool success)
        {
            int[] notes = success ? new[] { 72, 76, 79, 84, 88 } : new[] { 67, 66, 65, 64 };
            float step = success ? 0.11f : 0.32f;
            float tail = success ? 0.9f : 1.1f;
            var b = Buffer(notes.Length * step + tail);
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.RoundToInt(n * step * SR);
                bool last = n == notes.Length - 1;
                float len = last ? tail : step * 2.2f;
                float f = Midi(notes[n]);
                for (int i = 0; i < len * SR && start + i < b.Length; i++)
                {
                    float t = i / (float)SR;
                    float tri = Mathf.Asin(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.636f;
                    float sq = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.25f;
                    float vib = last && !success ? Mathf.Sin(2 * Mathf.PI * 6f * t) * 0.3f : 0f;
                    b[start + i] += (tri + sq * (success ? 1f : 0.4f)) * (1f + vib) * Env(t, 0.005f, last ? 2.5f : 6f);
                }
            }
            return b;
        }

        // ---------------- Música ----------------

        enum Wave { Sine, Triangle, Square, Saw }

        static float Osc(Wave w, double phase)
        {
            double p = phase - Math.Floor(phase);
            switch (w)
            {
                case Wave.Sine: return Mathf.Sin((float)(p * 2 * Math.PI));
                case Wave.Triangle: return (float)(4.0 * Math.Abs(p - 0.5) - 1.0);
                case Wave.Square: return p < 0.5 ? 1f : -1f;
                default: return (float)(2.0 * p - 1.0);
            }
        }

        static void Note(float[] buf, int start, float seconds, float freq, Wave wave, float vol, float attack, float decay,
            float release = 0.05f, float lowpass = 1f, float detune = 0f)
        {
            int len = Mathf.CeilToInt((seconds + release) * SR);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float env = (t < attack ? t / attack : Mathf.Exp(-(t - attack) * decay));
                if (t > seconds) env *= Mathf.Clamp01(1f - (t - seconds) / Mathf.Max(0.001f, release));
                float s = Osc(wave, freq * t);
                if (detune > 0f) s = 0.5f * (s + Osc(wave, freq * (1f + detune) * t));
                lp += (s - lp) * lowpass;
                buf[(start + i) % buf.Length] += lp * env * vol; // módulo: las colas pasan al inicio y el bucle es perfecto
            }
        }

        static void Kick(float[] buf, int start, float vol)
        {
            int len = Mathf.CeilToInt(0.3f * SR);
            double ph = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                ph += 2 * Math.PI * (45f + 110f * Mathf.Exp(-t * 30f)) / SR;
                buf[(start + i) % buf.Length] += Mathf.Sin((float)ph) * Mathf.Exp(-t * 9f) * vol;
            }
        }

        static void Snare(float[] buf, int start, float vol)
        {
            int len = Mathf.CeilToInt(0.22f * SR);
            float lp = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                lp += (Noise() - lp) * 0.6f;
                float s = lp * Mathf.Exp(-t * 16f) + Mathf.Sin(2 * Mathf.PI * 190f * t) * Mathf.Exp(-t * 30f) * 0.5f;
                buf[(start + i) % buf.Length] += s * vol;
            }
        }

        static void Hat(float[] buf, int start, float vol)
        {
            int len = Mathf.CeilToInt(0.05f * SR);
            float prev = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float n = Noise();
                float hp = n - prev;
                prev = n;
                buf[(start + i) % buf.Length] += hp * Mathf.Exp(-t * 70f) * vol;
            }
        }

        /// <summary>variant 0: aventura alegre (Nivel 1). variant 1: misteriosa nocturna (Nivel 2).</summary>
        public static float[] Music(int variant)
        {
            bool night = variant == 1;
            float bpm = night ? 96f : 116f;
            float beat = 60f / bpm;
            int bars = 8;
            int barSamples = Mathf.RoundToInt(beat * 4f * SR);
            var buf = new float[barSamples * bars * 2]; // 16 compases
            int totalBars = bars * 2;

            // Acordes (raíz MIDI, menor?)
            (int root, bool minor)[] prog = night
                ? new[] { (57, true), (53, false), (48, false), (55, false), (57, true), (53, false), (50, true), (52, false) }
                : new[] { (48, false), (55, false), (57, true), (53, false), (48, false), (55, false), (53, false), (55, false) };

            int sixteenth = barSamples / 16;
            for (int bar = 0; bar < totalBars; bar++)
            {
                var (root, minor) = prog[bar % bars];
                int[] chord = { root, root + (minor ? 3 : 4), root + 7 };
                int barStart = bar * barSamples;
                bool secondHalf = bar >= bars;

                // Pad
                foreach (var n in chord)
                    Note(buf, barStart, beat * 4f, Midi(n + 12), Wave.Saw, night ? 0.07f : 0.05f, 0.35f, 0.15f, 0.4f, 0.05f, 0.004f);

                // Bajo
                for (int s = 0; s < 8; s++)
                {
                    int n = root - 12 + ((!night && s % 4 == 3) ? 12 : 0);
                    if (night && s % 2 == 1) continue;
                    Note(buf, barStart + s * sixteenth * 2, beat * (night ? 0.9f : 0.45f), Midi(n), Wave.Triangle,
                        0.33f, 0.005f, night ? 1.5f : 4f, 0.05f, 0.5f);
                }

                // Arpegio
                int[] pattern = night ? new[] { 0, 1, 2, 4, 2, 1, 0, 3 } : new[] { 0, 1, 2, 1, 3, 2, 1, 2 };
                for (int s = 0; s < 16; s++)
                {
                    if (!night && !secondHalf && s % 2 == 1) continue; // primera mitad más tranquila
                    int idx = pattern[s % pattern.Length];
                    int n = idx < 3 ? chord[idx] + 24 : chord[idx - 3] + 36;
                    Note(buf, barStart + s * sixteenth, beat * 0.22f, Midi(n), night ? Wave.Triangle : Wave.Square,
                        night ? 0.11f : 0.06f, 0.003f, night ? 7f : 10f, 0.04f, night ? 0.6f : 0.35f);
                }

                // Melodía sencilla en la segunda mitad
                if (secondHalf)
                {
                    int[] mel = night ? new[] { 4, -1, 2, 1, 0, -1, 2, -1 } : new[] { 2, 1, 0, 1, 2, 2, 4, -1 };
                    for (int q = 0; q < 8; q++)
                    {
                        int m = mel[(q + bar) % mel.Length];
                        if (m < 0) continue;
                        int n = m < 3 ? chord[m] + 24 : chord[m - 3] + 36;
                        Note(buf, barStart + q * sixteenth * 2, beat * 0.45f, Midi(n), Wave.Sine, 0.12f, 0.01f, 3f, 0.1f, 0.8f);
                    }
                }

                // Batería
                for (int b = 0; b < 4; b++)
                {
                    int bs = barStart + b * sixteenth * 4;
                    if (night)
                    {
                        if (b == 0 || (b == 2 && bar % 2 == 1)) Kick(buf, bs, 0.6f);
                        if (b == 2) Snare(buf, bs, 0.25f);
                        if (bar % 2 == 0 && b == 3) Kick(buf, bs + sixteenth * 2, 0.45f);
                    }
                    else
                    {
                        Kick(buf, bs, 0.6f);
                        if (b == 1 || b == 3) Snare(buf, bs, 0.3f);
                    }
                }
                for (int h = 0; h < 16; h++)
                {
                    if (!night && h % 2 == 1) continue;
                    Hat(buf, barStart + h * sixteenth, (h % 4 == 2 ? 0.12f : 0.07f) * (night ? 0.8f : 1f));
                }
            }

            for (int i = 0; i < buf.Length; i++) buf[i] = (float)Math.Tanh(buf[i] * 1.2f);
            return buf;
        }
    }
}
