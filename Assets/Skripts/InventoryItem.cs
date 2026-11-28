using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class InventoryItem : MonoBehaviour
{
    [Header("Идентификация")]
    [SerializeField] private string displayName;
    [Tooltip("Тип для хранилищ. Пусто = подходит любому")]
    [SerializeField] private string typeId;

    [Header("Поза в руке")]
    [SerializeField] private Vector3 holdLocalOffset;
    [SerializeField] private Vector3 holdLocalEuler;
    [SerializeField] private float heldScaleMultiplier = 1f;

    [Header("Посадка в одиночное хранилище")]
    [Tooltip("Расстояние от центра предмета до его НИЗА. 0 = измерить автоматически")]
    [SerializeField] private float bottomOffsetOverride;
    [Tooltip("Расстояние от центра предмета до его ВЕРХА. 0 = измерить автоматически")]
    [SerializeField] private float topOffsetOverride;

    [Header("Перенос")]
    [SerializeField] private float transferDuration = 0.18f;
    [Tooltip("Сохранять мировой размер предмета, компенсируя масштаб постамента")]
    [SerializeField] private bool preserveWorldScale = true;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public string TypeId => typeId;
    public bool IsHeld { get; private set; }
    public bool IsHidden { get; private set; }

    public Vector3 BaseScale => _baseScale;
    public Vector3 BaseWorldScale => _baseWorldScale;

    /// Расстояние от центра предмета до его низа (в локальных единицах, без масштаба).
    public float BottomOffset => bottomOffsetOverride > 0f ? bottomOffsetOverride : _bottomOffset;
    /// Расстояние от центра предмета до его верха (в локальных единицах, без масштаба).
    public float TopOffset => topOffsetOverride > 0f ? topOffsetOverride : _topOffset;

    public ItemContainerBase CurrentContainer { get; set; }

    private Vector3 _baseScale;
    private Vector3 _baseWorldScale;
    private float _bottomOffset;
    private float _topOffset;
    private Collider[] _colliders;
    private Renderer[] _renderers;
    private Rigidbody _rb;
    private bool _defaultKinematic;
    private Coroutine _move;

    private void Awake()
    {
        _baseScale = transform.localScale;
        _baseWorldScale = transform.lossyScale;
        _colliders = GetComponentsInChildren<Collider>(true);
        _renderers = GetComponentsInChildren<Renderer>(true);
        _rb = GetComponent<Rigidbody>();
        if (_rb != null) _defaultKinematic = _rb.isKinematic;

        MeasureOffsets();
    }

    public void AttachToHand(Transform anchor)
    {
        DetachFromContainer();

        IsHeld = true;
        IsHidden = false;
        SetRenderersVisible(true);
        SetPhysicsActive(false);

        StartMove(anchor, holdLocalOffset, Quaternion.Euler(holdLocalEuler),
                  TargetLocalScale(anchor, heldScaleMultiplier), false, false);
    }

    public void AttachToSocket(Transform anchor, Vector3 localOffset)
    {
        IsHeld = false;
        IsHidden = false;
        SetRenderersVisible(true);

        StartMove(anchor, localOffset, Quaternion.identity,
                  TargetLocalScale(anchor, 1f), true, false);
    }

    public void AttachToStorage(Transform anchor, float scaleMultiplier, bool instant = false)
    {
        IsHeld = false;

        if (instant)
        {
            if (_move != null) { StopCoroutine(_move); _move = null; }
            if (anchor != null)
            {
                transform.SetParent(anchor, false);
                transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                transform.localScale = TargetLocalScale(anchor, scaleMultiplier);
            }
            SetHidden(true);
            return;
        }

        StartMove(anchor, Vector3.zero, Quaternion.identity,
                  TargetLocalScale(anchor, scaleMultiplier), false, true);
    }

    public void SetHidden(bool hidden)
    {
        IsHidden = hidden;
        SetRenderersVisible(!hidden);
        SetPhysicsActive(!hidden);
    }

    private Vector3 TargetLocalScale(Transform anchor, float multiplier)
    {
        if (!preserveWorldScale || anchor == null) return _baseScale * multiplier;

        Vector3 parent = anchor.lossyScale;
        Vector3 world = _baseWorldScale * multiplier;

        return new Vector3(SafeDiv(world.x, parent.x),
                           SafeDiv(world.y, parent.y),
                           SafeDiv(world.z, parent.z));
    }

    private static float SafeDiv(float value, float divider) =>
        Mathf.Abs(divider) < 0.000001f ? value : value / divider;

    private void DetachFromContainer()
    {
        var container = CurrentContainer;
        CurrentContainer = null;
        if (container != null) container.RemoveItem(this);
    }

    private void StartMove(Transform anchor, Vector3 localPos, Quaternion localRot,
                           Vector3 localScale, bool physicsAtEnd, bool hideAtEnd)
    {
        if (anchor == null)
        {
            Debug.LogWarning($"[{nameof(InventoryItem)}] Не задана точка для '{name}'.", this);
            return;
        }

        if (_move != null) StopCoroutine(_move);

        transform.SetParent(anchor, true);
        SetPhysicsActive(false);

        _move = StartCoroutine(MoveRoutine(localPos, localRot, localScale, physicsAtEnd, hideAtEnd));
    }

    private IEnumerator MoveRoutine(Vector3 pos, Quaternion rot, Vector3 scale,
                                    bool physicsAtEnd, bool hideAtEnd)
    {
        Vector3 p0 = transform.localPosition;
        Quaternion r0 = transform.localRotation;
        Vector3 s0 = transform.localScale;

        float duration = Mathf.Max(0.0001f, transferDuration);
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            transform.localPosition = Vector3.LerpUnclamped(p0, pos, k);
            transform.localRotation = Quaternion.SlerpUnclamped(r0, rot, k);
            transform.localScale = Vector3.LerpUnclamped(s0, scale, k);
            yield return null;
        }

        transform.SetLocalPositionAndRotation(pos, rot);
        transform.localScale = scale;

        if (hideAtEnd) SetHidden(true);
        else SetPhysicsActive(physicsAtEnd);

        _move = null;
    }

    /// Низ и верх предмета относительно его центра (в локальных единицах, без масштаба).
    private void MeasureOffsets()
    {
        float minY = float.MaxValue;
        float maxY = float.MinValue;

        foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null || mf.sharedMesh == null) continue;

            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);

                Vector3 world = mf.transform.TransformPoint(corner);
                Vector3 local = transform.InverseTransformPoint(world);

                if (local.y < minY) minY = local.y;
                if (local.y > maxY) maxY = local.y;
            }
        }

        _bottomOffset = minY == float.MaxValue ? 0f : Mathf.Max(0f, -minY);
        _topOffset = maxY == float.MinValue ? 0f : Mathf.Max(0f, maxY);
    }

    private void SetRenderersVisible(bool visible)
    {
        for (int i = 0; i < _renderers.Length; i++)
            if (_renderers[i] != null) _renderers[i].enabled = visible;
    }

    private void SetPhysicsActive(bool active)
    {
        for (int i = 0; i < _colliders.Length; i++)
            if (_colliders[i] != null) _colliders[i].enabled = active;

        if (_rb != null) _rb.isKinematic = active ? _defaultKinematic : true;
    }
}