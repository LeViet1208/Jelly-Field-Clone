using UnityEngine;

public enum JellyType
{
    Preset,
    Spawned
}

public class JellyDraggable : MonoBehaviour
{
    private Camera mainCam;
    private bool isDragging;
    private Vector3 offset;
    private Vector3 originalPos;
    private float dragHeight = 0.05f;

    public JellyType jellyType = JellyType.Spawned;

    // origin info (set when spawned into slot)
    private JellySpawnArea originArea = null;
    private int originSlotIndex = -1;

    void Start()
    {
        mainCam = Camera.main;
        originalPos = transform.position;

        if (jellyType == JellyType.Preset)
            enabled = false;
    }

    void Update()
    {

        if (!enabled || this == null) return;
        if (!gameObject.activeInHierarchy) return;  
#if UNITY_EDITOR
        HandleMouseInput();
#else
        HandleTouchInput();
#endif
    }

    public void SetOrigin(JellySpawnArea area, int slotIndex)
    {
        originArea = area;
        originSlotIndex = slotIndex;
    }

    public bool IsDragging() => isDragging;

    // --- Input handlers (same as before) ---
    void HandleMouseInput()
    {
        if (Input.GetMouseButtonDown(0))
            StartDrag(Input.mousePosition);
        else if (Input.GetMouseButton(0) && isDragging)
            Drag(Input.mousePosition);
        else if (Input.GetMouseButtonUp(0))
            EndDrag();
    }

    void HandleTouchInput()
    {
        if (Input.touchCount == 0) return;
        Touch t = Input.GetTouch(0);
        if (t.phase == TouchPhase.Began) StartDrag(t.position);
        else if (t.phase == TouchPhase.Moved && isDragging) Drag(t.position);
        else if (t.phase == TouchPhase.Ended) EndDrag();
    }

    void StartDrag(Vector2 screenPos)
    {
        if (jellyType == JellyType.Preset) return;

        Ray ray = mainCam.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            if (hit.transform == transform)
            {
                isDragging = true;
                offset = transform.position - hit.point;
                originalPos = transform.position;

                // detach from slot early: don't destroy original object in slot Clear
                // Reparent to jellyContainer if exists (preserve world pos)
                if (GridManager.Instance != null && GridManager.Instance.jellyContainer != null)
                    transform.SetParent(GridManager.Instance.jellyContainer, true);
                else
                    transform.SetParent(null, true);

                // mark slot as reserved (do not spawn replacement now)
                if (originArea != null && originSlotIndex >= 0)
                {
                    // find slot and mark reserved by clearing reference but not destroying
                    int idx = originSlotIndex;
                    // we don't have direct access to slot object here; owner manages spawn on confirm/cancel
                }

                Debug.Log($"Start dragging {name} from slot {originSlotIndex}");
            }
        }
    }

    void Drag(Vector2 screenPos)
    {
        if (!isDragging) return;
        Ray ray = mainCam.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            Vector3 target = hit.point + offset;
            target.y = dragHeight;
            transform.position = target;
        }
    }

    void EndDrag()
    {
        if (!enabled || this == null) return;
        if (!gameObject.activeInHierarchy) return;

        if (!isDragging) return;
        isDragging = false;
        TrySnapToCell();
    }

    void TrySnapToCell()
    {
        var nearest = FindNearestCell();
        if (nearest != null)
        {
            if (!GridManager.Instance.IsOccupied(nearest.id))
            {
                // Temporary: parent to container to avoid slot hierarchy issues (keep world pos)
                if (GridManager.Instance != null && GridManager.Instance.jellyContainer != null)
                    transform.SetParent(GridManager.Instance.jellyContainer, true);

                // Align visual center to cell center (use GridManager's y offset so both use same baseline)
                GridManager.Instance.AlignJellyToCell(gameObject, nearest.transform, GridManager.Instance.jellyYOffset);

                // Reset rotation & scale
                transform.rotation = Quaternion.identity;
                transform.localScale = Vector3.one;

                // Register
                bool success = GridManager.Instance.RegisterJelly(nearest.id, gameObject);
                if (success)
                {
                    jellyType = JellyType.Preset;
                    enabled = false;

                    if (originArea != null && originSlotIndex >= 0)
                        originArea.OnJellyPlacedFromSlot(originSlotIndex);

                    Debug.Log($"[JellyDraggable] Jelly {name} đã đặt vào Cell_{nearest.id}");
                    return;
                }
            }
        }

        ReturnToOriginSlot();
    }


    void ReturnToOriginSlot()
    {
        // If originArea still exists and slot transform exists, reparent back
        if (originArea != null && originSlotIndex >= 0)
        {
            // try to reparent back under the slot transform (if still empty or occupied by different)
            Transform slotT = null;
            if (originSlotIndex < originArea.spawnSlots.Length)
                slotT = originArea.spawnSlots[originSlotIndex];

            if (slotT != null)
            {
                transform.SetParent(slotT, true);
                transform.position = slotT.position; // keep at slot world pos
            }
            else
            {
                transform.position = originalPos;
            }
        }
        else
        {
            transform.position = originalPos;
        }

        Debug.Log($"Return jelly {name} to origin slot {originSlotIndex}");
    }

    GridCell FindNearestCell()
    {
        float minDist = float.MaxValue;
        GridCell nearest = null;
        foreach (var kv in GridManager.Instance.GetAllCells())
        {
            float dist = Vector3.Distance(transform.position, kv.Value.transform.position);
            if (dist < minDist)
            {
                minDist = dist;
                nearest = kv.Value;
            }
        }
        return (nearest != null && minDist < 1.2f) ? nearest : null;
    }
}