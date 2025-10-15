using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class MapEdge
{
    public int from;
    public int dir; // 1:top,2:right,3:bottom,4:left
    public int to;
}

[System.Serializable]
public class RandomSpawnSpec
{
    public int cellId;
    public string prefabName; // optional
}

[CreateAssetMenu(fileName = "MapGraphData", menuName = "JellyField/MapGraphData")]
public class MapGraph : ScriptableObject
{
    public List<MapEdge> edges = new List<MapEdge>();
    public int cellCount;
    public List<RandomSpawnSpec> randomSpawns = new List<RandomSpawnSpec>();

    // parse a flexible format
    public void LoadFromText(TextAsset textAsset)
    {
        edges.Clear();
        randomSpawns.Clear();
        cellCount = 0;
        if (textAsset == null) return;

        var lines = textAsset.text.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return;

        int idx = 0;
        // first non-empty non-comment line is cellCount
        while (idx < lines.Length && (string.IsNullOrWhiteSpace(lines[idx]) || lines[idx].TrimStart().StartsWith("#")))
            idx++;
        if (idx >= lines.Length) return;

        int.TryParse(lines[idx].Trim(), out cellCount);
        idx++;

        for (; idx < lines.Length; idx++)
        {
            var raw = lines[idx].Trim();
            if (string.IsNullOrEmpty(raw)) continue;
            if (raw.StartsWith("#")) continue;

            var toks = raw.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (toks.Length == 0) continue;

            // If line starts with R or r => random spawn spec
            if (toks[0].ToUpper() == "R")
            {
                if (toks.Length >= 2 && int.TryParse(toks[1], out int cid))
                {
                    var spec = new RandomSpawnSpec { cellId = cid, prefabName = (toks.Length >= 3 ? toks[2] : "") };
                    randomSpawns.Add(spec);
                }
                continue;
            }

            // if line is single integer -> treat as spawn id (backwards-compatible)
            if (toks.Length == 1 && int.TryParse(toks[0], out int single))
            {
                // if the single integer is <= cellCount-1 or >=0, add as random spawn (no prefab specified)
                randomSpawns.Add(new RandomSpawnSpec { cellId = single, prefabName = "" });
                continue;
            }

            // else try parse edge: expect three tokens X I Y
            if (toks.Length >= 3)
            {
                if (int.TryParse(toks[0], out int from) && int.TryParse(toks[1], out int dir) && int.TryParse(toks[2], out int to))
                {
                    edges.Add(new MapEdge { from = from, dir = dir, to = to });
                    continue;
                }
            }

            // If not recognized, ignore but log
            Debug.LogWarning($"MapGraph: Unrecognized line skipped: '{raw}'");
        }

        Debug.Log($"MapGraph loaded: cells={cellCount}, edges={edges.Count}, randomSpawns={randomSpawns.Count}");
    }
}
