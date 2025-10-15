using UnityEngine;

public class TestGridAtMarker : MonoBehaviour
{
    [Header("Prefab Jelly Grid cần spawn")]
    public GameObject gridPrefab; // Kéo Grid_1, Grid_2_1... vào đây

    [Header("Marker - vị trí tham chiếu trong Scene")]
    public Transform spawnMarker; // Kéo GameObject rỗng làm mốc spawn

    [Header("Tùy chọn")]
    public bool matchMarkerRotation = false;
    public float jellyScale = 1f;      // điều chỉnh scale thủ công nếu muốn
    public float heightOffset = 0.0f;  // để nâng nó lên khỏi mặt phẳng

    void Start()
    {
        if (gridPrefab == null)
        {
            Debug.LogWarning("⚠️ Chưa gán prefab Jelly Grid để spawn!");
            return;
        }

        // Nếu không có marker thì spawn tại (0,0,0)
        Vector3 pos = spawnMarker ? spawnMarker.position : Vector3.zero;
        pos.y += heightOffset;

        Quaternion rot = matchMarkerRotation && spawnMarker ? spawnMarker.rotation : Quaternion.identity;

        // Spawn độc lập (không có parent)
        GameObject inst = Instantiate(gridPrefab, pos, rot);
        inst.transform.localScale = Vector3.one * jellyScale;

        Debug.Log($"✅ Spawned prefab '{gridPrefab.name}' tại {pos}, scale = {inst.transform.localScale}");
    }
}
