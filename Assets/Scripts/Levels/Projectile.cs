using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>An arrow or shot: flies straight, hurts the knight, stops at stone and wooden ledges.</summary>
    public class Projectile : MonoBehaviour
    {
        private Vector2 _v;
        private float _gravity;
        private float _until;
        private int _floorMask;

        private static Sprite _arrow, _orb;

        /// <summary>A lobbed glob (falls with gravity), e.g. slime spit.</summary>
        public static void Lob(Vector2 at, Vector2 velocity, float gravity, Color color, Transform parent)
        {
            Fire(at, velocity, false, parent);
            var p = parent.GetChild(parent.childCount - 1).GetComponent<Projectile>();
            p._gravity = gravity;
            var sr = p.GetComponent<SpriteRenderer>();
            sr.color = color;
            p.transform.localScale = new Vector3(1.3f, 1.3f, 1f);
        }

        public static void Fire(Vector2 at, Vector2 velocity, bool arrow, Transform parent)
        {
            var go = new GameObject(arrow ? "Arrow" : "Shot");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = arrow ? Arrow() : Orb();
            sr.sortingOrder = 12;
            if (arrow) go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg + 90f);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.3f;
            go.AddComponent<LevelHazard>().sendBack = false; // an enemy attack: lose a life, stay put
            var p = go.AddComponent<Projectile>();
            p._v = velocity;
            p._until = Time.time + 4f;
            p._floorMask = LayerMask.GetMask("Floor");
        }

        private void Update()
        {
            _v.y -= _gravity * Time.deltaTime;
            transform.position += (Vector3)(_v * Time.deltaTime);
            if (Time.time > _until || Physics2D.OverlapPoint(transform.position, _floorMask) != null) Destroy(gameObject);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponent<PlayerController>() != null) Destroy(gameObject); // LevelHazard already hit him
        }

        /// <summary>3x8 px arrow pointing down (rotated to its flight).</summary>
        private static Sprite Arrow()
        {
            if (_arrow != null) return _arrow;
            var tex = new Texture2D(3, 8) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            var shaft = new Color32(150, 110, 70, 255);
            var tip = new Color32(220, 225, 235, 255);
            var fletch = new Color32(220, 70, 80, 255);
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 3; x++)
            {
                Color c = clear;
                if (x == 1) c = shaft;
                if (y <= 1 && (x == 1 || y == 1)) c = tip;          // head at the bottom
                if (y >= 6 && x != 1) c = fletch;
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return _arrow = Sprite.Create(tex, new Rect(0, 0, 3, 8), new Vector2(0.5f, 0.5f), 8f);
        }

        /// <summary>4x4 px glowing orb.</summary>
        private static Sprite Orb()
        {
            if (_orb != null) return _orb;
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
            {
                bool corner = (x == 0 || x == 3) && (y == 0 || y == 3);
                bool core = (x == 1 || x == 2) && (y == 1 || y == 2);
                tex.SetPixel(x, y, corner ? new Color(0, 0, 0, 0) : core ? new Color32(255, 240, 160, 255) : new Color32(240, 120, 60, 255));
            }
            tex.Apply();
            return _orb = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
