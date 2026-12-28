// TimeEffects: one place that decides the game speed during short time effects.
//
// Hit-stop, near-miss slow motion, the ease back in after a level-up, the boss films and Bullet Time each ask
// for a time scale on their own channel. The slowest request wins, and when every
// effect has let go the game runs at full speed again. Effects can overlap without
// one of them putting back a stale speed after another has finished.
//
// Pause, level-up picks, photo mode and game over still set Time.timeScale
// themselves; while any of those is on, requests are remembered but not applied.

using UnityEngine;

namespace StarlitTides
{
    public enum TimeEffect { HitStop, NearMiss, LevelEase, Cinematic, BulletTime }

    public static class TimeEffects
    {
        const int Count = 5;
        static readonly float[] scales = new float[Count];
        static readonly bool[] active = new bool[Count];

        public static void Set(TimeEffect effect, float scale)
        {
            scales[(int)effect] = Mathf.Clamp01(scale);
            active[(int)effect] = true;
            Apply();
        }

        public static void Clear(TimeEffect effect)
        {
            if (!active[(int)effect]) return;
            active[(int)effect] = false;
            Apply();
        }

        // Forgets every request without touching the time scale (new run, resume, leaving photo mode).
        public static void ClearAll()
        {
            for (int i = 0; i < Count; i++) active[i] = false;
        }

        static void Apply()
        {
            GameManager game = GameManager.Instance;
            if (game != null && !game.IsPlaying) return;
            if (PhotoMode.IsActive) return;

            float scale = 1f;
            for (int i = 0; i < Count; i++)
                if (active[i] && scales[i] < scale) scale = scales[i];
            Time.timeScale = scale;
        }
    }
}
