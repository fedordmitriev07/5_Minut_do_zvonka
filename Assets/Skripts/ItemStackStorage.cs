using System.Collections.Generic;
using UnityEngine;

/// Хранилище-стопка: без ограничений, LIFO, предметы спрятаны внутри.
/// Само определяет содержимое и регистрирует его в глобальном массиве ItemRegistry.
[DisallowMultipleComponent]
public class ItemStackStorage : ItemContainerBase
{
    public enum CollectMode { None, Children, Volume, Both }

    [Header("Стопка")]
    [Tooltip("Что лежит внутри при старте. Последний в списке = верхний")]
    [SerializeField] private List<InventoryItem> startItems = new List<InventoryItem>();
    [Tooltip("0 = без ограничений")]
    [SerializeField] private int maxItems = 0;
    [Tooltip("Масштаб предмета внутри. 0.2 = «сжимается», входя в хранилище")]
    [SerializeField] private float storedScaleMultiplier = 1f;

    [Header("Автоопределение содержимого")]
    [Tooltip("Children — среди дочерних объектов, Volume — внутри коллайдера ящика, Both — оба способа")]
    [SerializeField] private CollectMode collectOnStart = CollectMode.Both;
    [Tooltip("Слои предметов для поиска по объёму")]
    [SerializeField] private LayerMask itemMask = ~0;
    [Tooltip("Размер зоны поиска, если на корне ящика нет коллайдера")]
    [SerializeField] private Vector3 fallbackBoxSize = Vector3.one * 0.5f;

    [Header("Глобальный массив")]
    [SerializeField] private bool registerInGlobalRegistry = true;

    private readonly List<InventoryItem> _stack = new List<InventoryItem>();

    public override int Count => _stack.Count;
    public bool IsFull => maxItems > 0 && _stack.Count >= maxItems;
    public InventoryItem TopItem => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;
    public IReadOnlyList<InventoryItem> Items => _stack;

    /// Копия содержимого ящика обычным массивом.
    public InventoryItem[] ContentsArray => _stack.ToArray();

    private void Start()
    {
        for (int i = 0; i < startItems.Count; i++)
            if (startItems[i] != null) Push(startItems[i], true);

        CollectInside();
    }

    // ---------- Определение содержимого ----------

    /// Найти предметы внутри ящика и добавить их в стопку. Можно вызывать вручную.
    [ContextMenu("Собрать предметы внутри")]
    public void CollectInside()
    {
        if (collectOnStart == CollectMode.None) return;

        var found = new List<InventoryItem>();

        if (collectOnStart == CollectMode.Children || collectOnStart == CollectMode.Both)
            found.AddRange(GetComponentsInChildren<InventoryItem>(true));

        if (collectOnStart == CollectMode.Volume || collectOnStart == CollectMode.Both)
            CollectFromVolume(found);

        for (int i = 0; i < found.Count; i++)
        {
            var item = found[i];
            if (item == null || item.IsHeld || _stack.Contains(item)) continue;
            if (!Accepts(item)) continue;

            Push(item, true);   // мгновенно складываем и прячем
        }
    }

    private void CollectFromVolume(List<InventoryItem> result)
    {
        Bounds b = GetVolume();

        Collider[] hits = Physics.OverlapBox(b.center, b.extents, Quaternion.identity,
                                             itemMask, QueryTriggerInteraction.Collide);

        for (int i = 0; i < hits.Length; i++)
        {
            var item = hits[i].GetComponentInParent<InventoryItem>();
            if (item == null || item.IsHeld) continue;
            if (!b.Contains(item.transform.position)) continue;   // центр предмета должен быть внутри

            result.Add(item);
        }
    }

    private Bounds GetVolume()
    {
        var col = GetComponent<Collider>();
        if (col != null && col.enabled) return col.bounds;

        return new Bounds(transform.position, fallbackBoxSize);
    }

    // ---------- Стопка ----------

    public void Push(InventoryItem item, bool instant = false)
    {
        if (item == null || _stack.Contains(item)) return;

        _stack.Add(item);                       // конец списка = верх стопки
        item.CurrentContainer = this;
        item.AttachToStorage(Anchor, storedScaleMultiplier, instant);

        if (registerInGlobalRegistry) ItemRegistry.Register(item);

        RaiseStored(item);
    }

    public override void RemoveItem(InventoryItem item)
    {
        if (item == null) return;

        if (_stack.Remove(item))
        {
            if (item.CurrentContainer == this) item.CurrentContainer = null;
            if (registerInGlobalRegistry) ItemRegistry.Unregister(item);

            RaiseChanged();
        }
    }

    public override bool TryStore(HandInventory inv)
    {
        if (inv == null) return false;

        var candidate = inv.PeekRightFirst();
        if (candidate == null) { RaiseFailed("В руках пусто"); return false; }
        if (!Accepts(candidate)) { RaiseFailed("Предмет не подходит"); return false; }
        if (IsFull) { RaiseFailed("Хранилище заполнено"); return false; }

        if (!inv.TryRemoveRightFirst(out InventoryItem item)) return false;

        Push(item);
        return true;
    }

    public override bool TryTake(HandInventory inv)
    {
        if (inv == null) return false;

        if (!HasItems) { RaiseFailed("Хранилище пусто"); return false; }
        if (inv.IsFull) { RaiseFailed("Руки заняты"); return false; }

        var item = TopItem;                     // последний положенный
        if (!inv.TryAdd(item)) return false;    // TryAdd сам снимет предмет со стопки

        RaiseTaken(item);
        return true;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _stack.Count; i++)
            if (_stack[i] != null) ItemRegistry.Unregister(_stack[i]);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireCube(Anchor.position, Vector3.one * 0.2f);

        Gizmos.color = new Color(1f, 0.9f, 0.3f, 0.35f);
        var col = GetComponent<Collider>();
        Bounds b = (col != null && col.enabled) ? col.bounds : new Bounds(transform.position, fallbackBoxSize);
        Gizmos.DrawWireCube(b.center, b.size);

#if UNITY_EDITOR
        int n = Application.isPlaying ? _stack.Count : startItems.Count;
        UnityEditor.Handles.Label(Anchor.position + Vector3.up * 0.25f, $"{name}: {n} шт.");
#endif
    }
}