using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Осмотр камеры при зажатой ПКМ: только горизонталь и вертикаль, без крена.
/// Работает и со старым, и с новым Input System.
[DisallowMultipleComponent]
public class RightMouseLook : MonoBehaviour
{
    [Header("Что вращать (пусто = объект со скриптом)")]
    [SerializeField] private Transform target;

    [Header("Чувствительность")]
    [Tooltip("Новый Input System: градусы на пиксель движения мыши")]
    [SerializeField] private float degreesPerPixel = 0.15f;
    [Tooltip("Старый Input Manager: градусы на единицу Mouse X/Y")]
    [SerializeField] private float legacySensitivity = 3f;
    [SerializeField] private bool invertX;
    [SerializeField] private bool invertY;

    [Header("Вертикаль")]
    [Tooltip("Ограничить наклон вверх/вниз")]
    [SerializeField] private bool clampPitch = true;
    [SerializeField] private float minPitch = -85f;
    [SerializeField] private float maxPitch = 85f;

    [Header("Курсор")]
    [SerializeField] private bool lockCursorWhileHeld = true;

    [Header("Прочее")]
    [SerializeField] private bool disableWhileShift = false;
    [Tooltip("Писать в консоль, что скрипт видит и делает")]
    [SerializeField] private bool debugLog = false;

    private float _yaw, _pitch;
    private bool _rotating, _skipFrame, _backendLogged, _overrideWarned;
    private Quaternion _applied = Quaternion.identity;

    private void Reset() => target = transform;

    private void Awake()
    {
        if (target == null) target = transform;
        SyncFromTransform();
    }

    /// Перечитать углы из текущего поворота камеры.
    public void SyncFromTransform()
    {
        if (target == null) return;
        Vector3 e = target.eulerAngles;
        _pitch = Normalize(e.x);
        _yaw = e.y;
    }

    private void Update()
    {
        if (target == null)
        {
            if (debugLog) Debug.LogWarning("[RightMouseLook] Не задан Target.", this);
            return;
        }

        if (!ReadInput(out Vector2 delta, out bool held, out bool shift, out bool pixelUnits))
        {
            if (debugLog) Debug.LogWarning("[RightMouseLook] Мышь не найдена ни в одной системе ввода.", this);
            return;
        }

        if (disableWhileShift && shift) held = false;

        if (held != _rotating)
        {
            _rotating = held;
            _skipFrame = true;
            SetCursorState(held);
            if (held) SyncFromTransform();

            if (debugLog) Debug.Log($"[RightMouseLook] ПКМ {(held ? "зажата" : "отпущена")}, target = {target.name}", this);
        }

        if (!_rotating) return;

        if (_skipFrame) { _skipFrame = false; return; }

        float scale = pixelUnits ? degreesPerPixel : legacySensitivity;

        _yaw += delta.x * scale * (invertX ? -1f : 1f);
        _pitch -= delta.y * scale * (invertY ? -1f : 1f);

        _yaw = Normalize(_yaw);
        _pitch = clampPitch ? Mathf.Clamp(_pitch, minPitch, maxPitch) : Normalize(_pitch);

        // третий угол всегда 0 — крена нет, горизонт ровный
        _applied = Quaternion.Euler(_pitch, _yaw, 0f);
        target.rotation = _applied;

        if (debugLog && Time.frameCount % 30 == 0)
            Debug.Log($"[RightMouseLook] delta={delta} scale={scale} yaw={_yaw:F1} pitch={_pitch:F1}", this);
    }

    /// Проверка: не перезаписывает ли поворот другой скрипт.
    private void LateUpdate()
    {
        if (!debugLog || !_rotating || _overrideWarned || target == null) return;

        if (Quaternion.Angle(target.rotation, _applied) > 0.05f)
        {
            _overrideWarned = true;
            Debug.LogWarning($"[RightMouseLook] Поворот '{target.name}' перезаписывает другой компонент " +
                             "(Cinemachine, следование за целью, перелёт между точками).", this);
        }
    }

    private bool ReadInput(out Vector2 delta, out bool rightHeld, out bool shift, out bool pixelUnits)
    {
        delta = Vector2.zero; rightHeld = false; shift = false; pixelUnits = false;

#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse != null)
        {
            var kb = Keyboard.current;
            delta = mouse.delta.ReadValue();
            rightHeld = mouse.rightButton.isPressed;
            shift = kb != null && kb.shiftKey.isPressed;

            pixelUnits = true;
            LogBackend("Input System (Mouse.current)");
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        rightHeld = Input.GetMouseButton(1);
        shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        pixelUnits = false;
        LogBackend("Input Manager (Input.GetAxisRaw)");
        return true;
#else
        return false;
#endif
    }

    private void LogBackend(string name)
    {
        if (!debugLog || _backendLogged) return;
        _backendLogged = true;
        Debug.Log($"[RightMouseLook] Система ввода: {name}", this);
    }

    private static float Normalize(float angle) => Mathf.Repeat(angle + 180f, 360f) - 180f;

    private void SetCursorState(bool held)
    {
        if (held && lockCursorWhileHeld)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnDisable()
    {
        _rotating = false;
        SetCursorState(false);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) return;
        _rotating = false;
        SetCursorState(false);
    }
}