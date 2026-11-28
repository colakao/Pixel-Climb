using UnityEngine;

namespace Player
{
    /// <summary>Temporary item effects on the knight: shield bubble (blocks one hit) and long sword (more range).
    /// Cleared when he loses a life.</summary>
    public class PlayerBuffs : MonoBehaviour
    {
        public float swordBonus; // extra throw range, cells

        private SpriteRenderer _bubble;

        public bool Shield
        {
            get => _bubble != null && _bubble.enabled;
            set
            {
                if (_bubble == null)
                {
                    _bubble = new GameObject("Shield bubble").AddComponent<SpriteRenderer>();
                    _bubble.transform.SetParent(transform, false);
                    _bubble.sprite = BubbleSprite();
                    _bubble.sortingOrder = 18;
                }
                _bubble.enabled = value;
            }
        }

        public void Clear()
        {
            Shield = false;
            swordBonus = 0f;
        }

        private void Update()
        {
            if (_bubble != null && _bubble.enabled)
                _bubble.color = new Color(1f, 1f, 1f, 0.55f + Mathf.Sin(Time.time * 6f) * 0.2f);
        }

        private static Sprite _bubbleSprite;

        /// <summary>24x24 px ring, light blue.</summary>
        public static Sprite BubbleSprite()
        {
            if (_bubbleSprite != null) return _bubbleSprite;
            var tex = new Texture2D(24, 24) { filterMode = FilterMode.Point };
            for (int y = 0; y < 24; y++)
            for (int x = 0; x < 24; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(12f, 12f));
                Color c = new Color(0, 0, 0, 0);
                if (d <= 11.5f && d > 10.3f) c = new Color(0.75f, 0.92f, 1f, 1f);
                else if (d <= 10.3f) c = new Color(0.55f, 0.8f, 1f, 0.18f);
                if (x == 7 && y == 16 || x == 8 && y == 17) c = Color.white; // shine
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return _bubbleSprite = Sprite.Create(tex, new Rect(0, 0, 24, 24), new Vector2(0.5f, 0.5f), 8f);
        }
    }
}
