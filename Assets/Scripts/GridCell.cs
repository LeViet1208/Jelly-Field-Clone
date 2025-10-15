using System.Collections.Generic;
using UnityEngine;
using static JellyColorRandomizer;

public class GridCell : MonoBehaviour
{
    public int id;
    public Vector2Int gridPos;  // logic position (x, y)
    public List<int> neighbors = new List<int>(); // lưu id các cell kề
    public bool hasObstacle;

     // Data-driven representation (2x2):
    // quadrantPieceIds[q] = local piece id (0..k-1) or -1 if empty
    public int[] quadrantPieceIds = new int[4] { -1, -1, -1, -1 };

    // pieceColors[pieceId] = color for that piece (length matches max id+1)
    public Color[] pieceColors = new Color[0];
    public JellyColorType[] pieceColorTypes = new JellyColorType[0];

    public bool isOccupied = false; // true if jelly present (visual object may exist)
    
    public void Init(int id)
    {
        this.id = id;
    }

    public void LogInfo()
    {
        Debug.Log($"🟩 Cell {id} at {gridPos} | Neighbors: {string.Join(",", neighbors)} | Obstacle: {hasObstacle}");
    }

    // helper: return list of pieceIds used in this cell
    public int[] GetUniquePieceIds()
    {
        var set = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 4; i++)
            if (quadrantPieceIds[i] >= 0) set.Add(quadrantPieceIds[i]);
        var arr = new int[set.Count];
        set.CopyTo(arr);
        return arr;
    }

    // helper: get quadrants list for a local pieceId
    public System.Collections.Generic.List<int> QuadrantsForPiece(int pieceId)
    {
        var list = new System.Collections.Generic.List<int>();
        for (int q = 0; q < 4; q++) if (quadrantPieceIds[q] == pieceId) list.Add(q);
        return list;
    }
}
