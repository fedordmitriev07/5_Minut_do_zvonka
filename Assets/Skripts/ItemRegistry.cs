using System;
using System.Collections.Generic;
using UnityEngine;

/// Глобальный массив предметов, которые сейчас лежат в хранилищах.
/// Доступен из любого скрипта без ссылок: ItemRegistry.Items
public static class ItemRegistry
{
    private static readonly List<InventoryItem> _items = new List<InventoryItem>();
    private static InventoryItem[] _array = Array.Empty<InventoryItem>();

    /// Глобальный массив. Не изменяйте его вручную — он пересобирается автоматически.
    public static InventoryItem[] Items => _array;
    public static int Count => _items.Count;

    /// Вызывается при любом изменении состава.
    public static event Action Changed;

    public static bool Register(InventoryItem item)
    {
        if (item == null || _items.Contains(item)) return false;

        _items.Add(item);
        Rebuild();
        return true;
    }

    public static bool Unregister(InventoryItem item)
    {
        if (item == null) return false;
        if (!_items.Remove(item)) return false;

        Rebuild();
        return true;
    }

    public static void Clear()
    {
        _items.Clear();
        Rebuild();
    }

    /// Содержимое конкретного хранилища.
    public static InventoryItem[] GetItems(ItemContainerBase container)
    {
        var result = new List<InventoryItem>();
        for (int i = 0; i < _items.Count; i++)
            if (_items[i] != null && _items[i].CurrentContainer == container)
                result.Add(_items[i]);

        return result.ToArray();
    }

    /// Сколько предметов данного типа лежит в хранилищах.
    public static int CountOf(string typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return 0;

        int n = 0;
        for (int i = 0; i < _items.Count; i++)
            if (_items[i] != null && _items[i].TypeId == typeId) n++;

        return n;
    }

    /// Первый предмет данного типа (или null).
    public static InventoryItem Find(string typeId)
    {
        for (int i = 0; i < _items.Count; i++)
            if (_items[i] != null && _items[i].TypeId == typeId) return _items[i];

        return null;
    }

    public static string[] Names()
    {
        var result = new string[_items.Count];
        for (int i = 0; i < _items.Count; i++)
            result[i] = _items[i] != null ? _items[i].DisplayName : "(null)";

        return result;
    }

    private static void Rebuild()
    {
        _items.RemoveAll(i => i == null);   // убираем уничтоженные объекты
        _array = _items.ToArray();
        Changed?.Invoke();
    }

    /// Сброс статики при входе в Play Mode (важно, если отключён Domain Reload).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _items.Clear();
        _array = Array.Empty<InventoryItem>();
        Changed = null;
    }
}