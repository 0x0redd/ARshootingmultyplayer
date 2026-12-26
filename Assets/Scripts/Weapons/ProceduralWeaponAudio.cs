using UnityEngine;

namespace VRFps.Weapons
{
    /// <summary>
    /// Generates lightweight procedural AudioClips so the prototype has immediate gunshot,
    /// reload, empty-click, and target-hit audio even before external audio packs are imported.
    /// </summary>
    public static class ProceduralWeaponAudio
    {
        private static AudioClip _gunshotClip;
        private static AudioClip _reloadClip;
        private static AudioClip _emptyClip;
        private static AudioClip _hitDingClip;
        private static AudioClip _bullseyeClip;

        public static AudioClip GunshotClip => _gunshotClip != null ? _gunshotClip : (_gunshotClip = CreateGunshotClip());
        public static AudioClip ReloadClip => _reloadClip != null ? _reloadClip : (_reloadClip = CreateReloadClip());
        public static AudioClip EmptyClip => _emptyClip != null ? _emptyClip : (_emptyClip = CreateEmptyClip());
        public static AudioClip HitDingClip => _hitDingClip != null ? _hitDingClip : (_hitDingClip = CreateToneClip("HitDing", 0.09f, 920f, 1280f, 0.35f));
        public static AudioClip BullseyeClip => _bullseyeClip != null ? _bullseyeClip : (_bullseyeClip = CreateToneClip("BullseyeDing", 0.16f, 1320f, 1760f, 0.45f));

        private static AudioClip CreateGunshotClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.18f;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(42);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 26f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(170f, 55f, t / duration) * t);
                data[i] = Mathf.Clamp((noise * 0.65f + punch * 0.55f) * env * 0.7f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProceduralGunshot", count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateReloadClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.24f;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float click1 = t < 0.06f ? Mathf.Exp(-t * 60f) * Mathf.Sin(2f * Mathf.PI * 520f * t) : 0f;
                float t2 = t - 0.12f;
                float click2 = t2 >= 0f ? Mathf.Exp(-t2 * 45f) * Mathf.Sin(2f * Mathf.PI * 780f * t2) : 0f;
                data[i] = Mathf.Clamp((click1 + click2) * 0.45f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProceduralReload", count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateEmptyClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.05f;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 95f);
                data[i] = Mathf.Sin(2f * Mathf.PI * 1450f * t) * env * 0.35f;
            }

            AudioClip clip = AudioClip.Create("ProceduralEmptyClick", count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateToneClip(string name, float duration, float startFreq, float endFreq, float gain)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float progress = t / duration;
                float freq = Mathf.Lerp(startFreq, endFreq, progress);
                float env = Mathf.Exp(-t * 16f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * gain;
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
