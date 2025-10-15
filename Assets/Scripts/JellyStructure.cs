using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System;

[DisallowMultipleComponent]
public class JellyStructure : MonoBehaviour
{
    [Tooltip("Mapping 2x2 quadrants -> local piece id. length must be 4.")]
    public int[] quadrantPieceIds = new int[4] { -1, -1, -1, -1 };

    [Tooltip("Color for each pieceId (index 0..n-1).")]
    public Color[] pieceColors = new Color[0];

    // ===================== CORE REBUILD =====================
    public void RebuildStructure(GridCell cell)
    {
        List<int> alivePieces = new();
        for (int i = 0; i < cell.pieceColors.Length; i++)
            if (cell.pieceColors[i] != Color.clear)
                alivePieces.Add(i);

        int count = alivePieces.Count;

        if (count > 4)
        {
            Debug.Log($"[JellyStructure] ⚠️ Cell_{cell.id} có {count} alive pieces (pieceColors.Length={pieceColors.Length})");

            // Log từng phần tử với mã màu RGB để xem mảnh nào bị dư
            for (int j = 0; j < alivePieces.Count; j++)
            {
                int idx = alivePieces[j];
                Color c = pieceColors[idx];
                Debug.Log($"   • AlivePiece[{j}] = idx {idx}, Color=({c.r:F2}, {c.g:F2}, {c.b:F2}, {c.a:F2})");
            }
        }

        if (count == 0)
        {
            Debug.Log($"[JellyStructure] Cell_{cell.id}: không còn piece nào → remove jelly");
            GridManager.Instance.RemoveJellyAtCell(cell.id);
            return;
        }

        int[] newIds = new int[4] { -1, -1, -1, -1 };

        switch (count)
        {
            // ---------------------------------------------------------
            case 1:
                {
                    var prefab = FindPrefabByName("Grid_1");

                    // Align toàn bộ bằng màu duy nhất
                    var align = new List<JellyColorRandomizer.JellyColorType>
                    {
                        cell.pieceColorTypes[alivePieces[0]]
                    };

                    SanitizeCellData(cell);
                    RespawnPrefab(cell, prefab, align);
                    break;
                }

            // ---------------------------------------------------------
            case 2:
                {
                    // GRID_2 logic — xác định hướng ngang hoặc dọc
                    var pA = alivePieces[0];
                    var pB = alivePieces[1];
                    var quadsA = GetQuadrantsForPiece(pA);
                    var quadsB = GetQuadrantsForPiece(pB);

                    bool vertical = true;
                    bool isMediumA = (quadsA.Count == 2);
                    bool isMediumB = (quadsB.Count == 2);

                    var align = new List<JellyColorRandomizer.JellyColorType>();

                    if (isMediumA || isMediumB)
                    {
                        var medium = isMediumA ? quadsA : quadsB;
                        if (IsVerticalPair(medium))
                        {
                            if (quadsA[0] % 2 == 0)
                            {
                                align.Add(cell.pieceColorTypes[pA]);
                                align.Add(cell.pieceColorTypes[pB]);
                            }
                            else
                            {
                                align.Add(cell.pieceColorTypes[pB]);
                                align.Add(cell.pieceColorTypes[pA]);
                            }
                        }
                        else
                        {
                            vertical = false;
                            if (quadsA[0] > 1)
                            {
                                align.Add(cell.pieceColorTypes[pA]);
                                align.Add(cell.pieceColorTypes[pB]);
                            }
                            else
                            {
                                align.Add(cell.pieceColorTypes[pB]);
                                align.Add(cell.pieceColorTypes[pA]);
                            }
                        }
                    }
                    else
                    {
                        var sum = quadsA[0] + quadsB[0];
                        if (sum != 1 && sum != 5)
                        {
                            vertical = false;
                            if (quadsA[0] > quadsB[0])
                            {
                                align.Add(cell.pieceColorTypes[pA]);
                                align.Add(cell.pieceColorTypes[pB]);
                            }
                            else
                            {
                                align.Add(cell.pieceColorTypes[pB]);
                                align.Add(cell.pieceColorTypes[pA]);
                            }
                        }
                        else
                        {
                            if (quadsA[0] % 2 == 0)
                            {
                                align.Add(cell.pieceColorTypes[pA]);
                                align.Add(cell.pieceColorTypes[pB]);
                            }
                            else
                            {
                                align.Add(cell.pieceColorTypes[pB]);
                                align.Add(cell.pieceColorTypes[pA]);
                            }
                        }
                    }

                    string prefabName = vertical ? "Grid_2_2" : "Grid_2_1";
                    var prefab = FindPrefabByName(prefabName);

                    SanitizeCellData(cell);
                    RespawnPrefab(cell, prefab, align);
                    break;
                }

            // ---------------------------------------------------------
            case 3:
                {
                    // GRID_3: xác định hàng nào bị triệt tiêu
                    int botLeft = quadrantPieceIds[0];
                    int botRight = quadrantPieceIds[1];
                    int topLeft = quadrantPieceIds[2];
                    int topRight = quadrantPieceIds[3];

                    bool topMissing = (topLeft == -1 || topRight == -1);
                    bool bottomMissing = (botLeft == -1 || botRight == -1);

                    string prefabName = "";
                    var align = new List<JellyColorRandomizer.JellyColorType>();

                    if (topMissing)
                    {
                        prefabName = "Grid_3_2";
                        int remaining = (topLeft != -1) ? topLeft : topRight;
                        newIds = new int[] { botLeft, botRight, remaining, remaining };

                        // Thứ tự align: dưới trái, dưới phải, hàng trên
                        align.Add(cell.pieceColorTypes[botLeft]);
                        align.Add(cell.pieceColorTypes[botRight]);
                        align.Add(cell.pieceColorTypes[remaining]);
                    }
                    else if (bottomMissing)
                    {
                        prefabName = "Grid_3_4";
                        int remaining = (botLeft != -1) ? botLeft : botRight;
                        newIds = new int[] { remaining, remaining, topLeft, topRight };

                        // Thứ tự align: hàng dưới, trên trái, trên phải
                        align.Add(cell.pieceColorTypes[topLeft]);
                        align.Add(cell.pieceColorTypes[topRight]);
                        align.Add(cell.pieceColorTypes[remaining]);
                    }
                    else
                    {
                        prefabName = "Grid_3_2";
                        newIds = (int[])quadrantPieceIds.Clone();
                    }

                    SanitizeCellData(cell);
                    var prefab = FindPrefabByName(prefabName);
                    RespawnPrefab(cell, prefab, align);
                    break;
                }

            // ---------------------------------------------------------
            default:
                {
                    // GRID_4 (đầy đủ)
                    Debug.Log($"Rebuild structure where count = {count}");
                    var prefab = FindPrefabByName("Grid_4");
                    quadrantPieceIds = (int[])quadrantPieceIds.Clone();
                    cell.quadrantPieceIds = (int[])quadrantPieceIds.Clone();
                    RespawnPrefab(cell, prefab);
                    break;
                }
        }
    }

    // ===================== PREFAB FINDER =====================
    private GameObject FindPrefabByName(string keyword)
    {
        var gm = GridManager.Instance;
        if (gm == null) return null;

        foreach (var p in gm.jellyPrefabs)
            if (p != null && p.name.Contains(keyword))
                return p;

        Debug.LogWarning($"[JellyStructure] ⚠️ Không tìm thấy prefab chứa '{keyword}'");
        return null;
    }

    // ===================== HELPER LOGIC =====================
    private List<int> GetQuadrantsForPiece(int pieceId)
    {
        var list = new List<int>();
        for (int i = 0; i < quadrantPieceIds.Length; i++)
            if (quadrantPieceIds[i] == pieceId)
                list.Add(i);
        return list;
    }

    private bool IsSameRow(int q1, int q2)
    {
        return (q1 <= 1 && q2 <= 1) || (q1 >= 2 && q2 >= 2);
    }

    private bool IsVerticalPair(List<int> quads) {
        if (quads.Count != 2) return false;
        return (quads.Contains(0) && quads.Contains(2)) || (quads.Contains(1) && quads.Contains(3));
    }

    // ===================== RESPAWN GENERIC =====================
    private void RespawnPrefab(GridCell cell, GameObject prefab, List<JellyColorRandomizer.JellyColorType> alignOverride = null)
    {
        if (prefab == null)
        {
            Debug.LogWarning("[JellyStructure] ❌ Prefab null khi respawn");
            return;
        }

        var gm = GridManager.Instance;
        if (gm == null) return;

        Color[] colors;
        JellyColorRandomizer.JellyColorType[] types;

        if (alignOverride != null && alignOverride.Count > 0)
        {
            types = alignOverride.ToArray();
            // create placeholder colors: actual color will be resolved and applied inside GridManager using the prefab's colorizer
            colors = Enumerable.Repeat(Color.white, types.Length).ToArray();
        }
        else
        {
            colors = (cell.pieceColors != null) ? (Color[])cell.pieceColors.Clone() : new Color[0];
            types = (cell.pieceColorTypes != null) ? (JellyColorRandomizer.JellyColorType[])cell.pieceColorTypes.Clone() : new JellyColorRandomizer.JellyColorType[0];
        }

        // Xoá instance cũ
        if (gm.TryGetJellyInstance(cell.id, out var oldJelly))
        {
            if (Application.isPlaying)
                UnityEngine.Object.DestroyImmediate(oldJelly);
            else
                UnityEngine.Object.Destroy(oldJelly);

            cell.isOccupied = false;
        }

        // ✅ Không truyền quadrantIds — để GridManager giữ layout prefab
        gm.RespawnJellyAtCell(cell, prefab, colors, types, alignOverride);

        // if (gm.TryGetJellyInstance(cell.id, out var newJelly))
        // {
        //     var structure = newJelly.GetComponent<JellyStructure>();
        //     if (structure != null)
        //     {
        //         structure.pieceColors = (Color[])colors.Clone();
        //         structure.SyncVisual(); // chỉ tô lại màu, giữ layout prefab
        //     }

        //     Debug.Log($"[JellyStructure] ✅ Respawn {prefab.name} cho Cell_{cell.id}");
        //     Debug.Log($"[JellyStructure] ✅ Align {String.Join(",", alignOverride)}");
        // }
    }

    // ===================== VISUAL SYNC =====================
    public void SyncVisual()
    {
        var meshPieces = new List<Transform>();
        foreach (Transform child in transform)
            meshPieces.Add(child);

        for (int i = 0; i < meshPieces.Count; i++)
        {
            var rend = meshPieces[i].GetComponentInChildren<MeshRenderer>();
            if (rend == null) continue;

            bool active = (i < pieceColors.Length && pieceColors[i] != Color.clear);
            meshPieces[i].gameObject.SetActive(active);

            if (active)
                rend.material.color = pieceColors[i];
        }

        Debug.Log($"[JellyStructure] SyncVisual: {meshPieces.Count} mesh(s) updated.");
    }

    // ===================== SANITIZE =====================
    private void SanitizeCellData(GridCell cell)
    {
        if (cell == null) return;
        for (int q = 0; q < cell.quadrantPieceIds.Length; q++)
        {
            int id = cell.quadrantPieceIds[q];
            if (id < 0 || id >= cell.pieceColors.Length)
                cell.quadrantPieceIds[q] = -1;
        }
    }

}
