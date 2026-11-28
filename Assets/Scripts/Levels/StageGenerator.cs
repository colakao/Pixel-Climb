using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Levels
{
    [Serializable]
    public class LayerSet
    {
        public int minLayers = 4, maxLayers = 6;
        public int checkpointEvery = 2; // checkpoint flag at the entry of every Nth layer (0 = none)
        public int arenaEvery = 3;      // every Nth layer is an arena (layer with "arena": true), 0 = none
        public int lives;
        public float enemySpeed, stompBounce, landingGrace, minPower, diveSpeed, swordRange;
        public float jumpForce, gravity, wallBounce, viewTiles;
        public Layer[] layers;
    }

    [Serializable]
    public class Layer
    {
        public string name;
        public string[] rows; // rows of equal width, top first. E = entry (bottom row), X = exit (top row)
        public bool arena;    // enemy room: its exit is barred until all its enemies are dead
    }

    /// <summary>
    /// Builds a stage: picks 4-6 layers (rooms) at random and stacks them so each exit (X) sits right under the next
    /// room's entry (E). Every arenaEvery-th room is an arena (enemy room, exit barred until cleared).
    /// Same algorithm and random numbers as LevelServer/stage.py, so a seed gives the same stage.
    /// </summary>
    public static class StageGenerator
    {
        public const int Margin = 4; // each layer's size = its rows

        private class Lcg
        {
            private long _state;
            public Lcg(int seed) => _state = seed & 0x7FFFFFFF;
            public int Next(int n)
            {
                _state = (_state * 1103515245L + 12345L) & 0x7FFFFFFF;
                return (int)((_state >> 8) % n);
            }
        }

        private static string Bottom(Layer l) => l.rows[l.rows.Length - 1];

        private static Layer[] Shuffle(Layer[] a, Lcg rng) // Fisher-Yates
        {
            for (int i = a.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (a[i], a[j]) = (a[j], a[i]);
            }
            return a;
        }

        public static LevelData Generate(LayerSet set, int seed, out string[] layerNames)
        {
            var rng = new Lcg(seed);
            int lo = Mathf.Max(1, set.minLayers);
            int hi = Mathf.Max(lo, set.maxLayers);
            int count = lo + rng.Next(hi - lo + 1);
            var normal = Shuffle(set.layers.Where(l => !l.arena).ToArray(), rng);
            var arenas = Shuffle(set.layers.Where(l => l.arena).ToArray(), rng);
            if (normal.Length == 0) normal = arenas;
            var picked = new Layer[count];
            int ni = 0, ai = 0;
            for (int k = 0; k < count; k++)
            {
                bool arenaSlot = set.arenaEvery > 0 && arenas.Length > 0 && k % set.arenaEvery == set.arenaEvery - 1;
                picked[k] = arenaSlot ? arenas[ai++ % arenas.Length] : normal[ni++ % normal.Length];
            }
            layerNames = picked.Select(p => p.name).ToArray();

            var offsets = new List<int> { 0 };
            for (int k = 1; k < count; k++)
                offsets.Add(offsets[k - 1] + picked[k - 1].rows[0].IndexOf('X') - Bottom(picked[k]).IndexOf('E'));
            var widths = picked.Select(p => p.rows[0].Length).ToArray();
            var heights = picked.Select(p => p.rows.Length).ToArray();
            var bases = new int[count]; // y of each layer's bottom row
            for (int k = 1; k < count; k++) bases[k] = bases[k - 1] + heights[k - 1];
            int shift = Margin - offsets.Min();
            for (int k = 0; k < count; k++) offsets[k] += shift;
            int width = Enumerable.Range(0, count).Max(k => offsets[k] + widths[k]) + Margin;
            int roofY = bases[count - 1] + heights[count - 1];
            int height = roofY + 3; // + roof row + 2 rows for the bird

            var cells = new char[height, width]; // [y, x], y = 0 at the bottom
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                cells[y, x] = '.';

            for (int k = 0; k < count; k++)
            for (int i = 0; i < heights[k]; i++)
            {
                string row = picked[k].rows[i];
                int y = bases[k] + (heights[k] - 1 - i);
                for (int x = 0; x < row.Length; x++)
                    cells[y, offsets[k] + x] = row[x] == 'E' ? '-' : row[x] == 'X' ? (picked[k].arena ? 'G' : '.') : row[x];
            }

            int entry0 = Bottom(picked[0]).IndexOf('E');
            cells[1, offsets[0] + entry0 + 1] = 'S';

            // Checkpoint flags just above the entry of every Nth layer.
            for (int k = 1; k < count; k++)
            {
                if (set.checkpointEvery <= 0 || k % set.checkpointEvery != 0) continue;
                int fx = offsets[k] + Bottom(picked[k]).IndexOf('E') + 1, fy = bases[k] + 1;
                if (cells[fy, fx] == '.') cells[fy, fx] = 'F';
            }

            // Roof over the last layer, with a ledge over its exit, and the bird on top.
            string last = picked[count - 1].rows[0];
            int exitX = last.IndexOf('X');
            int lastW = widths[count - 1];
            for (int x = 0; x < lastW; x++) cells[roofY, offsets[count - 1] + x] = last[x] == 'X' ? '-' : '#';
            int birdX = exitX + 7 <= lastW - 1 ? exitX + 4 : exitX - 4;
            cells[roofY + 1, offsets[count - 1] + birdX] = 'B';

            var rows = new string[height];
            for (int y = 0; y < height; y++)
            {
                var chars = new char[width];
                for (int x = 0; x < width; x++) chars[x] = cells[y, x];
                rows[height - 1 - y] = new string(chars);
            }
            var rects = new List<int>();
            for (int k = 0; k < count; k++) rects.AddRange(new[] { offsets[k], bases[k], widths[k], heights[k] });

            return new LevelData
            {
                rows = rows,
                layerRects = rects.ToArray(),
                jumpForce = set.jumpForce,
                gravity = set.gravity,
                wallBounce = set.wallBounce,
                viewTiles = set.viewTiles,
                lives = set.lives,
                enemySpeed = set.enemySpeed,
                stompBounce = set.stompBounce,
                landingGrace = set.landingGrace,
                minPower = set.minPower,
                diveSpeed = set.diveSpeed,
                swordRange = set.swordRange,
            };
        }
    }
}
