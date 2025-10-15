using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using static JellyColorRandomizer;

/// <summary>
/// MatchManagerV2 — phiên bản mới dựa trên sub-grid logic (2x2 mỗi cell).
/// </summary>
[DisallowMultipleComponent]
public class MatchManager : MonoBehaviour
{
    public static MatchManager Instance { get; private set; }

    [Header("Matching Rules")]
    public int minPiecesToEliminate = 2;
    public float colorTolerance = 0.06f;
    public float loopDelay = 0.25f;

    [Header("Debug")]
    public bool enableLogs = true;

    // === Structs nội bộ ===
    private struct SubCoord
    {
        public int cellX;
        public int cellY;
        public int localId; // 0..3 = quadrant
    }

    private class PieceInfo
    {
        public int cellId;
        public Vector2Int cellPos;
        public int localPieceId;
        public Color color;
        public List<SubCoord> subCoords = new();
        public JellyColorType colorType;

    }

    private class PieceGroup
    {
        public HashSet<PieceInfo> members = new();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // DontDestroyOnLoad(gameObject);
    }

    // ================================================================
    // === Public Entry Point =========================================
    // ================================================================
    public void StartFullLoop()
    {
        StopAllCoroutines();
        StartCoroutine(LoopUntilStable());
    }

    // ================================================================
    // === Loop toàn cục ==============================================
    // ================================================================
    private System.Collections.IEnumerator LoopUntilStable()
    {
        bool changed;
        do
        {
            changed = false;

            var gm = GridManager.Instance;
            if (gm == null)
            {
                Debug.LogError("[MatchManagerV2] ❌ GridManager not found!");
                yield break;
            }

            var allGroups = new List<PieceGroup>();
            var allCells = gm.GetAllCells().Values.ToList();

            // Dò từng cell
            foreach (var cell in allCells)
            {
                if (cell == null || !cell.isOccupied) continue;
                var groups = DetectCellAndNeighbors(cell);
                MergeGroups(allGroups, groups);
            }

            // Triệt tiêu
            foreach (var g in allGroups)
            {
                if (g.members.Count < minPiecesToEliminate) continue;

                if (enableLogs)
                    Debug.Log($"[MatchManagerV2] 🔥 Eliminate group ({g.members.Count} pieces)");

                foreach (var piece in g.members)
                    gm.RemovePieceAtCell(piece.cellId, piece.localPieceId);

                var colorType = g.members.First().colorType;
                int count = g.members.Count;
                GameManager.Instance?.OnGroupEliminated(colorType, count);

                yield return new WaitForSeconds(0.5f);

                changed = true;
            }

            yield return new WaitForSeconds(loopDelay);
        }
        while (changed);

        if (GridManager.Instance.AllCellsFilled())
            GameManager.Instance.HandleLose();
            
        if (enableLogs)
            Debug.Log("[MatchManager] ✅ No more matches — loop end.");
    }

    // ================================================================
    // === Detect quanh 1 cell ========================================
    // ================================================================
    private List<PieceGroup> DetectCellAndNeighbors(GridCell cell)
    {
        var gm = GridManager.Instance;
        var groups = new List<PieceGroup>();
        var centerPieces = BuildPiecesOfCell(cell);

        // 4 hướng lân cận
        Vector2Int[] dirs = {
            new(1,0), new(-1,0), new(0,1), new(0,-1)
        };

        foreach (var pieceA in centerPieces)
        {
            foreach (var dir in dirs)
            {
                var nbCell = gm.GetCellAt(cell.gridPos + dir);
                if (nbCell == null || !nbCell.isOccupied) continue;

                var nbPieces = BuildPiecesOfCell(nbCell);
                foreach (var pieceB in nbPieces)
                {
                    if (!IsSameColor(pieceA, pieceB)) continue;
                    if (!AreSubCoordsAdjacent(pieceA.subCoords, pieceB.subCoords)) continue;

                    // Tạo group mới hoặc merge vào group có sẵn
                    var existing = groups.FirstOrDefault(g => g.members.Contains(pieceA) || g.members.Contains(pieceB));
                    if (existing != null)
                    {
                        existing.members.Add(pieceA);
                        existing.members.Add(pieceB);
                    }
                    else
                    {
                        var newGroup = new PieceGroup();
                        newGroup.members.Add(pieceA);
                        newGroup.members.Add(pieceB);
                        groups.Add(newGroup);
                    }
                }
            }
        }

        return groups;
    }

    // Public helper: detect matches only around a single cell and return distinct piece keys to remove
    public List<(int cellId, int pieceId)> DetectMatchesAroundCell(GridCell cell)
    {
        if (cell == null) return new List<(int, int)>();

        // 1) detect groups around this cell
        var groups = DetectCellAndNeighbors(cell);

        Debug.Log($"Debug reusult: {groups.Count} Piece group");

        // 2) merge groups (local merge only)
        var allGroups = new List<PieceGroup>();
        MergeGroups(allGroups, groups);

        // 3) collect distinct piece keys from groups that meet threshold
        var resultSet = new HashSet<(int, int)>();
        foreach (var g in allGroups)
        {
            if (g.members.Count < minPiecesToEliminate) continue;

            foreach (var p in g.members)
            {
                resultSet.Add((p.cellId, p.localPieceId));
            }

            var colorType = g.members.First().colorType;
            int count = g.members.Count;
            GameManager.Instance?.OnGroupEliminated(colorType, count);
        }

        return resultSet.ToList();
    }


    // ================================================================
    // === Build Pieces of Cell =======================================
    // ================================================================
    private List<PieceInfo> BuildPiecesOfCell(GridCell cell)
    {
        GridManager.Instance.SanitizeCell(cell);

        var list = new List<PieceInfo>();
        if (cell == null || cell.quadrantPieceIds == null || cell.pieceColors == null) return list;

        var pieceToQuads = new Dictionary<int, List<int>>();

        for (int q = 0; q < 4; q++)
        {
            int pid = cell.quadrantPieceIds[q];

            if (pid < 0 || pid > 3) continue;
            if (!pieceToQuads.ContainsKey(pid)) pieceToQuads[pid] = new List<int>();
            pieceToQuads[pid].Add(q);
        }

        foreach (var kv in pieceToQuads)
        {
            int pid = kv.Key;

            var color = (pid >= 0 && pid < cell.pieceColors.Length)
                ? cell.pieceColors[pid]
                : Color.clear;

            var colorType = (pid >= 0 && pid < cell.pieceColorTypes.Length)
                ? cell.pieceColorTypes[pid]
                : default;


            var subCoords = kv.Value.Select(q => new SubCoord
            {
                cellX = cell.gridPos.x,
                cellY = cell.gridPos.y,
                localId = q
            }).ToList();

            list.Add(new PieceInfo
            {
                cellId = cell.id,
                cellPos = cell.gridPos,
                localPieceId = pid,
                color = color,
                colorType = colorType,
                subCoords = subCoords
            });

            Debug.Log($"ColorPiece: {cell.pieceColors.Length}");

            if (enableLogs)
                Debug.Log($"[MatchManagerV2] BuildPiece Cell_{cell.id} Piece_{pid} colorType={colorType} color={color} quads=[{string.Join(",", kv.Value)}]");

        }

        return list;
    }

    // ================================================================
    // === Adjacent Check =============================================
    // ================================================================
    private bool AreSubCoordsAdjacent(List<SubCoord> a, List<SubCoord> b)
    {
        foreach (var sa in a)
        foreach (var sb in b)
        {
            // Chuyển localId thành subX, subY trong cell (bottom=0, top=1)
            int ax = sa.cellX * 2 + (sa.localId % 2);
            int ay = sa.cellY * 2 + (sa.localId / 2);

            int bx = sb.cellX * 2 + (sb.localId % 2);
            int by = sb.cellY * 2 + (sb.localId / 2);

            int manhattan = Mathf.Abs(ax - bx) + Mathf.Abs(ay - by);
            if (manhattan == 1) return true;
        }
        return false;
    }

    // ================================================================
    // === Utility =====================================================
    // ================================================================
    private bool IsSameColor(PieceInfo a, PieceInfo b)
    {
        return a.colorType == b.colorType;
    }


    private void MergeGroups(List<PieceGroup> allGroups, List<PieceGroup> newGroups)
    {
        foreach (var g in newGroups)
        {
            bool merged = false;
            foreach (var existing in allGroups)
            {
                if (existing.members.Overlaps(g.members))
                {
                    existing.members.UnionWith(g.members);
                    merged = true;
                    break;
                }
            }
            if (!merged) allGroups.Add(g);
        }
    }
}