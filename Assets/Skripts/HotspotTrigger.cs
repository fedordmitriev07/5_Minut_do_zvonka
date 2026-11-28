using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Кликабельный объект: наведение подсвечивает его, ЛКМ отправляет камеру к горячей точке.
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class HotspotTrigger : MonoBehaviour
{
    [Header("Куда перемещать камеру")]
    [Tooltip("Горячая точка (контрольная точка камеры) — цель перелёта")]
    [SerializeField] private CameraWaypoint targetWaypoint;

    [Header("Навигатор")]
    [Tooltip("Пусто = найти в сцене автоматически")]
    [SerializeField] private CameraWaypointNavigator navigator;

    [Header("Наведение")]
    [Tooltip("Пусто = камера на этом объекте или Camera.main")]
    [SerializeField] private Camera cam;
    [SerializeField] private float maxDistance = 100f;
    [Tooltip("Что может перекрывать объект: стены и сам объект. Включите слой объекта")]
    [SerializeField] private LayerMask occlusionMask = ~0;
    [SerializeField] private bool ignoreUi = true;

    [Header("Подсветка")]
    [Tooltip("Пусто = все Renderer'ы объекта")]
    [SerializeField] private Renderer[] renderers;
    [SerializeField] private Material highlightMaterial;
    [Tooltip("Держать подсветку, пока камера летит к точке")]
    [SerializeField] private bool keepHighlightedWhileMoving = true;

    public bool IsHovered { get; private set; }
    public CameraWaypoint TargetWaypoint => targetWaypoint;

    private Material[][] _original;
    private Material[][] _highlight;

    private CameraWaypointNavigator Nav
    {
        get
        {
            if (navigator == null) navigator = FindFirstObjectByType<CameraWaypointNavigator>();
            return navigator;
        }
    }

    private void Awake()
    {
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
        var nav = Nav;

        // Пока летим именно к этой точке — держим подсветку и не слушаем клики.
        if (keepHighlightedWhileMoving && nav != null && nav.IsMoving && nav.CurrentPoint == targetWaypoint)
        {
            SetHighlight(true);
            return;
        }

        if (!ReadMouse(out Vector2 pos, out bool click, out bool rightHeld))
        {
            SetHovered(false);
            return;
        }

        bool canAim = !rightHeld && !(ignoreUi && IsOverUi());
        bool hovered = canAim && IsPointerOver(pos);

        SetHovered(hovered);

        if (hovered && click && nav != null && targetWaypoint != null && !nav.IsMoving)
            nav.GoTo(targetWaypoint);
    }

    private bool IsPointerOver(Vector2 screenPos)
    {
        if (cam == null) return false;

        Ray ray = cam.ScreenPointToRay(screenPos);
        if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, occlusionMask, QueryTriggerInteraction.Collide))
            return false;

        return hit.collider.GetComponentInParent<HotspotTrigger>() == this;
    }

    private void SetHovered(bool value)
    {
        if (IsHovered == value) return;
        IsHovered = value;
        SetHighlight(value);
    }

    private void SetHighlight(bool on)
    {
        if (highlightMaterial == null) return;

        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null)
                renderers[i].sharedMaterials = on ? _highlight[i] : _original[i];
    }

    private static bool IsOverUi() =>
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    private void OnDisable() => SetHovered(false);

    private static bool ReadMouse(out Vector2 pos, out bool click, out bool rightHeld)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) { pos = Vector2.zero; click = false; rightHeld = false; return false; }
        pos = mouse.position.ReadValue();
        click = mouse.leftButton.wasPressedThisFrame;
        rightHeld = mouse.rightButton.isPressed;
        return true;
#else
        pos = Input.mousePosition;
        click = Input.GetMouseButtonDown(0);
        rightHeld = Input.GetMouseButton(1);
        return true;
#endif
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, 0.15f);

        if (targetWaypoint != null)
        {
            Gizmos.DrawLine(transform.position, targetWaypoint.transform.position);
            Gizmos.DrawWireSphere(targetWaypoint.transform.position, 0.2f);
        }
    }
}