using System.Collections.Generic;
using UnityEngine;

public class GraphGridSpawner : MonoBehaviour
{
    [Header("Map")]
    public TextAsset mapText;
    public MapGraph mapGraphAsset;

    [Header("Cell Prefab Settings")]
    public GameObject cellPrefab;
    public float cellSpacing = 1.1f;
    public Transform planeTarget;

    // internal
    private Dictionary<int, GridCell> spawned = new Dictionary<int, GridCell>();
    private Dictionary<int, Vector2Int> cellPositions = new Dictionary<int, Vector2Int>();
    private MapGraph mapGraph;

    private static readonly Vector2Int[] DirOffset = {
        Vector2Int.zero,
        new Vector2Int(0,1),
        new Vector2Int(1,0),
        new Vector2Int(0,-1),
        new Vector2Int(-1,0)
    };

    void Start()
    {
        // InitializeAndGenerate();
    }

    public void InitializeAndGenerate()
    {
        // load graph
        mapGraph = mapGraphAsset;
        if (mapGraph == null)
        {
            mapGraph = ScriptableObject.CreateInstance<MapGraph>();
            mapGraph.LoadFromText(mapText);
        }
        else if (mapText != null)
        {
            mapGraph.LoadFromText(mapText);
        }

        GenerateGraphGrid();

        // ✅ Báo GridManager biết grid đã sẵn sàng
        GridManager.Instance?.OnGridReady(spawned);

        // List<int> presetIds = ReadPresetLine(mapText);
        // if (presetIds.Count > 0)
        // {
        //     // Debug.Log($"GraphGridSpawner: có {presetIds.Count} preset jelly từ map.");
        //     GridManager.Instance?.SpawnPresetJelliesByIds(presetIds);
        // }

        var (levelTargets, presetIds) = ReadTailLines(mapText);

        if (levelTargets.Count > 0)
            GameManager.Instance?.SetupTargets(levelTargets);

        if (presetIds.Count > 0)
            GridManager.Instance?.SpawnPresetJelliesByIds(presetIds);

    }

    void GenerateGraphGrid()
    {
        ClearAll();

        if (mapGraph == null || cellPrefab == null)
        {
            Debug.LogWarning("GraphGridSpawner: Missing mapGraph or cellPrefab.");
            return;
        }

        // spawn cell đầu tiên
        SpawnCell(0, Vector2Int.zero);

        var pending = new List<MapEdge>(mapGraph.edges);
        bool changed = true;
        while (spawned.Count < mapGraph.cellCount && changed)
        {
            changed = false;
            foreach (var e in pending)
            {
                if (spawned.ContainsKey(e.from) && !spawned.ContainsKey(e.to))
                {
                    SpawnCell(e.to, cellPositions[e.from] + DirOffset[e.dir]);
                    changed = true;
                }
                else if (spawned.ContainsKey(e.to) && !spawned.ContainsKey(e.from))
                {
                    int opposite = ((e.dir + 1) % 4) + 1;
                    SpawnCell(e.from, cellPositions[e.to] + DirOffset[opposite]);
                    changed = true;
                }
            }
        }

        // neighbors fill
        // === Auto-fill neighbors bằng Manhattan distance ===
        foreach (var a in spawned.Values)
        {
            foreach (var b in spawned.Values)
            {
                if (a == b) continue;
                int dist = Mathf.Abs(a.gridPos.x - b.gridPos.x) + Mathf.Abs(a.gridPos.y - b.gridPos.y);
                if (dist == 1)
                {
                    if (!a.neighbors.Contains(b.id)) a.neighbors.Add(b.id);
                }
            }
        }


        CenterGridOnPlane();

        // Debug.Log($"GraphGridSpawner: Spawned {spawned.Count}/{mapGraph.cellCount} cells.");
    }

    void SpawnCell(int id, Vector2Int pos)
    {
        if (spawned.ContainsKey(id)) return;

        float pitch = cellSpacing;
        Vector3 localPos = new(pos.x * pitch, 0f, pos.y * pitch);

        var go = Instantiate(cellPrefab, transform);
        go.name = $"Cell_{id}";
        go.transform.localPosition = localPos;

        var cell = go.GetComponent<GridCell>();
        if (cell != null)
        {
            cell.Init(id);
            cell.gridPos = pos;
            spawned[id] = cell;

            GridManager.Instance?.RegisterCell(id, cell);
        }

        cellPositions[id] = pos;
        // Debug.Log($"Spawn cell {id} at {localPos}");
    }

    void CenterGridOnPlane()
    {
        if (spawned.Count == 0) return;

        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var c in spawned.Values)
        {
            Vector3 p = c.transform.localPosition;
            if (p.x < minX) minX = p.x;
            if (p.x > maxX) maxX = p.x;
            if (p.z < minZ) minZ = p.z;
            if (p.z > maxZ) maxZ = p.z;
        }

        Vector3 center = new((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
        foreach (var c in spawned.Values)
            c.transform.localPosition -= center;

        transform.position = planeTarget
            ? planeTarget.position + Vector3.up * 0.01f
            : Vector3.up * 0.01f;
    }

    public void ClearAll()
    {
        foreach (Transform t in transform)
            Destroy(t.gameObject);
        spawned.Clear();
        cellPositions.Clear();
    }

    private List<int> ReadPresetLine(TextAsset map)
    {
        List<int> ids = new List<int>();
        if (map == null)
        {
            Debug.LogWarning("GraphGridSpawner: mapText = null, không thể đọc preset.");
            return ids;
        }

        string[] lines = map.text.Split('\n');
        if (lines.Length == 0)
        {
            Debug.LogWarning("GraphGridSpawner: file map trống!");
            return ids;
        }

        // 🔍 Tìm dòng cuối không trống
        string lastLine = "";
        for (int i = lines.Length - 1; i >= 0; i--)
        {
            if (!string.IsNullOrWhiteSpace(lines[i]))
            {
                lastLine = lines[i].Trim();
                break;
            }
        }

        if (string.IsNullOrEmpty(lastLine))
        {
            Debug.LogWarning("GraphGridSpawner: không tìm thấy dòng preset (mapText có thể bị trống hoàn toàn).");
            return ids;
        }

        // 🧩 Chia thành các phần tử
        string[] parts = lastLine.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        List<int> tempIds = new List<int>();
        foreach (string p in parts)
        {
            if (int.TryParse(p, out int id))
                tempIds.Add(id);
        }

        // ⚠️ Nếu dòng cuối cùng chỉ có giá trị -1 => nghĩa là không có preset
        if (tempIds.Count == 1 && tempIds[0] == -1)
        {
            Debug.Log("GraphGridSpawner: dòng preset có giá trị -1 → không có cell preset.");
            return ids; // trả về list rỗng
        }

        // ✅ Ngược lại, dùng danh sách này
        ids = tempIds;

        Debug.Log($"GraphGridSpawner: đọc được {ids.Count} cell preset từ dòng cuối map → [{string.Join(", ", ids)}]");
        return ids;
    }

    private (List<int> targets, List<int> presets) ReadTailLines(TextAsset map)
    {
        List<int> targets = new();
        List<int> presets = new();

        if (map == null)
        {
            Debug.LogWarning("GraphGridSpawner: mapText = null, không thể đọc tail lines.");
            return (targets, presets);
        }

        string[] lines = map.text.Split('\n', System.StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
        {
            Debug.LogWarning("GraphGridSpawner: file map không đủ dòng để đọc chỉ tiêu & preset.");
            return (targets, presets);
        }

        // Dòng cuối cùng → preset
        string lastLine = lines[^1].Trim();
        foreach (var p in lastLine.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(p, out int id)) presets.Add(id);

        // Dòng kế cuối → target
        string targetLine = lines[^2].Trim();
        foreach (var p in targetLine.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(p, out int val)) targets.Add(val);

        Debug.Log($"[GraphGridSpawner] Targets: [{string.Join(", ", targets)}], Presets: [{string.Join(", ", presets)}]");
        return (targets, presets);
    }


}