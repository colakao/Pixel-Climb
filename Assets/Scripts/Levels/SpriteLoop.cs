using UnityEngine;

namespace Levels
{
    /// <summary>Plays a list of frames on a SpriteRenderer (looping, or once and hold the last frame).</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteLoop : MonoBehaviour
    {
        public Sprite[] frames;
        public float fps = 10f;
        public bool loop = true;

        private SpriteRenderer _sr;
        private float _t;

        /// <summary>A child sprite that animates.</summary>
        public static SpriteLoop Add(Transform parent, Sprite[] frames, float fps, int order, Vector3 localPos)
        {
            var go = new GameObject("Sprite");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            if (frames != null && frames.Length > 0) sr.sprite = frames[0];
            var loop = go.AddComponent<SpriteLoop>();
            loop.frames = frames;
            loop.fps = fps;
            return loop;
        }

        public SpriteRenderer Renderer => _sr != null ? _sr : (_sr = GetComponent<SpriteRenderer>());

        public void Restart() => _t = 0f;

        private void Update()
        {
            if (frames == null || frames.Length == 0) return;
            _t += Time.deltaTime;
            int i = (int)(_t * fps);
            Renderer.sprite = frames[loop ? i % frames.Length : Mathf.Min(i, frames.Length - 1)];
        }
    }
}
