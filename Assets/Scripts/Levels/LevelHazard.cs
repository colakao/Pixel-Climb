using System;
using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>
    /// Something that hurts the knight: tells listeners when he touches it. Enemies use Hit() too.
    /// sendBack = true (spikes, saws, falling out): lose a life and go back to the checkpoint.
    /// sendBack = false (enemies, their shots): lose a life but stay where you are, with a moment of safety.
    /// </summary>
    public class LevelHazard : MonoBehaviour
    {
        /// <summary>Argument: true = back to the checkpoint, false = stay put.</summary>
        public static event Action<bool> PlayerHit;

        [Tooltip("Touching it sends the knight back to the checkpoint (spikes). Off = he stays put (enemy shots)")]
        public bool sendBack = true;

        public static void Hit(bool sendBack = true) => PlayerHit?.Invoke(sendBack);

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponent<PlayerController>() != null) Hit(sendBack);
        }
    }
}
