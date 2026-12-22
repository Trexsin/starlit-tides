// MasterBus: the last stage of the mix, on the AudioListener (Unity hands it the finished mix).
//
// 1. A warm tilt: a soft shelf ~3 dB down above ~6 kHz, so no tap, splash or chime is ever glassy or
//    sharp on headphones.
// 2. A gentle "glue" compressor: 2.5:1 above -18 dBFS with an 8 dB soft knee, a 25 ms attack and a slow
//    400 ms release. Stacked sounds (a chord of orbs over a splash over the music) lean into each other
//    instead of jumping out, and nothing in the game ever gets suddenly loud.
// 3. A peak limiter at -1 dBFS (the usual true-peak ceiling for games) that eases back over 150 ms.
// 4. A soft saturator as the very last safety, so even a freak pile-up rounds off instead of crackling.
// Quiet passages pass through untouched (no makeup gain, no pumping).
//
// OnAudioFilterRead runs on the audio thread: only plain maths in here.

using UnityEngine;

namespace StarlitTides
{
    [DisallowMultipleComponent]
    public class MasterBus : MonoBehaviour
    {
        const float ThresholdDb = -18f, Ratio = 2.5f, KneeDb = 8f, Ceiling = 0.89f;   // 0.89 = -1 dBFS
        const float ShelfCut = 0.3f;   // the share of the top end taken away (about -3 dB)

        float sampleRate = 48000f;
        float env, limGain = 1f;
        float atk, rel, limRel, shelfA;
        readonly float[] shelfLp = new float[8];

        /// <summary>Puts the bus on the scene's AudioListener (once). Safe to call every few seconds.</summary>
        public static void Ensure()
        {
            AudioListener listener = FindAnyObjectByType<AudioListener>();
            if (listener != null && listener.GetComponent<MasterBus>() == null) listener.gameObject.AddComponent<MasterBus>();
        }

        void Awake() { Coefficients(AudioSettings.outputSampleRate); }

        void Update()
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate != (int)sampleRate) Coefficients(rate);
        }

        void Coefficients(int rate)
        {
            sampleRate = Mathf.Max(8000, rate);
            atk = Mathf.Exp(-1f / (0.025f * sampleRate));
            rel = Mathf.Exp(-1f / (0.4f * sampleRate));
            shelfA = 1f - Mathf.Exp(-2f * Mathf.PI * 6000f / sampleRate);
            limRel = Mathf.Exp(-1f / (0.15f * sampleRate));
        }

        static float GainDb(float levelDb)
        {
            float over = levelDb - ThresholdDb;
            if (over <= -KneeDb * 0.5f) return 0f;
            if (over >= KneeDb * 0.5f) return over * (1f / Ratio - 1f);
            float x = over + KneeDb * 0.5f;                              // inside the knee: a smooth curve
            return (1f / Ratio - 1f) * x * x / (2f * KneeDb);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (channels <= 0) return;
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float x = data[i + c];
                    if (c < 8)
                    {
                        shelfLp[c] += shelfA * (x - shelfLp[c]);
                        x -= ShelfCut * (x - shelfLp[c]);
                        data[i + c] = x;
                    }
                    float a = x; if (a < 0f) a = -a;
                    if (a > peak) peak = a;
                }

                // Glue: a smoothed level, then the knee curve.
                env = peak > env ? atk * env + (1f - atk) * peak : rel * env + (1f - rel) * peak;
                float g = 1f;
                if (env > 0.05f)   // below -26 dBFS nothing can be over the knee: skip the maths
                    g = Mathf.Pow(10f, GainDb(20f * Mathf.Log10(env)) / 20f);

                // Limiter: clamp at once, let go slowly.
                float p = peak * g;
                float need = p > Ceiling ? Ceiling / p : 1f;
                limGain = need < limGain ? need : limRel * limGain + (1f - limRel);
                g *= limGain;

                for (int c = 0; c < channels; c++)
                {
                    float y = data[i + c] * g;
                    // Soft saturation above 0.8 only (transparent below it).
                    float ay = y < 0f ? -y : y;
                    if (ay > 0.8f)
                    {
                        float s = 0.8f + 0.2f * (float)System.Math.Tanh((ay - 0.8f) / 0.2f);
                        y = y < 0f ? -s : s;
                    }
                    data[i + c] = y;
                }
            }
        }
    }
}
