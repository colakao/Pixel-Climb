using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>Temporary items (rewards on risky spots): '+' heart (+1 life), 'u' shield (blocks 1 hit),
    /// 'x' long sword (more throw range). Shield and long sword last until you lose a life.</summary>
    public class Pickup : MonoBehaviour
    {
        public enum Kind { Heart, Shield, LongSword }

        public static event System.Action<Kind> Collected;

        public Kind kind;
        private Vector3 _home;

        public static void Create(int x, int y, Kind kind, LevelTiles t, Transform parent)
        {
            var go = new GameObject($"Pickup {kind}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y + 0.8f, 0f);
            var p = go.AddComponent<Pickup>();
            p.kind = kind;
            p._home = go.transform.localPosition;
            switch (kind)
            {
                case Kind.Heart:
                    SpriteLoop.Add(go.transform, t.potion, 12f, 6, Vector3.zero);
                    break;
                case Kind.Shield:
                    var s = new GameObject("Sprite").AddComponent<SpriteRenderer>();
                    s.transform.SetParent(go.transform, false);
                    s.sprite = PlayerBuffs.BubbleSprite();
                    s.sortingOrder = 6;
                    s.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
                    break;
                case Kind.LongSword:
                    var w = new GameObject("Sprite").AddComponent<SpriteRenderer>();
                    w.transform.SetParent(go.transform, false);
                    w.sprite = t.swordIcon;
                    w.color = new Color(1f, 0.92f, 0.5f);
                    w.sortingOrder = 6;
                    break;
            }
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.8f;
        }

        private void Update()
        {
            transform.localPosition = _home + Vector3.up * (Mathf.Sin(Time.time * 3f) * 0.15f);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponent<PlayerController>() == null) return;
            Collected?.Invoke(kind);
            Debris.Burst(transform.position, new Color32(255, 220, 110, 255), 12);
            Destroy(gameObject);
        }
    }
}
