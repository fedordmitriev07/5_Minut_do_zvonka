using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// По клавише ставит временное хранилище на горизонтальную поверхность под курсором
/// и сразу кладёт туда предмет из активной руки.
[DisallowMultipleComponent]
public class TempStoragePlacer : MonoBehaviour
{
    [Header("Ссылки")]
    [Tooltip("Пусто = Camera на этом объекте или Camera.main")]
    [SerializeField] private Camera cam;
    [Tooltip("Пусто = HandInventory.Instance")]
    [SerializeField] private HandInventory inventory;
    [Tooltip("Префаб площадки с ItemSocket (см. инструкцию)")]
    [SerializeField] private GameObject storagePrefab;

    [Header("Клавиша")]
#if ENABLE_INPUT_SYSTEM
    [SerializeField] private Key placeKey = Key.Q;
#else
    [SerializeField] private KeyCode placeKey = KeyCode.Q;
#endif
    [Tooltip("Не ставить площадку, пока ПКМ крутит камеру")]
    [SerializeField] private bool ignoreWhileRightMouseHeld = true;

    [Header("Поиск поверхности")]
    [Tooltip("Максимальная дистанция от камеры")]
    [SerializeField] private float maxDistance = 3f;
    [Tooltip("Слои пола, столов, полок — всё, на что можно поставить")]
    [SerializeField] private LayerMask surfaceMask = ~0;
    [Tooltip("Насколько поверхность должна быть горизонтальной: 1 = идеально ровная, 0.8 ≈ до 36°")]
    [SerializeField, Range(0f, 1f)] private float minUpDot = 0.8f;
    [Tooltip("Луч из курсора. Выключите — будет из центра экрана")]
    [SerializeField] private bool useCursorRay = true;
    [SerializeField] private float surfaceOffset = 0.01f;

    [Header("Проверка места")]
    [Tooltip("Слои уже существующих хранилищ: если рядом есть — не ставим. Nothing = не проверять")]
    [SerializeField] private LayerMask occupiedMask = 0;
    [SerializeField] private float minSpacing = 0.25f;

    [Header("Площадка")]
    [SerializeField] private float destroyDelay = 0.2f;

    public event Action<ItemSocket> Placed;
    public event Action<string> Failed;

    private HandInventory Inv => inventory != null ? inventory : HandInventory.Instance;
    private bool _prefabWarned;

    private void Awake()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
    }

    private void Update()
    {
        if (!ReadInput(out bool pressed, out bool rightHeld, out Vector2 pointer)) return;
        if (!pressed) return;
        if (ignoreWhileRightMouseHeld && rightHeld) return;

        TryPlace(pointer);
    }

    /// Можно вызвать и из UI-кнопки.
    public bool TryPlace(Vector2 pointer)
    {
        var inv = Inv;
        if (inv == null) { Fail("Нет инвентаря"); return false; }

        if (inv.PeekRightFirst() == null) { Fail("В руках пусто"); return false; }

        if (storagePrefab == null)
        {
            if (!_prefabWarned)
            {
                _prefabWarned = true;
                Debug.LogWarning("[TempStoragePlacer] Не назначен Storage Prefab.", this);
            }
            Fail("Нет префаба площадки");
            return false;
        }

        if (!TryFindSurface(pointer, out Vector3 point, out Vector3 normal))
        {
            Fail("Нет горизонтальной поверхности");
            return false;
        }

        if (occupiedMask.value != 0 &&
            Physics.CheckSphere(point + Vector3.up * 0.05f, minSpacing, occupiedMask, QueryTriggerInteraction.Collide))
        {
            Fail("Место занято");
            return false;
        }

        if (!inv.TryRemoveRightFirst(out InventoryItem item)) { Fail("Не удалось взять предмет"); return false; }

        var go = Instantiate(storagePrefab, point + normal * surfaceOffset,
                             Quaternion.FromToRotation(Vector3.up, normal));

        var socket = go.GetComponentInChildren<ItemSocket>();
        if (socket == null) socket = go.AddComponent<ItemSocket>();

        socket.MakeTemporary(destroyDelay);
        socket.Place(item);

        Placed?.Invoke(socket);
        return true;
    }

    /// Ищем подходящую горизонтальную поверхность под курсором.
    public bool TryFindSurface(Vector2 pointer, out Vector3 point, out Vector3 normal)
    {
        point = Vector3.zero;
        normal = Vector3.up;

        if (cam == null) return false;

        Ray ray = cam.ScreenPointToRay(pointer);
        if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, surfaceMask, QueryTriggerInteraction.Ignore))
            return false;

        if (Vector3.Dot(hit.normal, Vector3.up) < minUpDot) return false;   // стена или крутой склон

        point = hit.point;
        normal = hit.normal;
        return true;
    }

    private void Fail(string reason) => Failed?.Invoke(reason);

    private bool ReadInput(out bool pressed, out bool rightHeld, out Vector2 pointer)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        rightHeld = mouse != null && mouse.rightButton.isPressed;
        pointer = mouse != null ? mouse.position.ReadValue()
                                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        pressed = kb != null && kb[placeKey].wasPressedThisFrame;
        return true;
#else
        rightHeld = Input.GetMouseButton(1);
        pointer = useCursorRay ? (Vector2)Input.mousePosition
                               : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        pressed = Input.GetKeyDown(placeKey);
        return true;
#endif
    }

    private void OnDrawGizmosSelected()
    {
        if (cam == null) return;
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(cam.transform.position + cam.transform.forward * maxDistance, 0.1f);
    }
}