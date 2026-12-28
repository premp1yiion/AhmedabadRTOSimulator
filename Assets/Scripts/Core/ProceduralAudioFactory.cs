using UnityEngine;

namespace AhmedabadRTO
{
    public static class ProceduralAudioFactory
    {
        private const int SampleRate = 22050;

        public static AudioClip CreateEngineLoopClip()
        {
            float duration = 1.0f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float baseFreq = 54f; // warm 4-cylinder compact hatchback fundamental

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float s =
                    Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.42f +
                    Mathf.Sin(2f * Mathf.PI * baseFreq * 2f * t) * 0.28f +
                    Mathf.Sin(2f * Mathf.PI * baseFreq * 3f * t) * 0.14f +
                    Mathf.Sin(2f * Mathf.PI * baseFreq * 4f * t) * 0.08f;
                float pulse = 0.86f + 0.14f * Mathf.Sin(2f * Mathf.PI * 14f * t);
                data[i] = Mathf.Clamp(s * pulse, -1f, 1f);
            }

            var clip = AudioClip.Create("Proc_EngineLoop", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateIndicatorTickClip(bool highPitch)
        {
            float duration = 0.055f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float freq = highPitch ? 1150f : 860f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 85f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * freq * 2.1f * t) * 0.2f) * env;
            }
            var clip = AudioClip.Create(highPitch ? "Proc_Tick" : "Proc_Tock", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateGearShiftClip()
        {
            float duration = 0.14f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(101);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 36f);
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 80f, t / duration) * t);
                float click = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 95f) * 0.45f;
                data[i] = Mathf.Clamp((thud * 0.55f + click) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("Proc_GearShift", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateTireSlipLoopClip()
        {
            float duration = 1.0f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(42);
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                float filtered = prev * 0.72f + white * 0.28f;
                prev = filtered;
                float squeal = Mathf.Sin(2f * Mathf.PI * 1080f * t) * 0.18f;
                data[i] = Mathf.Clamp(filtered * 0.45f + squeal, -1f, 1f);
            }
            var clip = AudioClip.Create("Proc_TireSlip", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateBrakeSoundClip()
        {
            float duration = 0.4f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(77);
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                prev = prev * 0.85f + white * 0.15f;
                float env = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
                data[i] = prev * env * 0.35f;
            }
            var clip = AudioClip.Create("Proc_Brake", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateCollisionClip()
        {
            float duration = 0.32f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(303);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 14f);
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 38f, t / duration) * t);
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 28f) * 0.5f;
                data[i] = Mathf.Clamp((body * 0.7f + noise) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("Proc_Collision", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateParkingBeepClip()
        {
            float duration = 0.10f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Min(1f, t * 120f) * Mathf.Min(1f, (duration - t) * 120f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 1960f * t) * 0.35f * env;
            }
            var clip = AudioClip.Create("Proc_ParkingBeep", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateChimeClip(bool positive)
        {
            float duration = 0.42f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float f1 = positive ? 523.25f : 330f;
            float f2 = positive ? 659.25f : 260f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float freq = t < 0.16f ? f1 : f2;
                float localT = t < 0.16f ? t : t - 0.16f;
                float env = Mathf.Exp(-localT * 9f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.32f * env;
            }
            var clip = AudioClip.Create(positive ? "Proc_ChimePass" : "Proc_ChimeWarn", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateAmbienceLoopClip()
        {
            float duration = 3.0f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(909);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.992f + white * 0.008f;
                float breeze = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * (t / duration));
                data[i] = lp * breeze * 0.45f;
            }
            var clip = AudioClip.Create("Proc_Ambience", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateHornLoopClip()
        {
            // Authentic dual-tone Indian compact hatchback horn (410 Hz + 510 Hz)
            float duration = 0.5f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float s1 = Mathf.Sin(2f * Mathf.PI * 410f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 820f * t) + 0.15f * Mathf.Sin(2f * Mathf.PI * 1230f * t);
                float s2 = Mathf.Sin(2f * Mathf.PI * 510f * t) + 0.32f * Mathf.Sin(2f * Mathf.PI * 1020f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 1530f * t);
                data[i] = Mathf.Clamp((s1 + s2) * 0.22f, -1f, 1f);
            }
            var clip = AudioClip.Create("Proc_Horn", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateSeatbeltClickClip()
        {
            float duration = 0.12f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(515);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float click1 = Mathf.Exp(-t * 110f) * Mathf.Sin(2f * Mathf.PI * 1650f * t);
                float click2 = t > 0.045f ? Mathf.Exp(-(t - 0.045f) * 95f) * Mathf.Sin(2f * Mathf.PI * 2200f * (t - 0.045f)) : 0f;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 140f) * 0.25f;
                data[i] = Mathf.Clamp((click1 * 0.6f + click2 * 0.7f + noise) * 0.55f, -1f, 1f);
            }
            var clip = AudioClip.Create("Proc_SeatbeltClick", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateHandbrakeRatchetClip()
        {
            float duration = 0.16f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float ratchet = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float tk = t - k * 0.032f;
                    if (tk >= 0f) ratchet += Mathf.Exp(-tk * 160f) * Mathf.Sin(2f * Mathf.PI * (900f + k * 90f) * tk);
                }
                data[i] = Mathf.Clamp(ratchet * 0.45f, -1f, 1f);
            }
            var clip = AudioClip.Create("Proc_Handbrake", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
