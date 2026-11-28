using System;
using System.Collections.Generic;
using UnityEngine;

/// База хранилищ: подсветка корпуса, наведение, события и схема реакции на клики.
/// Логику хранения пишут наследники: ItemSocket и ItemStackStorage.
public abstract class ItemContainerBase : MonoBehaviour
{
    [Header("Подсветка")]
    [Tooltip("Пусто = Renderer'ы корпуса (предметы исключаются автоматически)")]
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private Material highlightMaterial;
    [Tooltip("Что увеличивать при наведении. Пусто = без изменения масштаба")]
    [SerializeField] private Transform scaleTarget;
    [SerializeField] private float hoverScale = 1.05f;
    [SerializeField] private float highlightSpeed = 10f;

    [Header("Общее")]
    [Tooltip("Куда попадают предметы. Пусто = этот объект")]
    [SerializeField] protected Transform itemAnchor;
    [Tooltip("Пусто = принимает любой предмет, иначе только с таким Type Id")]
    [SerializeField] protected string requiredTypeId;

    public abstract int Count { get; }
    public abstract bool TryStore(HandInventory inv);
    public abstract bool TryTake(HandInventory inv);
    public abstract void RemoveItem(InventoryItem item);

    public bool HasItems => Count > 0;
    public bool IsHovered { get; private set; }
    public Transform Anchor => itemAnchor != null ? itemAnchor : transform;

    public event Action<InventoryItem> ItemStored;
    public event Action<InventoryItem> ItemTaken;
    public event Action Changed;
    public event Action<string> InteractionFailed;

    protected Renderer[] OwnRenderers => _own;

    private Renderer[] _own;
    private Material[][] _ownOriginal, _ownHi;
    private Renderer[] _item;
    private Material[][] _itemOriginal, _itemHi;
    private Vector3 _scaleBase;
    private float _t;

    protected virtual void Awake()
    {
        if (itemAnchor == null) itemAnchor = transform;
        if (scaleTarget != null) _scaleBase = scaleTarget.localScale;

        if (renderers != null && renderers.Length > 0)
        {
            _own = renderers;
        }
        else
        {
            var list = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r != null && r.GetComponentInParent<InventoryItem>() == null)
                    list.Add(r);
            _own = list.ToArray();
        }

        _ownOriginal = Capture(_own);
        _ownHi = MakeHighlight(_own, highlightMaterial);
    }

    protected virtual void Update()
    {
        if (scaleTarget == null) return;

        float goal = IsHovered ? 1f : 0f;
        if (Mathf.Approximately(_t, goal)) return;

        _t = Mathf.MoveTowards(_t, goal, highlightSpeed * Time.deltaTime);
        scaleTarget.localScale = _scaleBase * Mathf.Lerp(1f, hoverScale, _t);
    }

    // ---------- Наведение ----------

    public void SetHovered(bool value)
    {
        if (IsHovered == value) return;
        IsHovered = value;
        ApplyHighlight();
    }

    public bool Accepts(InventoryItem item) =>
        item != null && (string.IsNullOrEmpty(requiredTypeId) || item.TypeId == requiredTypeId);

    // ---------- Схема кликов (наследники могут переопределить) ----------

    /// Одиночный клик ЛКМ. По умолчанию: Shift — взять, без Shift — положить.
    public virtual void OnClick(HandInventory inv, bool shift)
    {
        if (shift) TryTake(inv);
        else TryStore(inv);
    }

    /// Удержание ЛКМ (повторное взятие). По умолчанию — только с Shift.
    public virtual void OnHold(HandInventory inv, bool shift)
    {
        if (shift) TryTake(inv);
    }

    // ---------- Подсветка видимого предмета ----------

    protected void TrackItemVisuals(InventoryItem item)
    {
        ForgetItemVisuals();
        if (item == null) return;

        _item = item.GetComponentsInChildren<Renderer>(true);
        _itemOriginal = Capture(_item);
        _itemHi = MakeHighlight(_item, highlightMaterial);
        ApplyHighlight();
    }

    protected void ForgetItemVisuals()
    {
        if (_item == null) return;
        Apply(_item, _itemOriginal);
        _item = null; _itemOriginal = null; _itemHi = null;
    }

    private void ApplyHighlight()
    {
        if (highlightMaterial == null) return;
        Apply(_own, IsHovered ? _ownHi : _ownOriginal);
        if (_item != null) Apply(_item, IsHovered ? _itemHi : _itemOriginal);
    }

    // ---------- События для наследников ----------

    protected void RaiseStored(InventoryItem item) { ItemStored?.Invoke(item); Changed?.Invoke(); }
    protected void RaiseTaken(InventoryItem item) { ItemTaken?.Invoke(item); Changed?.Invoke(); }
    protected void RaiseChanged() => Changed?.Invoke();
    protected void RaiseFailed(string reason) => InteractionFailed?.Invoke(reason);

    // ---------- Утилиты по материалам ----------

    protected static Material[][] Capture(Renderer[] rs)
    {
        if (rs == null) return null;
        var res = new Material[rs.Length][];
        for (int i = 0; i < rs.Length; i++)
            if (rs[i] != null) res[i] = rs[i].sharedMaterials;
        return res;
    }

    protected static Material[][] MakeHighlight(Renderer[] rs, Material mat)
    {
        if (rs == null || mat == null) return null;
        var res = new Material[rs.Length][];
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] == null) continue;
            var arr = new Material[rs[i].sharedMaterials.Length];
            for (int j = 0; j < arr.Length; j++) arr[j] = mat;
            res[i] = arr;
        }
        return res;
    }

    protected static void Apply(Renderer[] rs, Material[][] mats)
    {
        if (rs == null || mats == null) return;
        for (int i = 0; i < rs.Length && i < mats.Length; i++)
            if (rs[i] != null && mats[i] != null) rs[i].sharedMaterials = mats[i];
    }

    protected virtual void OnDisable()
    {
        SetHovered(false);
        _t = 0f;
        if (scaleTarget != null) scaleTarget.localScale = _scaleBase;
    }
}