using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class CameraWaypointNavigator : MonoBehaviour
{
    [Header("Точки")]
    [SerializeField] private CameraWaypoint[] points;
    [SerializeField] private bool autoFindPoints = true;
    [Tooltip("Точка, в которую камера телепортируется при старте. -1 = оставить как есть")]
    [SerializeField] private int startPointIndex = -1;

    [Header("Кто перемещается и чем смотрим")]
    [Tooltip("Пусто = объект со скриптом")]
    [SerializeField] private Transform cameraRoot;
    [Tooltip("Пусто = Camera на этом объекте или Camera.main")]
    [SerializeField] private Camera cam;

    [Header("Наведение")]
    [SerializeField] private LayerMask pointMask = ~0;
    [SerializeField] private float rayDistance = 500f;
    [SerializeField] private bool ignoreUiClicks = true;

    [Header("Перелёт")]
    [SerializeField] private float moveDuration = 1.2f;
    [SerializeField] private AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Довернуть камеру к ориентации точки")]
    [SerializeField] private bool alignRotation = true;
    [Tooltip("Разрешить кликнуть другую точку, не дожидаясь конца перелёта")]
    [SerializeField] private bool allowInterrupt = false;

    [Header("Скрипт вращения по ПКМ")]
    [Tooltip("Перетащите сюда компонент RightMouseLook / RightMouseLookLegacy")]
    [SerializeField] private MonoBehaviour lookScript;
    [SerializeField] private bool disableLookWhileMoving = true;

    public bool IsMoving { get; private set; }
    public CameraWaypoint CurrentPoint { get; private set; }
    public event Action<CameraWaypoint> Arrived;

    private CameraWaypoint _hovered;
    private Coroutine _moveRoutine;

    private void Awake()
    {
        if (cameraRoot == null) cameraRoot = transform;
        if (cam == null) cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;

        if (autoFindPoints && (points == null || points.Length == 0))
            points = FindObjectsByType<CameraWaypoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
    }

    private void Start()
    {
        if (startPointIndex >= 0 && points != null && startPointIndex < points.Length && points[startPointIndex] != null)
        {
            var p = points[startPointIndex];
            cameraRoot.SetPositionAndRotation(p.Position, alignRotation && p.UsePointRotation ? p.Rotation : cameraRoot.rotation);
            CurrentPoint = p;
        }
    }

    private void Update()
    {
        if (!ReadMouse(out Vector2 screenPos, out bool leftClick, out bool rightHeld)) return;

        // Пока крутим камеру по ПКМ, курсор заблокирован — наведение не работает
        bool canAim = !rightHeld && (!IsMoving || allowInterrupt) && !IsOverUi();
        CameraWaypoint hit = canAim ? RaycastPoint(screenPos) : null;

        if (hit != _hovered)
        {
            if (_hovered != null) _hovered.SetHovered(false);
            _hovered = hit;
            if (_hovered != null) _hovered.SetHovered(true);
        }

        if (leftClick && _hovered != null && (!IsMoving || allowInterrupt))
            GoTo(_hovered);
    }

    /// <summary>Публичный метод: можно вызвать из UI-кнопки или другого скрипта.</summary>
    public void GoTo(CameraWaypoint point)
    {
        if (point == null) return;
        if (IsMoving && !allowInterrupt) return;

        if (_moveRoutine != null) StopCoroutine(_moveRoutine);
        _moveRoutine = StartCoroutine(MoveRoutine(point));
    }

    public void GoTo(int index)
    {
        if (points != null && index >= 0 && index < points.Length) GoTo(points[index]);
    }

    private IEnumerator MoveRoutine(CameraWaypoint point)
    {
        IsMoving = true;
        CurrentPoint = point;

        if (_hovered != null) { _hovered.SetHovered(false); _hovered = null; }
        SetLookEnabled(false);

        Vector3 startPos = cameraRoot.position;
        Quaternion startRot = cameraRoot.rotation;
        Vector3 endPos = point.Position;
        Quaternion endRot = alignRotation && point.UsePointRotation ? point.Rotation : startRot;

        float duration = Mathf.Max(0.01f, moveDuration);
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            float k = ease.Evaluate(Mathf.Clamp01(t / duration));
            cameraRoot.position = Vector3.LerpUnclamped(startPos, endPos, k);
            cameraRoot.rotation = Quaternion.SlerpUnclamped(startRot, endRot, k);
            yield return null;
        }

        cameraRoot.SetPositionAndRotation(endPos, endRot);

        IsMoving = false;
        _moveRoutine = null;
        SetLookEnabled(true);
        Arrived?.Invoke(point);
    }

    private CameraWaypoint RaycastPoint(Vector2 screenPos)
    {
        if (cam == null) return null;

        Ray ray = cam.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance, pointMask, QueryTriggerInteraction.Collide))
            return hit.collider.GetComponentInParent<CameraWaypoint>();

        return null;
    }

    private bool IsOverUi()
    {
        return ignoreUiClicks && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void SetLookEnabled(bool enabled)
    {
        if (disableLookWhileMoving && lookScript != null)
            lookScript.enabled = enabled;
    }

    private static bool ReadMouse(out Vector2 screenPos, out bool leftClick, out bool rightHeld)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null)
        {
            screenPos = default; leftClick = false; rightHeld = false;
            return false;
        }
        screenPos = mouse.position.ReadValue();
        leftClick = mouse.leftButton.wasPressedThisFrame;
        rightHeld = mouse.rightButton.isPressed;
        return true;
#else
        screenPos = Input.mousePosition;
        leftClick = Input.GetMouseButtonDown(0);
        rightHeld = Input.GetMouseButton(1);
        return true;
#endif
    }

    private void OnDisable()
    {
        if (_hovered != null) { _hovered.SetHovered(false); _hovered = null; }
        SetLookEnabled(true);
        IsMoving = false;
        _moveRoutine = null;
    }
}