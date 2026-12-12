using UnityEngine;

namespace RoomBattle
{
    internal static class BattleAudio
    {
        private static AudioClip _launch;
        private static AudioClip _throw;
        private static AudioClip _blast;
        private static AudioClip _sniper;

        internal static void Warn(Vector3 point) =>
            Play(point, _throw ? _throw : (_throw = Create("Throw", 0.13f, 440f, 210f, 0.22f)), 0.36f, false);

        public static void Launch(Vector3 point, WeaponType weapon)
        {
            if (WeaponBalance.Get(weapon).hitscan)
                Play(point, _sniper ? _sniper : (_sniper = Create("Ranged shot", 0.11f, 900f, 150f, 0.8f)), 0.55f);
            else if (BattleProjectile.IsTimedGrenade(weapon))
                Play(point, _throw ? _throw : (_throw = Create("Throw", 0.13f, 440f, 210f, 0.22f)), 0.30f);
            else
                Play(point, _launch ? _launch : (_launch = Create("Rocket launch", 0.22f, 210f, 78f, 0.42f)), 0.45f);
        }

        public static void Explosion(Vector3 point, WeaponType weapon)
        {
            var volume = weapon == WeaponType.HeavyRocket ? 0.68f : 0.48f;
            Play(point, _blast ? _blast : (_blast = Create("Toy explosion", 0.52f, 115f, 30f, 0.50f)), volume);
        }

        private static readonly AudioSource[] Voices = new AudioSource[10];
        private static int _voice;
        private static void Play(Vector3 point, AudioClip clip, float volume, bool spatial = true)
        {
            _voice = (_voice + 1) % Voices.Length;
            var source = Voices[_voice];
            if (!source)
            {
                source = Voices[_voice] = new GameObject("Battle audio").AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.dopplerLevel = 0f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 0.25f;
                source.maxDistance = 4f;
            }
            source.transform.position = point;
            source.spatialBlend = spatial ? 1f : 0f;
            source.clip = clip;
            source.volume = volume;
            source.Play();
        }

        private static AudioClip Create(string name, float duration, float startHz, float endHz, float noise)
        {
            const int sampleRate = 24000;
            var samples = new float[Mathf.CeilToInt(sampleRate * duration)];
            var random = new System.Random(167);
            var phase = 0f;
            var filteredNoise = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)(samples.Length - 1);
                phase += 2f * Mathf.PI * Mathf.Lerp(startHz, endHz, t) / sampleRate;
                filteredNoise = Mathf.Lerp(filteredNoise, (float)(random.NextDouble() * 2.0 - 1.0), 0.28f);
                var envelope = Mathf.Min(1f, t * 80f) * Mathf.Pow(1f - t, 3f);
                samples[i] = (Mathf.Sin(phase) * (1f - noise) + filteredNoise * noise) * envelope;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
