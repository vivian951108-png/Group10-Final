namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// Sound effects made in code (no audio files needed):
    /// room doors, cabinet doors, the front door unlocking, and the ghost's scream.
    /// </summary>
    public static class DoorSounds
    {
        private const int Rate = 44100;
        private static AudioClip doorOpen, doorClose, cabinetOpen, cabinetClose, unlock, scream;

        // ---------- Public API ----------

        public static void PlayOpen(Vector3 position, bool cabinet = false)
        {
            if (cabinet)
            {
                if (cabinetOpen == null) cabinetOpen = MakeCabinetOpen();
                Play(cabinetOpen, position, 0.7f, Random.Range(0.95f, 1.08f), 0.9f);
            }
            else
            {
                if (doorOpen == null) doorOpen = MakeDoorOpen();
                Play(doorOpen, position, 0.85f, Random.Range(0.94f, 1.04f), 0.85f);
            }
        }

        public static void PlayClose(Vector3 position, bool cabinet = false)
        {
            if (cabinet)
            {
                if (cabinetClose == null) cabinetClose = MakeCabinetClose();
                Play(cabinetClose, position, 0.7f, Random.Range(0.95f, 1.08f), 0.9f);
            }
            else
            {
                if (doorClose == null) doorClose = MakeDoorClose();
                Play(doorClose, position, 0.9f, Random.Range(0.96f, 1.04f), 0.85f);
            }
        }

        /// <summary>Heavy lock turning: a few ratchet clicks and a bolt sliding back.</summary>
        public static void PlayUnlock()
        {
            if (unlock == null) unlock = MakeUnlock();
            Play(unlock, Vector3.zero, 0.9f, 1f, 0f);
        }

        public static void PlayScream(Vector3 position)
        {
            if (scream == null) scream = MakeScream();
            Play(scream, position, 0.45f, 1f, 0.5f);
        }

        private static void Play(AudioClip clip, Vector3 position, float volume, float pitch, float spatial)
        {
            var go = new GameObject("Sfx_" + clip.name);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.spatialBlend = spatial;
            source.minDistance = 1.5f;
            source.maxDistance = 20f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.ignoreListenerPause = true;
            source.Play();
            Object.Destroy(go, clip.length / pitch + 0.2f);
        }

        // ---------- Building blocks ----------

        private delegate float SampleFunc(float t, System.Random rng);

        private static AudioClip Render(string name, float length, SampleFunc f, int seed)
        {
            int count = (int)(Rate * length);
            var data = new float[count];
            var rng = new System.Random(seed);
            float peak = 0.0001f;
            for (int i = 0; i < count; i++)
            {
                data[i] = f((float)i / Rate, rng);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float gain = 0.9f / peak; // normalise
            for (int i = 0; i < count; i++) data[i] *= gain;

            AudioClip clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(System.Random rng) => (float)rng.NextDouble() * 2f - 1f;

        // Short metallic tick (latch, key)
        private static float Click(float t, float start, float freq, float decay)
        {
            float d = t - start;
            if (d < 0f || d > 0.08f) return 0f;
            return Mathf.Sin(2f * Mathf.PI * freq * d) * Mathf.Exp(-d * decay);
        }

        // ---------- Sounds ----------

        // Room door: latch click, a low wooden groan and a soft swoosh of air
        private static AudioClip MakeDoorOpen()
        {
            float lp = 0f, phase = 0f;
            return Render("DoorOpen", 1.1f, (t, rng) =>
            {
                float latch = Click(t, 0f, 2800f, 90f) * 0.6f + Click(t, 0.035f, 1900f, 70f) * 0.4f;
                float gt = t - 0.12f;
                float groan = 0f;
                if (gt > 0f)
                {
                    float f = 85f + 45f * Mathf.Sin(gt * 2.6f) + 12f * Mathf.Sin(gt * 23f);
                    phase += 2f * Mathf.PI * f / Rate;
                    float saw = Mathf.Sin(phase) + 0.5f * Mathf.Sin(2 * phase) + 0.33f * Mathf.Sin(3 * phase) + 0.2f * Mathf.Sin(4 * phase);
                    float env = Mathf.Clamp01(gt * 6f) * Mathf.Clamp01((0.95f - gt) * 4f);
                    groan = saw * env * 0.35f;
                }
                lp += (Noise(rng) - lp) * 0.04f;
                float swoosh = lp * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.0f)) * 1.4f;
                return latch + groan + swoosh;
            }, 21);
        }

        // Room door shutting: swoosh, a heavy thud and the latch catching
        private static AudioClip MakeDoorClose()
        {
            float lp = 0f;
            return Render("DoorClose", 0.8f, (t, rng) =>
            {
                lp += (Noise(rng) - lp) * 0.05f;
                float swoosh = t < 0.18f ? lp * Mathf.Sin(Mathf.PI * t / 0.18f) * 0.8f : 0f;
                float d = t - 0.16f;
                float thud = d > 0f
                    ? Mathf.Sin(2f * Mathf.PI * 68f * d) * Mathf.Exp(-d * 10f) + 0.5f * Mathf.Sin(2f * Mathf.PI * 132f * d) * Mathf.Exp(-d * 16f)
                      + lp * Mathf.Exp(-d * 40f) * 1.5f
                    : 0f;
                float latch = Click(t, 0.2f, 3100f, 110f) * 0.5f;
                return swoosh + thud + latch;
            }, 22);
        }

        // Cabinet door: small click, a short rattle and a little squeak of the hinge
        private static AudioClip MakeCabinetOpen()
        {
            float phase = 0f;
            return Render("CabinetOpen", 0.55f, (t, rng) =>
            {
                float click = Click(t, 0f, 4200f, 140f) * 0.7f;
                float rattle = t < 0.25f ? Noise(rng) * Mathf.Pow(Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 22f * t)), 8f) * (1f - t / 0.25f) * 0.5f : 0f;
                float st = t - 0.08f;
                float squeak = 0f;
                if (st > 0f && st < 0.35f)
                {
                    float f = 1150f + 500f * (st / 0.35f) + 60f * Mathf.Sin(st * 90f);
                    phase += 2f * Mathf.PI * f / Rate;
                    squeak = (Mathf.Sin(phase) + 0.3f * Mathf.Sin(2 * phase)) * Mathf.Sin(Mathf.PI * st / 0.35f) * 0.25f;
                }
                return click + rattle + squeak;
            }, 23);
        }

        // Cabinet door shutting: a light wooden clack
        private static AudioClip MakeCabinetClose()
        {
            float bp = 0f, lp = 0f;
            return Render("CabinetClose", 0.3f, (t, rng) =>
            {
                float n = Noise(rng);
                lp += (n - lp) * 0.3f;
                bp = lp - bp * 0.2f;
                float clack = bp * Mathf.Exp(-t * 60f);
                float body = Mathf.Sin(2f * Mathf.PI * 310f * t) * Mathf.Exp(-t * 28f) * 0.6f;
                return clack + body;
            }, 24);
        }

        // Front door unlocking: chains rattling and sliding off, then the padlock dropping
        private static AudioClip MakeUnlock()
        {
            const float length = 2.0f;
            // Pre-compute random clink times and pitches (a chain is many small metal links hitting each other)
            var r = new System.Random(77);
            int clinkCount = 70;
            var times = new float[clinkCount];
            var pitch = new float[clinkCount];
            var amp = new float[clinkCount];
            for (int i = 0; i < clinkCount; i++)
            {
                // dense rattle at the start, a burst when the chain falls (~0.95 s), a few last links
                double u = r.NextDouble();
                times[i] = u < 0.55 ? (float)(r.NextDouble() * 0.8) : u < 0.9 ? 0.9f + (float)(r.NextDouble() * 0.35) : 1.25f + (float)(r.NextDouble() * 0.5);
                pitch[i] = 1800f + (float)r.NextDouble() * 3200f;
                amp[i] = 0.35f + (float)r.NextDouble() * 0.65f;
            }
            float lp = 0f;
            return Render("ChainUnlock", length, (t, rng) =>
            {
                float metal = 0f;
                for (int i = 0; i < clinkCount; i++)
                {
                    float d = t - times[i];
                    if (d < 0f || d > 0.09f) continue;
                    float e = Mathf.Exp(-d * 55f) * amp[i];
                    metal += e * (Mathf.Sin(2f * Mathf.PI * pitch[i] * d)
                                + 0.6f * Mathf.Sin(2f * Mathf.PI * pitch[i] * 1.73f * d)
                                + 0.35f * Mathf.Sin(2f * Mathf.PI * pitch[i] * 2.61f * d));
                }
                // chain landing on the floor + the padlock dropping
                lp += (Noise(rng) - lp) * 0.06f;
                float d1 = t - 0.95f, d2 = t - 1.5f;
                float thud = (d1 > 0f ? (Mathf.Sin(2f * Mathf.PI * 90f * d1) * 0.6f + lp) * Mathf.Exp(-d1 * 14f) : 0f)
                           + (d2 > 0f ? (Mathf.Sin(2f * Mathf.PI * 140f * d2) + 0.5f * Mathf.Sin(2f * Mathf.PI * 760f * d2)) * Mathf.Exp(-d2 * 9f) * 0.8f : 0f);
                return metal * 0.5f + thud;
            }, 25);
        }

        // Ghost wail: three slightly out-of-tune voices that rise into a thin shriek and sink back,
        // with breath noise and a hollow echo. Softer and stranger than a plain scream.
        private static AudioClip MakeScream()
        {
            const float length = 2.4f;
            int count = (int)(Rate * length);
            var dry = new float[count];
            var rng = new System.Random(26);
            double p1 = 0, p2 = 0, p3 = 0;
            float hp = 0f, prev = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / Rate;
                float k = t / length;
                float glide = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 1.25f)); // up, then down
                float baseF = 300f + 520f * glide + 35f * Mathf.Sin(2f * Mathf.PI * 5.2f * t) + 15f * Mathf.Sin(2f * Mathf.PI * 13f * t);
                p1 += 2 * System.Math.PI * baseF / Rate;
                p2 += 2 * System.Math.PI * baseF * 1.013 / Rate;
                p3 += 2 * System.Math.PI * baseF * 0.497 / Rate; // a ghostly undertone an octave down
                float voice = (float)(System.Math.Sin(p1) + 0.45 * System.Math.Sin(2 * p1) + 0.8 * System.Math.Sin(p2) + 0.35 * System.Math.Sin(p3));

                float n = (float)rng.NextDouble() * 2f - 1f;
                hp = 0.9f * (hp + n - prev);
                prev = n;

                float env = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((length - t) / 0.7f);
                dry[i] = (float)System.Math.Tanh((voice * 0.35f + hp * 0.35f * (0.4f + glide)) * env * 1.5f);
            }

            // Two echoes for a hollow, far-away feel
            var data = new float[count];
            int d1 = (int)(0.13f * Rate), d2 = (int)(0.29f * Rate);
            float peak = 0.0001f;
            for (int i = 0; i < count; i++)
            {
                float v = dry[i] + (i >= d1 ? dry[i - d1] * 0.45f : 0f) + (i >= d2 ? dry[i - d2] * 0.3f : 0f);
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            for (int i = 0; i < count; i++) data[i] *= 0.9f / peak;

            AudioClip clip = AudioClip.Create("GhostWail", count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
