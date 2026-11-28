using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Один луч на камеру. Что делает клик — решает само хранилище (OnClick / OnHold).
[DisallowMultipleComponent]
public class ItemPointer : MonoBehaviour
{
    [Header("Ссылки")]
    [Tooltip("Пусто = Camera на этом объекте или Camera.main")]
    [SerializeField] private Camera cam;
    [Tooltip("Пусто = HandInventory.Instance")]
    [SerializeField] private HandInventory inventory;

    [Header("Наведение")]
    [SerializeField] private LayerMask socketMask = ~0;
    [Tooltip("Дальность взаимодействия: дальше хранилище не подсвечивается и не кликается")]
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private bool ignoreUi = true;

    [Header("Управление")]
    [Tooltip("0 = один предмет за нажатие. >0 = повторять, пока кнопки зажаты (для стопки — с Shift)")]
    [SerializeField] private float takeRepeatInterval = 0f;

    public ItemContainerBase Hovered { get; private set; }

    private float _takeTimer;
    private HandInventory Inv => inventory != null ? inventory : HandInventory.Instance;

    private void Awake()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
    }

    private void Update()
    {
        if (!ReadMouse(out Vector2 pos, out bool leftPressed, out bool leftHeld,
                       out bool rightHeld, out bool shift))
        {
            SetHovered(null);
            return;
        }

        // ПКМ занята осмотром камеры — курсор заблокирован, наведение выключаем
        bool canAim = !rightHeld && !(ignoreUi && IsOverUi());
        SetHovered(canAim ? Raycast(pos) : null);

        _takeTimer += Time.deltaTime;
        if (Hovered == null) return;

        if (leftPressed)
        {
            _takeTimer = 0f;
            Hovered.OnClick(Inv, shift);
        }
        else if (leftHeld && takeRepeatInterval > 0f && _takeTimer >= takeRepeatInterval)
        {
            Hovered.OnHold(Inv, shift);
            _takeTimer = 0f;
        }
    }

    private void SetHovered(ItemContainerBase container)
    {
        if (container == Hovered) return;
        if (Hovered != null) Hovered.SetHovered(false);
        Hovered = container;
        if (Hovered != null) Hovered.SetHovered(true);
    }

    private ItemContainerBase Raycast(Vector2 screenPos)
    {
        if (cam == null) return null;

        Ray ray = cam.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, socketMask, QueryTriggerInteraction.Collide))
            return hit.collider.GetComponentInParent<ItemContainerBase>();

        return null;
    }

    private static bool IsOverUi() =>
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    private void OnDisable() => SetHovered(null);

    private static bool ReadMouse(out Vector2 pos, out bool leftPressed, out bool leftHeld,
                                  out bool rightHeld, out bool shift)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null)
        {
            pos = Vector2.zero;
            leftPressed = leftHeld = rightHeld = shift = false;
            return false;
        }
        pos = mouse.position.ReadValue();
        leftPressed = mouse.leftButton.wasPressedThisFrame;
        leftHeld = mouse.leftButton.isPressed;
        rightHeld = mouse.rightButton.isPressed;
        shift = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
        return true;
#else
        pos = Input.mousePosition;
        leftPressed = Input.GetMouseButtonDown(0);
        leftHeld = Input.GetMouseButton(0);
        rightHeld = Input.GetMouseButton(1);
        shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        return true;
#endif
    }
}