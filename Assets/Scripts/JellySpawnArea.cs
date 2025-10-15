using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class JellySpawnArea : MonoBehaviour
{
    [Header("Spawn Settings")]
    public Transform[] spawnSlots;            // gán Slot_1, Slot_2
    public GameObject[] jellyPrefabs;         // danh sách prefab Jelly
    public float spawnScale = 1.2f;           // scale khi spawn

    public float jellyYOffset = 0.05f;        // jelly cao hơn nền

    // internal
    private readonly List<SpawnSlot> slots = new();

    void Start()
    {
        InitializeSlots();
        GenerateNewJellies();
    }

    // Tạo danh sách slot và thêm nền tròn nếu có
    void InitializeSlots()
    {
        slots.Clear();

        for (int i = 0; i < spawnSlots.Length; i++)
        {
            var slotTransform = spawnSlots[i];
            var s = new SpawnSlot(slotTransform, this, i);

            slots.Add(s);
        }
    }

    [ContextMenu("Generate New Jellies")] // Cho phép click phải gọi lại trong Editor
    public void GenerateNewJellies()
    {
        if (spawnSlots == null || spawnSlots.Length == 0)
        {
            Debug.LogWarning("JellySpawnArea: chưa gán slot spawn nào!");
            return;
        }

        if (jellyPrefabs == null || jellyPrefabs.Length == 0)
        {
            Debug.LogWarning("JellySpawnArea: chưa gán danh sách prefab Jelly!");
            return;
        }

        for (int i = 0; i < slots.Count; i++)
            SpawnNewJellyAtSlot(i);
    }

    // Sinh Jelly mới tại slot chỉ định
    public void SpawnNewJellyAtSlot(int index)
    {
        if (index < 0 || index >= slots.Count) return;
        var slot = slots[index];

        // Giữ lại nền tròn, chỉ xóa Jelly cũ (nếu có)
        slot.ClearStationary();

        // chọn random prefab Jelly
        GameObject prefab = jellyPrefabs[Random.Range(0, jellyPrefabs.Length)];
        GameObject inst = Instantiate(prefab, slot.transform);
        inst.transform.localPosition = new Vector3(0f, jellyYOffset, 0f);
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one * spawnScale;

        // thêm logic JellyDraggable
        var drag = inst.GetComponent<JellyDraggable>();
        if (drag != null)
        {
            drag.jellyType = JellyType.Spawned;
            drag.SetOrigin(this, index);
        }

        slot.currentJelly = inst;
        slot.state = SpawnSlot.State.Occupied;

        // Debug.Log($"[JellySpawnArea] Spawned '{prefab.name}' vào Slot_{index}");
    }

    // Gọi khi người chơi đặt Jelly thành công
    // public void OnJellyPlacedFromSlot(int slotIndex)
    // {
    //     if (slotIndex < 0 || slotIndex >= slots.Count) return;
    //     var slot = slots[slotIndex];

    //     slot.currentJelly = null;
    //     slot.state = SpawnSlot.State.Empty;

    //     // spawn mới sau khi Jelly cũ được đặt thành công
    //     SpawnNewJellyAtSlot(slotIndex);
    // }

    public void OnJellyPlacedFromSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= slots.Count) return;
        StartCoroutine(DelayedSpawn(slotIndex));
    }

    private IEnumerator DelayedSpawn(int slotIndex)
    {
        // Đợi tới frame kế để GridManager destroy xong object cũ
        yield return null;
        SpawnNewJellyAtSlot(slotIndex);
        
        if (GridManager.Instance != null)
        {
            GridManager.Instance.CheckMatchesForCell(GridManager.Instance.lastPlacedCellId);
        }
    }

    // ---- Nested class cho slot ----
    public class SpawnSlot
    {
        public enum State { Empty, Occupied, Reserved }
        public Transform transform;
        public GameObject currentJelly;
        public State state;
        private readonly JellySpawnArea owner;
        public int index;

        public SpawnSlot(Transform t, JellySpawnArea area, int idx)
        {
            transform = t;
            owner = area;
            index = idx;
            currentJelly = null;
            state = State.Empty;
        }

        // Xóa các Jelly tĩnh (không phải đang kéo)
        public void ClearStationary()
        {
            if (transform == null) return;
            var toDestroy = new List<Transform>();

            foreach (Transform c in transform)
            {
                var d = c.GetComponent<JellyDraggable>();
                if (d != null && d.IsDragging()) continue; // skip dragging
                toDestroy.Add(c);
            }

            foreach (var t in toDestroy)
                GameObject.Destroy(t.gameObject);
        }
    }
}
