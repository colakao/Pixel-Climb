using UnityEngine;

namespace Player
{
    /// <summary>
    /// Squash and stretch on the knight's sprite: stretches on jump (more with a stronger jump), squashes on landing
    /// (more after a longer fall). Draws the sprite on a child so the collider never changes size;
    /// the root SpriteRenderer stays as the source (sprite, flipX, colour) but is hidden.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(PlayerController))]
    public class SquashStretch : MonoBehaviour
    {
        [Tooltip("Stretch at a full-power jump (0.35 = 35% taller)")]
        public float jumpStretch = 0.35f;
        [Tooltip("Squash after a hard landing (0.35 = 35% wider)")]
        public float landSquash = 0.35f;
        [Tooltip("Fall speed (tiles/s) that gives the full squash")]
        public float hardLanding = 15f;
        [Tooltip("How fast it springs back")]
        public float recover = 14f;

        private SpriteRenderer _root, _visual;
        private PlayerController _player;
        private Vector2 _scale = Vector2.one;
        private bool _wasGrounded = true;
        private float _fallSpeed;

        private void Awake()
        {
            _root = GetComponent<SpriteRenderer>();
            _player = GetComponent<PlayerController>();
            _visual = new GameObject("Visual").AddComponent<SpriteRenderer>();
            _visual.transform.SetParent(transform, false);
            _visual.sortingLayerID = _root.sortingLayerID;
            _visual.sortingOrder = _root.sortingOrder;
            _visual.sharedMaterial = _root.sharedMaterial;
            _root.enabled = false;
            _player.Jumped += OnJump;
        }

        private void OnDestroy()
        {
            if (_player != null) _player.Jumped -= OnJump;
        }

        private void OnJump(float power)
        {
            _scale = new Vector2(1f - jumpStretch * 0.6f * power, 1f + jumpStretch * power);
        }

        private void FixedUpdate()
        {
            bool grounded = _player.IsGrounded;
            if (!grounded) _fallSpeed = Mathf.Max(0f, -_player._rb.linearVelocity.y);
            if (grounded && !_wasGrounded)
            {
                float k = Mathf.Clamp01(_fallSpeed / hardLanding);
                if (k > 0.1f) _scale = new Vector2(1f + landSquash * k, 1f - landSquash * 0.8f * k);
            }
            _wasGrounded = grounded;
        }

        private void LateUpdate()
        {
            _scale = Vector2.Lerp(_scale, Vector2.one, 1f - Mathf.Exp(-recover * Time.deltaTime));
            _visual.sprite = _root.sprite;
            _visual.flipX = _root.flipX;
            _visual.color = _root.color;
            _visual.transform.localScale = new Vector3(_scale.x, _scale.y, 1f);
            // Keep the feet where they are: scale about the sprite's bottom edge, not its pivot.
            float bottom = _root.sprite != null ? _root.sprite.bounds.min.y : 0f;
            _visual.transform.localPosition = new Vector3(0f, bottom * (1f - _scale.y), 0f);
        }
    }
}
