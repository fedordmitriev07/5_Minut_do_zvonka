using UnityEngine;

/// Одиночное хранилище: предмет ставится сверху или прижимается снизу.
[DisallowMultipleComponent]
public class ItemSocket : ItemContainerBase
{
    public enum PlacementMode { Anchor, OnTop }
    public enum PlacementSide { Top, Bottom }

    [Header("Одиночное хранилище")]
    [SerializeField] private InventoryItem startItem;
    [Tooltip("OnTop — предмет ставится относительно поверхности корпуса")]
    [SerializeField] private PlacementMode placement = PlacementMode.OnTop;
    [Tooltip("Top — над верхней гранью, Bottom — прижат к нижней грани")]
    [SerializeField] private PlacementSide side = PlacementSide.Top;
    [Tooltip("Зазор между постаментом и предметом, в метрах")]
    [SerializeField] private float surfaceGap = 0.01f;
    [Tooltip("Что считать поверхностью. Пусто = Renderer'ы корпуса")]
    [SerializeField] private Renderer[] surfaceRenderers;
    [SerializeField] private bool highlightItem = true;

    [Header("Видимость")]
    [Tooltip("Скрыть корпус постамента: остаётся виден только предмет")]
    [SerializeField] private bool hideBody = false;

    [Header("Управление")]
    [Tooltip("true = Shift не учитывается: есть предмет — берём, пусто — кладём")]
    [SerializeField] private bool ignoreShift = true;

    [Header("Временное хранилище")]
    [SerializeField] private bool destroyWhenEmptied = false;
    [SerializeField] private float destroyDelay = 0.2f;

    public InventoryItem CurrentItem { get; private set; }
    public override int Count => CurrentItem != null ? 1 : 0;
    public bool IsTemporary => destroyWhenEmptied;

    private bool _hadItem;
    private bool _destroying;

    private void Start()
    {
        if (startItem != null) Place(startItem);
        ApplyBodyVisibility();
    }

    public void MakeTemporary(float delay)
    {
        destroyWhenEmptied = true;
        destroyDelay = Mathf.Max(0f, delay);
    }

    public void SetBodyVisible(bool visible)
    {
        hideBody = !visible;
        ApplyBodyVisibility();
    }

    private void ApplyBodyVisibility()
    {
        var rs = OwnRenderers;
        if (rs == null) return;

        bool show = !hideBody;
        for (int i = 0; i < rs.Length; i++)
            if (rs[i] != null) rs[i].enabled = show;
    }

    // ---------- Реакция на клики ----------

    public override void OnClick(HandInventory inv, bool shift)
    {
        if (_destroying) return;

        if (!ignoreShift)
        {
            base.OnClick(inv, shift);
            return;
        }

        if (HasItems) TryTake(inv);
        else TryStore(inv);
    }

    public override void OnHold(HandInventory inv, bool shift) { }

    // ---------- Содержимое ----------

    public void Place(InventoryItem item)
    {
        if (item == null || _destroying) return;
        if (CurrentItem != null) { RaiseFailed("Хранилище занято"); return; }

        CurrentItem = item;
        _hadItem = true;
        item.CurrentContainer = this;
        if (highlightItem) TrackItemVisuals(item);

        item.AttachToSocket(Anchor, GetPlacementOffset(item));
        RaiseStored(item);
    }

    public override void RemoveItem(InventoryItem item)
    {
        if (item == null || item != CurrentItem) return;

        CurrentItem = null;
        item.CurrentContainer = null;
        ForgetItemVisuals();
        RaiseChanged();

        if (destroyWhenEmptied && _hadItem && !_destroying)
        {
            _destroying = true;
            SetHovered(false);
            Destroy(gameObject, destroyDelay);
        }
    }

    public override bool TryStore(HandInventory inv)
    {
        if (inv == null || _destroying) return false;
        if (CurrentItem != null) { RaiseFailed("Хранилище занято"); return false; }

        var candidate = inv.PeekRightFirst();
        if (candidate == null) { RaiseFailed("В руках пусто"); return false; }
        if (!Accepts(candidate)) { RaiseFailed("Предмет не подходит"); return false; }

        if (!inv.TryRemoveRightFirst(out InventoryItem item)) return false;
        Place(item);
        return true;
    }

    public override bool TryTake(HandInventory inv)
    {
        if (inv == null || _destroying) return false;
        if (CurrentItem == null) { RaiseFailed("Хранилище пусто"); return false; }
        if (inv.IsFull) { RaiseFailed("Руки заняты"); return false; }

        var item = CurrentItem;
        if (!inv.TryAdd(item)) return false;

        RaiseTaken(item);
        return true;
    }

    // ---------- Посадка предмета ----------

    private Vector3 GetPlacementOffset(InventoryItem item)
    {
        if (placement == PlacementMode.Anchor) return Vector3.zero;

        float anchorY = Mathf.Abs(Anchor.lossyScale.y);
        if (anchorY < 0.0001f) anchorY = 1f;

        GetSurfaceRange(out float topLocal, out float bottomLocal);

        if (side == PlacementSide.Top)
        {
            float bottomWorld = item.BottomOffset * item.BaseWorldScale.y;
            float lift = (bottomWorld + surfaceGap) / anchorY;
            return new Vector3(0f, topLocal + lift, 0f);
        }
        else
        {
            float topWorld = item.TopOffset * item.BaseWorldScale.y;
            float drop = (topWorld + surfaceGap) / anchorY;
            return new Vector3(0f, bottomLocal - drop, 0f);
        }
    }

    /// Верхняя и нижняя граница корпуса в локальных единицах якоря.
    private void GetSurfaceRange(out float top, out float bottom)
    {
        top = float.NegativeInfinity;
        bottom = float.PositiveInfinity;

        var rs = (surfaceRenderers != null && surfaceRenderers.Length > 0) ? surfaceRenderers : OwnRenderers;

        if (rs != null)
        {
            foreach (var r in rs)
            {
                if (r == null) continue;
                if (hideBody && !r.enabled) continue;   // у скрытого тела рендереры не берём

                Bounds b = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3(
                        (c & 1) == 0 ? b.min.x : b.max.x,
                        (c & 2) == 0 ? b.min.y : b.max.y,
                        (c & 4) == 0 ? b.min.z : b.max.z);

                    float y = Anchor.InverseTransformPoint(corner).y;
                    if (y > top) top = y;
                    if (y < bottom) bottom = y;
                }
            }
        }

        if (top <= float.NegativeInfinity)
        {
            var col = GetComponent<Collider>();
            if (col != null)
            {
                Bounds b = col.bounds;
                top = Anchor.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y;
                bottom = Anchor.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)).y;
            }
            else
            {
                top = 0f;
                bottom = 0f;
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = destroyWhenEmptied ? new Color(1f, 0.7f, 0.3f, 0.9f) : new Color(0.4f, 1f, 0.6f, 0.9f);
        Gizmos.DrawWireCube(Anchor.position, Vector3.one * 0.2f);
    }
}