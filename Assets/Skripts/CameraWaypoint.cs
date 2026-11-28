using UnityEngine;

[DisallowMultipleComponent]
public class CameraWaypoint : MonoBehaviour
{
    [Header("Визуал маркера")]
    [Tooltip("Пусто = все Renderer в детях")]
    [SerializeField] private Renderer[] renderers;
    [Tooltip("Материал подсветки (например, с включённым Emission)")]
    [SerializeField] private Material highlightMaterial;
    [SerializeField] private float hoverScale = 1.25f;
    [SerializeField] private float highlightSpeed = 8f;

    [Header("Ориентация камеры в этой точке")]
    [Tooltip("Если выключено — камера прилетит в позицию, но сохранит свой текущий поворот")]
    [SerializeField] private bool usePointRotation = true;

    [Header("Отображение в редакторе")]
    [SerializeField] private float gizmoRadius = 0.35f;

    public Vector3 Position => transform.position;
    public Quaternion Rotation => transform.rotation;
    public bool UsePointRotation => usePointRotation;

    private Material[][] _originalMaterials;
    private Material[][] _highlightMaterials;
    private Vector3 _baseScale;
    private bool _hovered;
    private float _t;

    private void Awake()
    {
        _baseScale = transform.localScale;

        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>(true);

        _originalMaterials = new Material[renderers.Length][];
        _highlightMaterials = new Material[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;

            _originalMaterials[i] = renderers[i].sharedMaterials;

            var hi = new Material[_originalMaterials[i].Length];
            for (int j = 0; j < hi.Length; j++) hi[j] = highlightMaterial;
            _highlightMaterials[i] = hi;
        }

        if (GetComponentInChildren<Collider>() == null)
            Debug.LogWarning($"[{nameof(CameraWaypoint)}] На '{name}' нет коллайдера — навести курсор не получится.", this);
    }

    public void SetHovered(bool value)
    {
        if (_hovered == value) return;
        _hovered = value;
        ApplyMaterials(value);
    }

    private void Update()
    {
        float goal = _hovered ? 1f : 0f;
        if (Mathf.Approximately(_t, goal)) return;

        _t = Mathf.MoveTowards(_t, goal, highlightSpeed * Time.deltaTime);
        transform.localScale = _baseScale * Mathf.Lerp(1f, hoverScale, _t);
    }

    private void ApplyMaterials(bool highlight)
    {
        if (highlightMaterial == null) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            renderers[i].sharedMaterials = highlight ? _highlightMaterials[i] : _originalMaterials[i];
        }
    }

    private void OnDisable()
    {
        SetHovered(false);
        _t = 0f;
        transform.localScale = _baseScale;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, gizmoRadius);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * gizmoRadius * 2f);

#if UNITY_EDITOR
        UnityEditor.Handles.Label(transform.position + Vector3.up * gizmoRadius, name);
#endif
    }
}