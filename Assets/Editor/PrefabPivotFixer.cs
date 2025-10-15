#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

public static class PrefabPivotFixer
{
    [MenuItem("Tools/Prefabs/Fix Selected Prefabs Pivot (Add Root)")]
    public static void FixSelectedPrefabs()
    {
        var objs = Selection.objects;
        if (objs == null || objs.Length == 0)
        {
            Debug.LogWarning("[PivotFixer] Vui lòng chọn prefab(s) trong Project window (chứ không phải trong Hierarchy).");
            return;
        }

        if (!EditorUtility.DisplayDialog("Fix Prefab Pivot",
            $"Bạn sắp xử lý {objs.Length} prefab(s). Nên backup trước khi chạy.\n\nTiếp tục?",
            "Tiếp tục", "Huỷ")) return;

        int fixedCount = 0;
        foreach (var o in objs)
        {
            string path = AssetDatabase.GetAssetPath(o);
            if (string.IsNullOrEmpty(path)) continue;
            if (!path.EndsWith(".prefab")) continue;

            // backup
            string backupDir = "Assets/BackupPrefabs";
            if (!AssetDatabase.IsValidFolder(backupDir))
                AssetDatabase.CreateFolder("Assets", "BackupPrefabs");

            string fileName = Path.GetFileName(path);
            string backupPath = Path.Combine(backupDir, fileName);
            if (!File.Exists(backupPath))
            {
                AssetDatabase.CopyAsset(path, backupPath);
                Debug.Log($"[PivotFixer] Backup saved: {backupPath}");
            }

            var prefabRoot = PrefabUtility.LoadPrefabContents(path);
            if (prefabRoot == null) continue;

            bool alreadyWrapped = false;
            foreach (Transform t in prefabRoot.transform)
            {
                if (t.name == "__PivotRoot")
                {
                    alreadyWrapped = true;
                    break;
                }
            }

            if (!alreadyWrapped)
            {
                GameObject wrapper = new GameObject("__PivotRoot");
                wrapper.transform.SetParent(prefabRoot.transform, false);

                // gom tất cả con hiện tại vào wrapper
                var children = new Transform[prefabRoot.transform.childCount - 1];
                int idx = 0;
                foreach (Transform child in prefabRoot.transform)
                {
                    if (child == wrapper.transform) continue;
                    children[idx++] = child;
                }
                foreach (var t in children)
                {
                    if (t == null) continue;
                    t.SetParent(wrapper.transform, true);
                }

                wrapper.transform.localPosition = Vector3.zero;
                wrapper.transform.localRotation = Quaternion.identity;
                wrapper.transform.localScale = Vector3.one;

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, path);
                fixedCount++;
                Debug.Log($"[PivotFixer] ✅ Fixed pivot for {path}");
            }
            else
            {
                Debug.Log($"[PivotFixer] ⏩ Bỏ qua (đã có __PivotRoot): {path}");
            }

            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("PivotFixer", $"Hoàn tất! Đã fix {fixedCount} prefab(s).", "OK");
    }
}
#endif
