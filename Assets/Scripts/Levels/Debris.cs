using UnityEngine;

namespace Levels
{
    /// <summary>Small pixel bits flying out when something dies (placeholder death "explosion").</summary>
    public class Debris : MonoBehaviour
    {
        private Vector2 _v;
        private float _life, _age;
        private SpriteRenderer _sr;
        private Color _c;
        private static Sprite _pixel;

        public static void Burst(Vector2 at, Color color, int count = 14)
        {
            if (_pixel == null)
            {
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 8f); // 1 art pixel
            }
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Debris");
                go.transform.position = at;
                float size = Random.value < 0.35f ? 2f : 1f; // some 2x2 px chunks
                go.transform.localScale = new Vector3(size, size, 1f);
                var d = go.AddComponent<Debris>();
                d._sr = go.AddComponent<SpriteRenderer>();
                d._sr.sprite = _pixel;
                d._sr.sortingOrder = 12;
                d._c = i % 4 == 0 ? Color.white : color;
                d._sr.color = d._c;
                float a = Random.Range(0f, Mathf.PI * 2f);
                d._v = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.6f) * Random.Range(6f, 14f);
                d._life = Random.Range(0.3f, 0.55f);
            }
        }

        /// <summary>One drifting pixel with no gravity (wind, sparkles).</summary>
        public static void Mote(Vector2 at, Vector2 velocity, Color color, float life)
        {
            Burst(at, color, 0); // makes sure the pixel sprite exists
            var go = new GameObject("Mote");
            go.transform.position = at;
            var d = go.AddComponent<Debris>();
            d._sr = go.AddComponent<SpriteRenderer>();
            d._sr.sprite = _pixel;
            d._sr.sortingOrder = 11;
            d._c = color;
            d._sr.color = color;
            d._v = velocity;
            d._life = life;
            d._noGravity = true;
        }

        private bool _noGravity;

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= _life)
            {
                Destroy(gameObject);
                return;
            }
            if (!_noGravity) _v.y -= 40f * Time.deltaTime;
            transform.position += (Vector3)(_v * Time.deltaTime);
            var c = _c;
            c.a = _c.a * (1f - _age / _life);
            _sr.color = c;
        }
    }
}
