using UnityEngine;

namespace Player
{
    /// <summary>
    /// Stand-in for Physics2D.BoxCast, which in this Unity version (6000.3) misses the castle stone (a composite
    /// collider) entirely: rays do hit it. Sweeps a box by casting rays from its leading edges, a fifth of a cell apart
    /// (corners included), so anything the box would run into is met by a ray at the box's travel distance.
    /// Results are like BoxCastNonAlloc's: every hit along every ray (callers filter triggers, one-way ledges, normals),
    /// with distance = how far the box travels before touching it. Give it room: up to ~20 rays, each with its hits.
    /// </summary>
    public static class BoxSweep
    {
        private const float Spacing = 0.2f;
        private static readonly RaycastHit2D[] RayHits = new RaycastHit2D[8];

        public static int Cast(Vector2 centre, Vector2 size, Vector2 direction, RaycastHit2D[] results, float distance,
            int layerMask)
        {
            if (direction.sqrMagnitude < 1e-12f || distance <= 0f) return 0;
            var dir = direction.normalized;
            Vector2 half = size / 2f;
            int count = 0;

            // Leading vertical edge (moving sideways) and leading horizontal edge (moving up or down).
            if (Mathf.Abs(dir.x) > 1e-4f)
            {
                float x = centre.x + Mathf.Sign(dir.x) * half.x;
                int n = Mathf.Max(1, Mathf.CeilToInt(size.y / Spacing));
                for (int i = 0; i <= n; i++)
                    count = Ray(new Vector2(x, centre.y - half.y + size.y * i / n), dir, distance, layerMask, results, count);
            }
            if (Mathf.Abs(dir.y) > 1e-4f)
            {
                float y = centre.y + Mathf.Sign(dir.y) * half.y;
                int n = Mathf.Max(1, Mathf.CeilToInt(size.x / Spacing));
                for (int i = 0; i <= n; i++)
                    count = Ray(new Vector2(centre.x - half.x + size.x * i / n, y), dir, distance, layerMask, results, count);
            }
            return count;
        }

        /// <summary>Like Physics2D.BoxCast: the nearest hit (any collider on the mask), or none.</summary>
        public static RaycastHit2D Nearest(Vector2 centre, Vector2 size, Vector2 direction, float distance, int layerMask)
        {
            var hits = Buffer;
            int n = Cast(centre, size, direction, hits, distance, layerMask);
            RaycastHit2D best = default;
            for (int i = 0; i < n; i++)
                if (best.collider == null || hits[i].distance < best.distance) best = hits[i];
            return best;
        }

        private static readonly RaycastHit2D[] Buffer = new RaycastHit2D[64];

        private static int Ray(Vector2 from, Vector2 dir, float distance, int mask, RaycastHit2D[] results, int count)
        {
            int n = Physics2D.RaycastNonAlloc(from, dir, RayHits, distance, mask);
            for (int i = 0; i < n && count < results.Length; i++) results[count++] = RayHits[i];
            return count;
        }
    }
}
