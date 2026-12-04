using System;
using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>
    /// 'Q' in a level: the queen's treasure (placeholder: a jewel on a pedestal). Touch it and the knight takes it; it
    /// floats over his head. Full controls while carrying it, but every hit
    /// (enemies, spikes, falling out) damages it instead of costing a life: `condition` hits and it's ruined. Bring it out
    /// through the door ('S'). Placeholder art drawn in code.
    /// </summary>
    public class Loot : MonoBehaviour
    {
        /// <summary>The loot the knight is carrying, or null.</summary>
        public static Loot Carried { get; private set; }

        /// <summary>Taken. Argument: where it stood (bottom centre of its cell).</summary>
        public static event Action<Vector3> PickedUp;

        [Tooltip("Hits it can take before it's ruined (set by LevelTest)")]
        public int condition = 3;

        private Transform _art;
        private SpriteRenderer _sr, _pedestal;
        private Vector3 _home;

        public static void Create(int x, int y, Transform parent)
        {
            var go = new GameObject("Loot") { layer = 2 }; // Ignore Raycast: the jump arc skips it
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x + 0.5f, y, 0f);
            var l = go.AddComponent<Loot>();
            l._home = go.transform.localPosition;
            l._pedestal = new GameObject("Pedestal").AddComponent<SpriteRenderer>();
            l._pedestal.transform.SetParent(go.transform, false);
            l._pedestal.sprite = Make(PedestalArt);
            l._pedestal.sortingOrder = 5;
            l._sr = new GameObject("Jewel").AddComponent<SpriteRenderer>();
            l._art = l._sr.transform;
            l._art.SetParent(go.transform, false);
            l._sr.sprite = Make(JewelArt);
            l._sr.sortingOrder = 6;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.4f, 2f);
            col.offset = new Vector2(0f, 1f);
        }

        /// <summary>Removes the carried loot (a new run rebuilds the level, and it's no longer under it).</summary>
        public static void ClearCarried()
        {
            if (Carried != null) Destroy(Carried.gameObject);
            Carried = null;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (Carried != null) return;
            var player = other.GetComponent<PlayerController>();
            if (player == null) return;
            var spot = transform.position;
            Carried = this;
            GetComponent<Collider2D>().enabled = false;
            _pedestal.transform.SetParent(transform.parent, true); // the pedestal stays behind
            transform.SetParent(player.transform, false);
            transform.localPosition = Vector3.zero;
            _sr.sortingOrder = 17; // in front of the knight
            Debris.Burst(spot + Vector3.up, new Color32(255, 90, 110, 255), 14);
            PickedUp?.Invoke(spot);
        }

        private void OnDestroy()
        {
            if (Carried == this) Carried = null;
        }

        private void Update()
        {
            // Waiting: a small bob over the pedestal. Carried: over his head. Whole art pixels, so it stays crisp.
            float bob = Mathf.Round(Mathf.Sin(Time.time * 2.5f) * 1.5f) / 8f;
            if (Carried != this) transform.localPosition = _home;
            _art.localPosition = new Vector3(0f, (Carried == this ? 1.5f : 1.7f) + bob, 0f);
        }

        // 9x8 px faceted ruby; 10x9 px gold pedestal (feet at the bottom).
        private static readonly string[] JewelArt =
        {
            "..wRRRr..",
            ".wRRRRRr.",
            "wRRRRRRRr",
            "rRRRRRRrr",
            ".rRRRRrr.",
            "..rRRrr..",
            "...rrr...",
            "....r....",
        };

        private static readonly string[] PedestalArt =
        {
            "gggggggggg",
            ".dggggggd.",
            "..dggggd..",
            "...gggg...",
            "...gggg...",
            "...dggd...",
            "..gggggg..",
            ".dggggggd.",
            "dddddddddd",
        };

        private static Sprite Make(string[] art)
        {
            int w = art[0].Length, h = art.Length;
            var tex = new Texture2D(w, h) { filterMode = FilterMode.Point };
            for (int r = 0; r < h; r++)
            for (int x = 0; x < w; x++)
            {
                Color32 c;
                switch (art[r][x])
                {
                    case 'w': c = new Color32(255, 220, 230, 255); break;
                    case 'R': c = new Color32(232, 52, 84, 255); break;
                    case 'r': c = new Color32(150, 24, 60, 255); break;
                    case 'g': c = new Color32(236, 190, 80, 255); break;
                    case 'd': c = new Color32(168, 116, 44, 255); break;
                    default: c = new Color32(0, 0, 0, 0); break;
                }
                tex.SetPixel(x, h - 1 - r, c);
            }
            tex.Apply();
            bool feet = art == PedestalArt;
            return Sprite.Create(tex, new Rect(0, 0, w, h), feet ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
