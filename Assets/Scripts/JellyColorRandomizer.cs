using UnityEngine;
using System.Collections.Generic;

public class JellyColorRandomizer : MonoBehaviour
{
    public enum JellyColorType { Blue, Cyan, Green, Pink, Purple, Yellow }

    [System.Serializable]
    public struct JellyMaterial
    {
        public Material material;
        public JellyColorType type;
    }

    [Header("Color Definition")]
    public JellyMaterial[] materialSet;

    // nếu true -> ApplyRandomColors() sẽ chạy ở Start()
    public bool autoRandomOnStart = true;

    public enum ApplyMode { Random, Aligned }

    [Header("Apply Mode")]
    public ApplyMode applyMode = ApplyMode.Random;

    [Tooltip("Nếu ở chế độ Aligned, sẽ dùng danh sách này để gán màu theo thứ tự child.")]
    public List<JellyColorType> alignedColorTypes = new();
    private List<JellyColorType> assignedColorTypes = new();

    private void Start()
    {
        if (autoRandomOnStart)
            ApplyColors();
    }

    public void ApplyColors()
    {
        switch (applyMode)
        {
            case ApplyMode.Random:
                ApplyRandomColors();
                break;
            case ApplyMode.Aligned:
                ApplyAlignedColors();
                break;
        }
    }

    private void ApplyAlignedColors()
    {
        if (materialSet == null || materialSet.Length == 0)
        {
            Debug.LogWarning($"{name}: Chưa gán materialSet!");
            return;
        }

        if (alignedColorTypes == null || alignedColorTypes.Count == 0)
        {
            Debug.LogWarning($"{name}: AlignedColorTypes trống, fallback sang random.");
            ApplyRandomColors();
            return;
        }

        var meshPieces = new List<Transform>();
        foreach (Transform child in transform)
            meshPieces.Add(child);

        assignedColorTypes.Clear();

        for (int i = 0; i < meshPieces.Count; ++i)
        {
            var type = alignedColorTypes[Mathf.Min(i, alignedColorTypes.Count - 1)];
            var chosen = System.Array.Find(materialSet, m => m.type == type);

            var rends = meshPieces[i].GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in rends)
            {
                if (r == null || chosen.material == null) continue;
                r.sharedMaterial = chosen.material;
                Debug.Log($"[ColorHandler] {r.name} align by color {chosen.type}");
            }

            assignedColorTypes.Add(type);
        }
    }

    public void ApplyRandomColors()
    {
        if (materialSet == null || materialSet.Length == 0)
        {
            Debug.LogWarning($"{name}: Chưa gán danh sách materialSet!");
            return;
        }

        var meshPieces = new List<Transform>();
        foreach (Transform child in transform)
            meshPieces.Add(child);

        assignedColorTypes.Clear();

        var indices = new List<int>();
        for (int i = 0; i < materialSet.Length; ++i) indices.Add(i);
        Shuffle(indices);

        for (int i = 0; i < meshPieces.Count; ++i)
        {
            int matIndex = indices[i % indices.Count];
            var chosen = materialSet[matIndex];
            var rends = meshPieces[i].GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in rends)
            {
                if (r == null) continue;
                if (chosen.material != null)
                    r.sharedMaterial = chosen.material;
            }
            assignedColorTypes.Add(chosen.type);
        }
    }

    private void Shuffle(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // NEW: force-apply given colors & types to this instance (used on respawn)
    public void ApplyColorsFromArrays(Color[] colors, JellyColorType[] types)
    {
        var meshPieces = new List<Transform>();
        foreach (Transform child in transform)
            meshPieces.Add(child);

        // For safety: make sure arrays lengths align reasonably
        int n = Mathf.Min(meshPieces.Count, colors != null ? colors.Length : 0);

        // for (int i = 0; i < meshPieces.Count; ++i)
        // {
        //     var rends = meshPieces[i].GetComponentsInChildren<MeshRenderer>(true);
        //     bool hasColor = (i < n);
        //     if (hasColor)
        //     {
        //         foreach (var r in rends)
        //         {
        //             if (r == null) continue;
        //             // Use instance material to avoid altering shared asset
        //             // var mat = r.material;
        //             // mat.color = colors[i];
        //             var mat = new Material(r.sharedMaterial);
        //             r.sharedMaterial = mat;
        //             mat.color = colors[i];

        //         }
        //     }
        //     else
        //     {
        //         // if no color provided, hide or fallback: keep existing material
        //     }
        // }

        for (int i = 0; i < meshPieces.Count; ++i)
        {
            var piece = meshPieces[i];
            if (piece == null) continue;

            bool hasColor = (i < n && colors[i] != Color.clear);
            piece.gameObject.SetActive(hasColor);

            var rends = piece.GetComponentsInChildren<MeshRenderer>(true);
            if (rends == null || rends.Length == 0) continue;

            if (hasColor)
            {
                foreach (var r in rends)
                {
                    if (r == null) continue;

                    // ✅ Tạo instance riêng để đổi màu mà không ảnh hưởng prefab gốc
                    var matInst = new Material(r.sharedMaterial);
                    matInst.color = colors[i];

                    // Dùng .material để Unity auto tạo instance riêng và cập nhật frame render hiện tại
                    r.material = matInst;
                    r.enabled = true; // Đảm bảo bật renderer
                }
            }
            else
            {
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    r.enabled = false;
                }
            }
        }


        // Update assignedColorTypes for possible future queries
        assignedColorTypes.Clear();
        if (types != null)
        {
            for (int i = 0; i < Mathf.Min(types.Length, meshPieces.Count); i++)
                assignedColorTypes.Add(types[i]);
        }
    }

    public (Color[], JellyColorType[]) GetPieceColorData()
    {
        List<Color> colors = new();
        List<JellyColorType> types = new();

        var meshPieces = new List<Transform>();
        foreach (Transform child in transform)
        {
            // if (child.name.Contains("Jelly"))
                meshPieces.Add(child);
        }

        int totalRenderers = 0;
        foreach (var child in meshPieces)
        {
            totalRenderers += child.GetComponentsInChildren<MeshRenderer>(true).Length;
        }
        Debug.Log($"[JellyColorRandomizer] '{name}' has {meshPieces.Count} top-level children, total {totalRenderers} renderers");

        for (int i = 0; i < meshPieces.Count; i++)
        {
            var rends = meshPieces[i].GetComponentsInChildren<MeshRenderer>(true);
            if (rends.Length == 0) continue;

            var mat = rends[0].sharedMaterial;
            if (mat != null)
            {
                colors.Add(mat.color);
                var found = System.Array.Find(materialSet, m => m.material == mat);
                types.Add(found.material != null ? found.type : JellyColorType.Blue);
            }
        }

        return (colors.ToArray(), types.ToArray());
    }
}