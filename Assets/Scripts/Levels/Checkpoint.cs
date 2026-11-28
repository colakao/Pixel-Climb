using System;
using Player;
using UnityEngine;

namespace Levels
{
    /// <summary>Flag: touching it makes it the respawn point (flag turns red).</summary>
    public class Checkpoint : MonoBehaviour
    {
        public static event Action<Checkpoint> Reached;

        public SpriteRenderer flag;
        public Sprite off, on;
        public bool active;

        /// <summary>Where the knight respawns: bottom centre of the flag's tile.</summary>
        public Vector3 RespawnPoint => transform.position;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (active || other.GetComponent<PlayerController>() == null) return;
            Reached?.Invoke(this);
        }

        public void Activate(bool value)
        {
            active = value;
            if (flag != null) flag.sprite = value ? on : off;
        }
    }
}
