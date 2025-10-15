using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System;
using System.Collections;

public class GridManager : MonoBehaviour
{
    // ========== SINGLETON ==========
    public static GridManager Instance { get; private set; }

    public Dictionary<int, GridCell> GetAllCells() => allCells;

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

    // ========== FIELDS ==========
    [Header("Prefabs")]
    public GameObject[] jellyPrefabs;
    public Transform jellyContainer;
    public float jellyYOffset = 0.05f;
    public int lastPlacedCellId;

    private readonly Dictionary<int, GridCell> allCells = new();
    private readonly Dictionary<int, GameObject> jellyMap = new();

    [Header("Debug")]
    public bool debugLog = false;

    // ========== PUBLIC API ==========

    public void RegisterCell(int id, GridCell cell)
    {
        if (!allCells.ContainsKey(id))
            allCells.Add(id, cell);
    }

    public void OnGridReady(Dictionary<int, GridCell> cells)
    {
        Debug.Log($"GridManager: nhận {cells.Count} cells từ GridRoot.");
        foreach (var kv in cells)
            RegisterCell(kv.Key, kv.Value);
    }

    // === Spawn Jelly ===
    public void SpawnJellyAtCell(GridCell cell, GameObject prefab)
    {
        if (cell == null || prefab == null) return;

        var jelly = Instantiate(prefab);
        jelly.transform.rotation = Quaternion.identity;
        jelly.transform.localScale = Vector3.one;

        AlignJellyToCell(jelly, cell.transform, jellyYOffset);

        if (jellyContainer != null)
            jelly.transform.SetParent(jellyContainer, true);

        // Copy structure and colors from prefab
        var colorizer = jelly.GetComponent<JellyColorRandomizer>();
        if (colorizer != null)
        {
            var (colors, types) = colorizer.GetPieceColorData();
            cell.pieceColors = colors;
            cell.pieceColorTypes = types;
        }

        var structure = jelly.GetComponent<JellyStructure>();
        if (structure != null)
            cell.quadrantPieceIds = (int[])structure.quadrantPieceIds.Clone();

        if (debugLog)
        {
            string typeList = (cell.pieceColorTypes != null && cell.pieceColorTypes.Length > 0)
                ? string.Join(", ", cell.pieceColorTypes)
                : "N/A";

            string colorList = (cell.pieceColors != null && cell.pieceColors.Length > 0)
                ? string.Join(", ", cell.pieceColors.Select(c => $"({c.r:F2},{c.g:F2},{c.b:F2})"))
                : "N/A";

            string quadList = (cell.quadrantPieceIds != null)
                ? string.Join(",", cell.quadrantPieceIds)
                : "N/A";

            Debug.Log($"[GridManager] 🧃 Jelly '{prefab.name}' spawn @ Cell_{cell.id}\n" +
                    $"   → Colors: [{typeList}]\n" +
                    $"   → RGB: [{colorList}]\n" +
                    $"   → Quadrants: [{quadList}]");
        }


        cell.isOccupied = true;
        jellyMap[cell.id] = jelly;

        if (debugLog)
            Debug.Log($"[GridManager] Spawn Jelly '{prefab.name}' vào Cell_{cell.id}");
    }

    // === Spawn từ preset map ===
    public void SpawnPresetJelliesByIds(List<int> cellIds)
    {
        if (cellIds == null || cellIds.Count == 0)
        {
            Debug.Log("GridManager: không có cell preset jelly nào.");
            return;
        }

        if (jellyPrefabs == null || jellyPrefabs.Length == 0)
        {
            Debug.LogWarning("GridManager: Chưa có jellyPrefabs để spawn!");
            return;
        }

        foreach (int id in cellIds)
        {
            if (!allCells.TryGetValue(id, out var cell))
            {
                Debug.LogWarning($"GridManager: Cell {id} không tồn tại!");
                continue;
            }

            if (cell.isOccupied)
            {
                if (debugLog) Debug.Log($"Cell_{id} đã có jelly, bỏ qua.");
                continue;
            }

            var prefab = jellyPrefabs[UnityEngine.Random.Range(0, jellyPrefabs.Length)];
            SpawnJellyAtCell(cell, prefab);
        }

        Debug.Log($"GridManager: Spawned {cellIds.Count} preset jelly từ map.");
    }

    public void RespawnJellyAtCell(
        GridCell cell,
        GameObject prefab,
        Color[] colors,
        JellyColorRandomizer.JellyColorType[] types,
        List<JellyColorRandomizer.JellyColorType> alignOverride = null)
    {
        if (cell == null || prefab == null)
        {
            Debug.LogWarning("[GridManager] ❌ RespawnJellyAtCell: cell hoặc prefab null!");
            return;
        }

        // 1️⃣ Xóa instance cũ nếu tồn tại
        if (jellyMap.TryGetValue(cell.id, out var old) && old != null)
        {
            var jd = old.GetComponent<JellyDraggable>();
            if (jd != null && jd.IsDragging())
            {
                // Nếu đang kéo — ẩn tạm, remove reference khỏi map (spawn sẽ tạo instance mới)
                old.SetActive(false);
                jellyMap.Remove(cell.id);
                Debug.Log($"[GridManager] Skip immediate Destroy: Jelly at Cell_{cell.id} is being dragged.");
            }
            else
            {
                DestroyImmediate(old, true);
                jellyMap.Remove(cell.id);
            }
        }

        // 2️⃣ Tạo instance mới
        var jelly = Instantiate(prefab);
        jelly.transform.rotation = Quaternion.identity;
        jelly.transform.localScale = Vector3.one;

        // 3️⃣ Vô hiệu hóa auto-random khi start
        var colorizer = jelly.GetComponent<JellyColorRandomizer>();
        if (colorizer != null)
        {
            colorizer.enabled = false;
            colorizer.autoRandomOnStart = false;
        }

        // 4️⃣ Gán parent & căn vị trí
        if (jellyContainer != null)
            jelly.transform.SetParent(jellyContainer, true);
        AlignJellyToCell(jelly, cell.transform, jellyYOffset);

        // 5️⃣ Áp dụng màu và loại màu
        if (colorizer != null)
        {
            colorizer.applyMode = JellyColorRandomizer.ApplyMode.Aligned;

            Debug.Log($"[Grid Manager] RespawnJellyAtCell align color: {String.Join(", ", alignOverride)}");

            // Nếu có alignOverride thì dùng, còn không thì lấy từ types
            if (alignOverride != null && alignOverride.Count > 0)
                colorizer.alignedColorTypes = new List<JellyColorRandomizer.JellyColorType>(alignOverride);
            else if (types != null)
                colorizer.alignedColorTypes = new List<JellyColorRandomizer.JellyColorType>(types);

            colorizer.ApplyColors();
            colorizer.enabled = true;
        }


        // 6️⃣ Cập nhật dữ liệu logic cho cell
        cell.pieceColors = (colors != null) ? (Color[])colors.Clone() : new Color[0];
        cell.pieceColorTypes = (types != null)
            ? (JellyColorRandomizer.JellyColorType[])types.Clone()
            : new JellyColorRandomizer.JellyColorType[0];

        // Nếu không có quadrantIds được truyền vào, lấy từ prefab
        var structurePrefab = prefab.GetComponent<JellyStructure>();
        cell.quadrantPieceIds = (structurePrefab != null)
            ? (int[])structurePrefab.quadrantPieceIds.Clone()
            : new int[4] { -1, -1, -1, -1 };

        cell.isOccupied = true;

        // 7️⃣ Cập nhật cấu trúc của JellyStructure
        // var structure = jelly.GetComponent<JellyStructure>();
        // if (structure != null)
        // {
        //     // Giữ nguyên quadrantPieceIds trong prefab (layout gốc)
        //     structure.pieceColors = (Color[])colors.Clone();

        //     // Không overwrite structure.quadrantPieceIds nữa
        //     structure.SyncVisual();
        // }


        // 8️⃣ Loại bỏ JellyDraggable trong grid
        var drag = jelly.GetComponent<JellyDraggable>();
        if (drag != null)
        {
            drag.enabled = false;
            Destroy(drag);
        }

        // 9️⃣ Đăng ký lại instance mới
        jellyMap[cell.id] = jelly;

        int visibleCount = colors?.Count(c => c != Color.clear) ?? 0;
        Debug.Log($"[GridManager] ✅ Respawned jelly prefab '{prefab.name}' for Cell_{cell.id} | pieces={visibleCount}");
    }


    public GridCell GetCell(int id) => allCells.ContainsKey(id) ? allCells[id] : null;

    public GridCell GetCellAt(Vector2Int pos)
    {
        foreach (var kv in allCells)
        {
            var c = kv.Value;
            if (c != null && c.gridPos == pos) return c;
        }
        return null;
    }

    public bool IsOccupied(int cellId)
    {
        if (!allCells.ContainsKey(cellId)) return false;
        return allCells[cellId].isOccupied;
    }

    public bool TryGetJellyInstance(int cellId, out GameObject jelly)
    {
        if (jellyMap.TryGetValue(cellId, out var go) && go != null)
        {
            jelly = go;
            return true;
        }
        jelly = null;
        return false;
    }

    // === Register Jelly ===
    public bool RegisterJelly(int cellId, GameObject jelly)
    {
        if (jelly == null) return false;
        if (IsOccupied(cellId))
        {
            Debug.LogWarning($"GridManager: Cell {cellId} đã bị chiếm.");
            lastPlacedCellId = -1;
            return false;
        }

        if (jellyContainer != null)
            jelly.transform.SetParent(jellyContainer, true);

        jellyMap[cellId] = jelly;

        if (allCells.TryGetValue(cellId, out var cell))
        {
            var structure = jelly.GetComponent<JellyStructure>();
            var colorizer = jelly.GetComponent<JellyColorRandomizer>();
            if (structure != null)
                cell.quadrantPieceIds = (int[])structure.quadrantPieceIds.Clone();
            if (colorizer != null)
            {
                var (colors, types) = colorizer.GetPieceColorData();
                cell.pieceColors = colors;
                cell.pieceColorTypes = types;
            }

            cell.isOccupied = true;
        }

        if (debugLog)
            Debug.Log($"[GridManager] Registered Jelly tại Cell_{cellId}");

        // ✅ Thay vì CheckMatchesAroundCell (đã bị remove trong MatchManager),
        // gọi chain detect toàn cục
        // if (MatchManager.Instance != null)
        //     MatchManager.Instance.StartFullLoop();
        lastPlacedCellId = cellId;
        return true;
    }

    public void CheckMatchesForCell(int cellId)
    {
        if (MatchManager.Instance != null)
        {
            // Lấy cell object vừa được register (đảm bảo cell tồn tại trong allCells)
            if (allCells.TryGetValue(cellId, out var myCell))
            {
                var matches = MatchManager.Instance.DetectMatchesAroundCell(myCell);
                if (debugLog)
                {
                    if (matches.Count == 0)
                        Debug.Log($"[GridManager] DetectAroundCell: no local matches for Cell_{cellId}");
                    else
                    {
                        var listStr = string.Join(", ", matches.Select(p => $"(Cell{p.cellId}:Piece{p.pieceId})"));
                        Debug.Log($"[GridManager] DetectAroundCell: Found {matches.Count} piece(s) to eliminate: {listStr}");
                    }
                }
                // NOTE: nếu muốn thực sự xóa trong thử nghiệm, uncomment phần sau:
                foreach (var (cId, pId) in matches) RemovePieceAtCell(cId, pId);
            }

            StartCoroutine(DelayAndRunFullLoop(0.5f));
        }
    }

    private IEnumerator DelayAndRunFullLoop(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (MatchManager.Instance != null)
            MatchManager.Instance.StartFullLoop();
    }


    // === Remove toàn bộ Jelly của cell ===
    public void RemoveJellyAtCell(int cellId)
    {
        if (!allCells.TryGetValue(cellId, out var cell)) return;

        if (jellyMap.TryGetValue(cellId, out var go))
        {
            if (go != null) Destroy(go);
            jellyMap.Remove(cellId);
        }

        cell.quadrantPieceIds = new int[4] { -1, -1, -1, -1 };
        cell.pieceColors = new Color[0];
        cell.isOccupied = false;

        Debug.Log($"[GridManager] RemoveJellyAtCell {cellId}");
    }

    // === Align jelly center to cell ===
    public void AlignJellyToCell(GameObject jelly, Transform cell, float yOffset)
    {
        if (jelly == null || cell == null) return;

        Renderer[] rends = jelly.GetComponentsInChildren<Renderer>();
        if (rends == null || rends.Length == 0)
        {
            jelly.transform.position = cell.position + Vector3.up * yOffset;
            return;
        }

        Bounds combined = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++)
            combined.Encapsulate(rends[i].bounds);

        Vector3 meshCenter = combined.center;
        Vector3 targetCenter = cell.position + Vector3.up * yOffset;
        Vector3 delta = targetCenter - meshCenter;

        jelly.transform.position += delta;
        jelly.transform.rotation = Quaternion.identity;
        jelly.transform.localScale = Vector3.one;
    }

    // === Gravity stub ===
    public void ApplyGravity()
    {
        Debug.Log("GridManager.ApplyGravity() — chưa implement.");
    }

    // === Remove riêng từng piece ===
    public void RemovePieceAtCell(int cellId, int pieceLocalId)
    {
        if (!allCells.TryGetValue(cellId, out var cell)) return;
        if (pieceLocalId < 0) return;

        // 🔹 Step 1. Đồng bộ dữ liệu từ instance (nếu có)
        JellyStructure structure = null;
        if (jellyMap.TryGetValue(cellId, out var instance) && instance != null)
            structure = instance.GetComponent<JellyStructure>();

        // 🔹 Step 2. Xóa piece khỏi cell data
        if (cell.pieceColors != null && pieceLocalId < cell.pieceColors.Length)
            cell.pieceColors[pieceLocalId] = Color.clear;

        if (cell.pieceColorTypes != null && pieceLocalId < cell.pieceColorTypes.Length)
            cell.pieceColorTypes[pieceLocalId] = default;

        for (int q = 0; q < 4; q++)
        {
            if (cell.quadrantPieceIds[q] == pieceLocalId)
                cell.quadrantPieceIds[q] = -1;
        }

        // 🔹 Step 3. Đồng bộ ngược sang structure
        if (structure != null)
        {
            if (structure.pieceColors != null && pieceLocalId < structure.pieceColors.Length)
                structure.pieceColors[pieceLocalId] = Color.clear;

            for (int q = 0; q < 4; q++)
            {
                if (structure.quadrantPieceIds[q] == pieceLocalId)
                    structure.quadrantPieceIds[q] = -1;
            }
        }

        // 🔹 Step 4. Nếu tất cả đã clear → remove Jelly
        HidePieceVisual(cellId, pieceLocalId);

        bool allCleared = true;
        foreach (var c in cell.pieceColors)
        {
            if (c != Color.clear) { allCleared = false; break; }
        }

        if (allCleared)
        {
            if (debugLog)
                Debug.Log($"[GridManager] Cell_{cellId}: all pieces cleared → remove jelly");
            RemoveJellyAtCell(cellId);
            return;
        }

        if (structure != null)
        {
            Debug.Log($"[TRACE] === Before RebuildStructure for Cell_{cellId} ===");
            Debug.Log($"[TRACE] pieceLocalId={pieceLocalId}");
            Debug.Log($"[TRACE] cell.pieceColors.Length={cell.pieceColors?.Length}");
            Debug.Log($"[TRACE] structure.pieceColors.Length={structure.pieceColors?.Length}");
            Debug.Log($"[TRACE] quadrantPieceIds=[{string.Join(",", cell.quadrantPieceIds)}]");

            if (cell.pieceColors != null)
            {
                for (int i = 0; i < cell.pieceColors.Length; i++)
                {
                    var c = cell.pieceColors[i];
                    Debug.Log($"   • cell.pieceColors[{i}] = ({c.r:F2},{c.g:F2},{c.b:F2},{c.a:F2})");
                }
            }
        }


        // 🔹 Step 5. Rebuild structure visual
        if (structure != null)
            structure.RebuildStructure(cell);

        if (debugLog)
            Debug.Log($"[GridManager] RemovePieceAtCell: Cell {cellId}, Piece {pieceLocalId} → rebuilt");
    }

    private void HidePieceVisual(int cellId, int pieceLocalId)
    {
        if (!jellyMap.TryGetValue(cellId, out var instance) || instance == null)
            return;

        var meshPieces = new List<Transform>();
        foreach (Transform child in instance.transform)
            meshPieces.Add(child);

        if (pieceLocalId >= 0 && pieceLocalId < meshPieces.Count)
        {
            var targetPiece = meshPieces[pieceLocalId];
            if (targetPiece != null)
            {
                // var cell = GetCell(cellId);
                // if (cell != null && cell.pieceColorTypes != null && pieceLocalId >= 0 && pieceLocalId < cell.pieceColorTypes.Length)
                // {
                //     var colorType = cell.pieceColorTypes[pieceLocalId];
                //     GameManager.Instance?.OnGroupEliminated(colorType, 1);
                //     Debug.Log($"[Hide] {colorType}");
                // }

                targetPiece.gameObject.SetActive(false); // 🔹 Ẩn ngay
                Debug.Log($"[GridManager] HidePieceVisual: Cell_{cellId} Piece_{pieceLocalId}");
            }
        }
    }

    public void SanitizeCell(GridCell cell)
    {
        if (cell == null) return;

        if (cell.pieceColors.Length > 4)
            cell.pieceColors = cell.pieceColors.Take(4).ToArray();
        if (cell.pieceColorTypes.Length > 4)
            cell.pieceColorTypes = cell.pieceColorTypes.Take(4).ToArray();

        for (int i = 0; i < cell.quadrantPieceIds.Length; i++)
        {
            if (cell.quadrantPieceIds[i] < 0 || cell.quadrantPieceIds[i] > 3)
                cell.quadrantPieceIds[i] = -1;
        }
    }

    public bool AllCellsFilled()
    {
        foreach (var c in allCells.Values)
            if (!c.isOccupied)
                return false;
        return true;
    }

}