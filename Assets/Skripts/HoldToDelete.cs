using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Удаляет объект при удержании ЛКМ: предмет сплющивается по оси Y и исчезает.
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class HoldToDelete : MonoBehaviour
{
    [Header("Удаление")]
    [Tooltip("Время полного удаления в секундах (скорость)")]
    [SerializeField, Min(0.05f)] private float deleteDuration = 1f;
    [Tooltip("Множитель высоты в конце: 0 = исчезнуть полностью")]
    [SerializeField, Range(0f, 1f)] private float targetYScale = 0f;
    [Tooltip("Отпустили раньше — плавно вернуть размер обратно")]
    [SerializeField] private bool resetOnRelease = false;

    [Header("Наведение")]
    [Tooltip("Пусто = камера на этом объекте или Camera.main")]
    [SerializeField] private Camera cam;
    [SerializeField] private float maxDistance = 100f;
    [Tooltip("Что может перекрывать объект: стены и сам объект. Включите слой объекта")]
    [SerializeField] private LayerMask occlusionMask = ~0;

    [Header("Подсветка")]
    [Tooltip("Пусто = все Renderer'ы объекта")]
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private Material highlightMaterial;

    public bool IsDeleting { get; private set; }
    public bool IsHovered { get; private set; }
    /// Прогресс удаления 0..1 (можно использовать для полоски-индикатора).
    public float Progress => _progress;

    public event System.Action Deleted;

    private Vector3 _startScale;
    private float _progress;
    private bool _destroyed;
    private bool _highlightOn;
    private Material[][] _original;
    private Material[][] _highlight;

    private void Awake()
    {
        _startScale = transform.localScale;

        if (cam == null) cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;

        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>(true);

        _original = new Material[renderers.Length][];
        _highlight = new Material[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            _original[i] = renderers[i].sharedMaterials;

            var hi = new Material[_original[i].Length];
            for (int j = 0; j < hi.Length; j++) hi[j] = highlightMaterial;
            _highlight[i] = hi;
        }
    }

    private void Update()
    {
        if (_destroyed) return;

        if (!ReadMouse(out Vector2 pos, out bool leftHeld, out bool rightHeld))
            return;

        // Пока ПКМ крутит камеру — наведение не работает.
        bool hovered = !rightHeld && IsPointerOver(pos);
        IsHovered = hovered;

        if (hovered && leftHeld)
        {
            IsDeleting = true;
            _progress += Time.deltaTime / deleteDuration;

            if (_progress >= 1f)
            {
                _progress = 1f;
                ApplyScale();
                DeleteNow();
                return;
            }
        }
        else
        {
            IsDeleting = false;
            if (resetOnRelease && _progress > 0f)
                _progress = Mathf.Max(0f, _progress - Time.deltaTime / deleteDuration);
        }

        ApplyScale();
        SetHighlight(hovered || IsDeleting);
    }

    private void ApplyScale()
    {
        float y = _startScale.y * Mathf.Lerp(1f, targetYScale, _progress);
        transform.localScale = new Vector3(_startScale.x, y, _startScale.z);
    }

    /// Удалить немедленно (можно вызвать из кода или события).
    public void DeleteNow()
    {
        if (_destroyed) return;
        _destroyed = true;
        Deleted?.Invoke();
        Destroy(gameObject);
    }

    private bool IsPointerOver(Vector2 screenPos)
    {
        if (cam == null) return false;

        Ray ray = cam.ScreenPointToRay(screenPos);
        if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, occlusionMask, QueryTriggerInteraction.Collide))
            return false;

        return hit.collider.GetComponentInParent<HoldToDelete>() == this;
    }

    private void SetHighlight(bool on)
    {
        if (_highlightOn == on || highlightMaterial == null) return;
        _highlightOn = on;

        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null)
                renderers[i].sharedMaterials = on ? _highlight[i] : _original[i];
    }

    private void OnDisable()
    {
        IsDeleting = false;
        IsHovered = false;
        SetHighlight(false);
    }

    private static bool ReadMouse(out Vector2 pos, out bool leftHeld, out bool rightHeld)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) { pos = Vector2.zero; leftHeld = false; rightHeld = false; return false; }
        pos = mouse.position.ReadValue();
        leftHeld = mouse.leftButton.isPressed;
        rightHeld = mouse.rightButton.isPressed;
        return true;
#else
        pos = Input.mousePosition;
        leftHeld = Input.GetMouseButton(0);
        rightHeld = Input.GetMouseButton(1);
        return true;
#endif
    }
}