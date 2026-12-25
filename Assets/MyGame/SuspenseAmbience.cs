namespace FpsHorrorKit
{
    using UnityEngine;

    /// <summary>
    /// Endless suspense background music made in code while it plays:
    /// a low dissonant drone, wind-like noise, eerie high tones that slowly bend,
    /// and a distant boom now and then. It never repeats exactly.
    /// To use a real music file instead, put an AudioClip named "BGM" in a Resources folder.
    /// </summary>
    public class SuspenseAmbience
    {
        private const int Rate = 44100;

        private readonly System.Random rng = new System.Random();
        private long sample;

        // drone
        private double p1, p2, p3, p4;
        // wind
        private float wind, wind2;
        // eerie tone event
        private double eeriePhase, eeriePhase2;
        private float eerieFreq, eerieTime = -1f, eerieLength, nextEerie = 4f;
        // boom event
        private double boomPhase;
        private float boomTime = -1f, nextBoom = 14f, boomNoise;

        public static AudioSource Create(GameObject owner, float volume)
        {
            var source = owner.AddComponent<AudioSource>();
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.ignoreListenerPause = true;

            AudioClip file = Resources.Load<AudioClip>("BGM");
            if (file != null)
            {
                source.clip = file;
            }
            else
            {
                var generator = new SuspenseAmbience();
                source.clip = AudioClip.Create("SuspenseAmbience", Rate * 600, 1, Rate, true, generator.Read);
            }
            source.Play();
            return source;
        }

        // Called on the audio thread: pure math only, no Unity objects.
        private void Read(float[] data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)sample / Rate;
                sample++;

                // Low drone: a fundamental, a slow beating copy and a dissonant minor second
                p1 += 2 * System.Math.PI * 55.0 / Rate;
                p2 += 2 * System.Math.PI * 55.4 / Rate;
                p3 += 2 * System.Math.PI * 58.3 / Rate;
                p4 += 2 * System.Math.PI * 110.6 / Rate;
                float drone = 0.20f * (float)System.Math.Sin(p1)
                            + 0.14f * (float)System.Math.Sin(p2)
                            + 0.09f * (float)System.Math.Sin(p3) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.045f * t))
                            + 0.05f * (float)System.Math.Sin(p4) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.027f * t + 1f));

                // Wind: noise through two smoothing stages with a slowly moving cutoff
                float n = (float)rng.NextDouble() * 2f - 1f;
                float cutoff = 0.012f + 0.01f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.06f * t));
                wind += (n - wind) * cutoff;
                wind2 += (wind - wind2) * cutoff;
                float windOut = wind2 * 2.2f * (0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 0.037f * t));

                // Eerie high tone that bends down and fades in and out
                float eerie = 0f;
                if (eerieTime < 0f && t >= nextEerie)
                {
                    float[] notes = { 622f, 659f, 698f, 740f, 831f, 880f };
                    eerieFreq = notes[rng.Next(notes.Length)];
                    eerieLength = 5f + (float)rng.NextDouble() * 4f;
                    eerieTime = 0f;
                }
                if (eerieTime >= 0f)
                {
                    float k = eerieTime / eerieLength;
                    float f = eerieFreq * (1f - 0.035f * k);
                    eeriePhase += 2 * System.Math.PI * f / Rate;
                    eeriePhase2 += 2 * System.Math.PI * f * 1.059 / Rate; // a semitone above: unsettling
                    float env = Mathf.Pow(Mathf.Sin(Mathf.PI * k), 2f);
                    float tremolo = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 4.5f * eerieTime);
                    eerie = (0.045f * (float)System.Math.Sin(eeriePhase) + 0.025f * (float)System.Math.Sin(eeriePhase2)) * env * tremolo;
                    eerieTime += 1f / Rate;
                    if (eerieTime >= eerieLength)
                    {
                        eerieTime = -1f;
                        nextEerie = t + 6f + (float)rng.NextDouble() * 10f;
                    }
                }

                // Distant boom, like something heavy falling somewhere in the house
                float boom = 0f;
                if (boomTime < 0f && t >= nextBoom) boomTime = 0f;
                if (boomTime >= 0f)
                {
                    boomPhase += 2 * System.Math.PI * (42.0 - 10.0 * boomTime) / Rate;
                    boomNoise += (n - boomNoise) * 0.03f;
                    float env = Mathf.Exp(-boomTime * 2.5f) * Mathf.Clamp01(boomTime * 60f);
                    boom = ((float)System.Math.Sin(boomPhase) * 0.35f + boomNoise * 0.6f) * env;
                    boomTime += 1f / Rate;
                    if (boomTime > 2.5f)
                    {
                        boomTime = -1f;
                        nextBoom = t + 18f + (float)rng.NextDouble() * 20f;
                    }
                }

                float mix = drone + windOut + eerie + boom;
                data[i] = (float)System.Math.Tanh(mix * 1.2f) * 0.8f;
            }
        }
    }
}
