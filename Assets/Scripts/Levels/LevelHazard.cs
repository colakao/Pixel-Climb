using System;
using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>On the hazards tilemap (spikes): tells listeners when the player touches it. Enemies use Hit() too.</summary>
    public class LevelHazard : MonoBehaviour
    {
        public static event Action PlayerHit;

        public static void Hit() => PlayerHit?.Invoke();

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponent<PlayerController>() != null) Hit();
        }
    }
}
