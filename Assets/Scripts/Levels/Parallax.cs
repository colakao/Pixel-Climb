using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>
    /// Back wall parallax: the layer follows the camera by a share (depth), so it moves slower than the rooms when
    /// the camera moves. heroInfluence (off by default) adds a drift from the knight's position.
    /// </summary>
    public class Parallax : MonoBehaviour
    {
        [Tooltip("0 = moves with the level (no depth), 1 = stuck to the camera (infinitely far)")]
        [Range(0f, 1f)] public float depth = 0.4f;
        [Tooltip("How much the knight's position (vs the camera) drives it; 0 = camera only")]
        [Range(0f, 1f)] public float heroInfluence = 0f; // the camera moves now; raise for extra drift

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector2 c = cam.transform.position;
            var hero = PlayerController.Instance;
            if (hero != null) c += ((Vector2)hero.transform.position - c) * heroInfluence;
            transform.localPosition = new Vector3(c.x * depth, c.y * depth, 0f);
        }
    }
}
