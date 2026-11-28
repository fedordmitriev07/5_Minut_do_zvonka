using System;
using UnityEngine;

[DisallowMultipleComponent]
public class HandInventory : MonoBehaviour
{
    public static HandInventory Instance { get; private set; }

    [Header("Точки рук (дети камеры)")]
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform leftHand;
    [SerializeField] private bool createAnchorsIfEmpty = true;
    [SerializeField] private Vector3 rightAnchorLocalPos = new Vector3(0.32f, -0.22f, 0.55f);
    [SerializeField] private Vector3 leftAnchorLocalPos = new Vector3(-0.32f, -0.22f, 0.55f);

    public InventoryItem RightItem => _slots[0];
    public InventoryItem LeftItem => _slots[1];
    public bool IsFull => _slots[0] != null && _slots[1] != null;
    public bool IsEmpty => _slots[0] == null && _slots[1] == null;

    /// Для UI/звука: вызывается при любом изменении содержимого рук.
    public event Action Changed;

    private readonly InventoryItem[] _slots = new InventoryItem[2]; // 0 = правая, 1 = левая
    private readonly Transform[] _anchors = new Transform[2];

    private void Awake()
    {
        Instance = this;

        if (createAnchorsIfEmpty)
        {
            if (rightHand == null) rightHand = CreateAnchor("Hand_Right", rightAnchorLocalPos);
            if (leftHand == null) leftHand = CreateAnchor("Hand_Left", leftAnchorLocalPos);
        }

        _anchors[0] = rightHand;
        _anchors[1] = leftHand;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// Берём предмет: свободная правая, иначе левая. false = руки заняты.
    public bool TryAdd(InventoryItem item)
    {
        if (item == null || item.IsHeld) return false;

        int slot = _slots[0] == null ? 0 : (_slots[1] == null ? 1 : -1);
        if (slot < 0) return false;

        if (_anchors[slot] == null)
        {
            Debug.LogWarning($"[{nameof(HandInventory)}] Не задана точка руки для слота {slot}.", this);
            return false;
        }

        _slots[slot] = item;
        item.AttachToHand(_anchors[slot]);
        Changed?.Invoke();
        return true;
    }

    /// Кладём предмет: сначала из правой, потом из левой.
    public bool TryRemoveRightFirst(out InventoryItem item)
    {
        int slot = _slots[0] != null ? 0 : (_slots[1] != null ? 1 : -1);
        if (slot < 0) { item = null; return false; }

        item = _slots[slot];
        _slots[slot] = null;
        Changed?.Invoke();
        return true;
    }

    /// Кто уйдёт первым, если сейчас класть (для подсказок/превью).
    public InventoryItem PeekRightFirst() => _slots[0] != null ? _slots[0] : _slots[1];

    private Transform CreateAnchor(string anchorName, Vector3 localPos)
    {
        var go = new GameObject(anchorName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        return go.transform;
    }
}
