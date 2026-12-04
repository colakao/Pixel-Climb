using UnityEngine;

namespace Player
{
    /// <summary>
    /// Game time: freeze frames on hits (Freeze) and slow motion while aiming a jump (SlowMo).
    /// One place sets Time.timeScale so the two don't fight. Physics steps shrink with the time scale so slow motion
    /// stays smooth.
    /// </summary>
    public class HitStop : MonoBehaviour
    {
        private static HitStop _instance;
        private float _until;
        private float _slow = 1f;
        /// <summary>The physics tick at normal speed (the aim arc simulates in these steps).</summary>
        public const float BaseFixedStep = 0.02f;

        private static HitStop Instance
        {
            get
            {
                if (_instance == null) _instance = new GameObject("Time control").AddComponent<HitStop>();
                return _instance;
            }
        }

        public static void Freeze(float seconds)
        {
            Instance._until = Mathf.Max(Instance._until, Time.unscaledTime + seconds);
            Instance.Apply();
        }

        /// <summary>Slow motion on (scale &lt; 1) or off (1).</summary>
        public static void SlowMo(float scale)
        {
            Instance._slow = Mathf.Clamp(scale, 0.05f, 1f);
            Instance.Apply();
        }

        private void Apply()
        {
            bool frozen = Time.unscaledTime < _until;
            Time.timeScale = frozen ? 0f : _slow;
            Time.fixedDeltaTime = BaseFixedStep * Mathf.Max(_slow, 0.05f);
        }

        private void Update() // runs while time is stopped
        {
            if (_until > 0f && Time.unscaledTime >= _until)
            {
                _until = 0f;
                Apply();
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = BaseFixedStep;
        }
    }
}
