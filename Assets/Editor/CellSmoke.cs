using Levels;
using UnityEditor;
using UnityEngine;

/// <summary>Batch check for the cell generator: many seeds, every cell gets a piece, the start and respawns stand on floor.</summary>
public static class CellSmoke
{
    public static void Run()
    {
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/Cells/Castle_Cells.json").text;
        var set = JsonUtility.FromJson<CellSet>(json);
        int bad = 0, sides = 0, vines = 0, bigs = 0, vinePieces = 0;
        for (int seed = 1; seed <= 200; seed++)
        {
            var data = CellLevelGen.Generate(set, seed, out var info);
            var grid = new LevelGrid(data);
            string why = null;
            if (info.Contains("?")) why = "missing piece";
            var e = data.roomEntries;
            for (int i = 0; why == null && i + 1 < e.Length; i += 2)
            {
                if (grid.At(e[i], e[i + 1]) != '.' && grid.At(e[i], e[i + 1]) != 'S') why = $"entry {i / 2} in '{grid.At(e[i], e[i + 1])}'";
                char below = grid.At(e[i], e[i + 1] - 1);
                if (below != '#' && below != '-') why = $"entry {i / 2} floats";
            }
            if (info.Contains("[U-turn")) sides++;
            if (info.Contains(" vine")) vines++;
            if (info.Contains(" big")) bigs++;
            if (info.Contains("vine zigzag") || info.Contains("vine chimney")) vinePieces++;
            if (why != null) { bad++; Debug.Log($"[CellSmoke] seed {seed}: {why} | {info}"); }
            if (seed <= 3) Debug.Log($"[CellSmoke] seed {seed}: {info}\n" + string.Join("\n", data.rows));
        }
        Debug.Log($"[CellSmoke] done: {bad} bad of 200, {sides} with a U-turn chunk, {vines} with a vine room " +
                  $"({vinePieces} using vine pieces), {bigs} with a big slime");
        EditorApplication.Exit(bad == 0 ? 0 : 1);
    }
}
