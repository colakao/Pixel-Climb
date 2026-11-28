using System.Collections;
using System.Collections.Generic;
using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>
    /// Combat room: bars over the exit ('G' cells). The room's enemies are hidden until the knight lands in the room;
    /// then, after a short pause, they pop in one by one (puff). The bars open when every one of them is dead.
    /// </summary>
    public class Gate : MonoBehaviour
    {
        public static event System.Action Opened, Started;

        public readonly List<Enemy> enemies = new List<Enemy>();
        public Rect room;
        public float pause = 0.6f, stagger = 0.3f;

        private bool _started, _spawned, _open;
        private SpriteRenderer[] _bars;

        private void Update()
        {
            if (_open) return;
            if (!_started)
            {
                var p = PlayerController.Instance;
                if (p != null && p.IsGrounded && room.Contains(p.transform.position))
                {
                    _started = true;
                    StartCoroutine(SpawnIn());
                }
                return;
            }
            if (!_spawned) return;
            foreach (var e in enemies)
                if (e != null && e.gameObject.activeSelf) return;
            _open = true;
            gameObject.SetActive(false);
            Opened?.Invoke();
        }

        private IEnumerator SpawnIn()
        {
            if (enemies.Count > 0) Started?.Invoke();
            yield return new WaitForSeconds(pause);
            foreach (var e in enemies)
            {
                if (e == null) continue;
                e.gameObject.SetActive(true);
                Debris.Burst((Vector2)e.transform.position + Vector2.up * 0.8f, Color.white, 18);
                yield return new WaitForSeconds(stagger);
            }
            _spawned = true;
        }

        /// <summary>Hides the room's enemies until the fight starts.</summary>
        public void Arm()
        {
            foreach (var e in enemies) if (e != null) e.gameObject.SetActive(false);
        }

        /// <summary>A solid bar gate over the cells (x0..x0+len-1, y), on the Floor layer so the jump arc sees it.</summary>
        public static Gate Create(int x0, int y, int len, Transform parent)
        {
            var go = new GameObject($"Gate {x0},{y}") { layer = 6 };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x0 + len / 2f, y + 0.5f, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(len, 1f);
            var sprite = BarsSprite();
            for (int i = 0; i < len; i++)
            {
                var bar = new GameObject("Bars").AddComponent<SpriteRenderer>();
                bar.transform.SetParent(go.transform, false);
                bar.transform.localPosition = new Vector3(i + 0.5f - len / 2f, 0f, 0f);
                bar.sprite = sprite;
                bar.sortingOrder = 6;
            }
            return go.AddComponent<Gate>();
        }

        private static Sprite _barsSprite;

        /// <summary>8x8 iron bar with a cross band, dark iron with a light edge.</summary>
        private static Sprite BarsSprite()
        {
            if (_barsSprite != null) return _barsSprite;
            var tex = new Texture2D(8, 8) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            var light = new Color32(124, 122, 140, 255);
            var dark = new Color32(28, 26, 38, 255);
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                Color c = clear;
                if (x == 2 || x == 4) c = dark;
                if (x == 3) c = light;
                if (y == 3 || y == 4) c = y == 4 ? (Color)light : (Color)dark;
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return _barsSprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
