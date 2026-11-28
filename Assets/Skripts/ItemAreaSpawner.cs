using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Расставляет существующие предметы группы по области на временных хранилищах.
/// Предметы не дублируются: они переносятся, а после изъятия площадка исчезает.
[DisallowMultipleComponent]
public class ItemAreaSpawner : MonoBehaviour
{
    [Header("Группа предметов (уже на сцене)")]
    [SerializeField] private List<InventoryItem> items = new List<InventoryItem>();
    [Tooltip("Пропускать предметы, которые лежат в других хранилищах")]
    [SerializeField] private bool skipBusyItems = true;

    [Header("Область: X,Z → X2,Z2 на высоте Y")]
    [SerializeField] private Vector2 cornerA = new Vector2(-2f, -2f);
    [SerializeField] private Vector2 cornerB = new Vector2(2f, 2f);
    [SerializeField] private float heightY = 0f;
    [Tooltip("Выключите, чтобы координаты считались от позиции этого объекта")]
    [SerializeField] private bool worldSpace = true;

    [Header("Площадки")]
    [Tooltip("Префаб с ItemSocket и включённым Destroy When Emptied")]
    [SerializeField] private GameObject storagePrefab;
    [Tooltip("Радиус площадки: 0.2 для Cube масштаба 0.35")]
    [SerializeField] private float platformRadius = 0.2f;
    [SerializeField] private float destroyDelay = 0.2f;

    [Header("Расстановка")]
    [Tooltip("Дополнительный зазор между габаритами, метры")]
    [SerializeField] private float minGap = 0.03f;
    [SerializeField] private int maxAttempts = 80;
    [Tooltip("Сколько предметов разместить. 0 = все из списка")]
    [SerializeField] private int spawnCount = 0;
    [Tooltip("0 = каждый раз новый расклад")]
    [SerializeField] private int seed = 0;
    [Tooltip("Слои препятствий: если точка пересекается с ними — пропускаем. Nothing = не проверять")]
    [SerializeField] private LayerMask blockedMask = 0;

    [Header("Приземление на пол")]
    [SerializeField] private bool snapToGround = false;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float snapHeight = 2f;
    [SerializeField, Range(0f, 1f)] private float minUpDot = 0.8f;

    [Header("Парковка неиспользованных")]
    [Tooltip("Куда возвращать предмет, если он не размещён. Пусто = исходное место на сцене")]
    [SerializeField] private Transform parkedParent;
    [SerializeField] private bool hideWhenParked = true;

    [Header("Запуск")]
    [SerializeField] private bool spawnOnStart = true;
#if ENABLE_INPUT_SYSTEM
    [Tooltip("Клавиша повторной расстановки. None = не использовать")]
    [SerializeField] private Key respawnKey = Key.None;
#else
    [SerializeField] private KeyCode respawnKey = KeyCode.None;
#endif

    public event Action<int> Spawned;
    public event Action<string> Failed;

    private struct Pose
    {
        public Transform Parent;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;
    }

    private readonly Dictionary<InventoryItem, Pose> _home = new Dictionary<InventoryItem, Pose>();
    private readonly List<ItemSocket> _spawned = new List<ItemSocket>();
    private readonly List<Vector2> _centers = new List<Vector2>();
    private readonly List<float> _radii = new List<float>();
    private bool _prefabWarned;

    private void Awake()
    {
        foreach (var item in items)
        {
            if (item == null || _home.ContainsKey(item)) continue;
            _home[item] = new Pose
            {
                Parent = item.transform.parent,
                Position = item.transform.position,
                Rotation = item.transform.rotation,
                Scale = item.transform.localScale
            };
        }
    }

    private void Start()
    {
        if (spawnOnStart) Spawn();
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (respawnKey != Key.None && kb != null && kb[respawnKey].wasPressedThisFrame) Spawn();
#else
        if (respawnKey != KeyCode.None && Input.GetKeyDown(respawnKey)) Spawn();
#endif
    }

    // ---------- Публичное API ----------

    [ContextMenu("Расставить")]
    public int Spawn()
    {
        Clear();

        if (storagePrefab == null)
        {
            if (!_prefabWarned)
            {
                _prefabWarned = true;
                Debug.LogWarning("[ItemAreaSpawner] Не назначен Storage Prefab.", this);
            }
            Failed?.Invoke("Нет префаба площадки");
            return 0;
        }

        var candidates = new List<InventoryItem>();
        foreach (var item in items)
        {
            if (item == null || item.IsHeld) continue;                       // в руках не трогаем
            if (skipBusyItems && item.CurrentContainer != null) continue;    // лежит в другом хранилище
            candidates.Add(item);
        }

        var rnd = seed == 0 ? new System.Random(Environment.TickCount) : new System.Random(seed);
        Shuffle(candidates, rnd);

        if (spawnCount > 0 && candidates.Count > spawnCount)
            candidates.RemoveRange(spawnCount, candidates.Count - spawnCount);

        int placed = 0;

        foreach (var item in candidates)
        {
            float radius = Mathf.Max(platformRadius, FootprintRadius(item));

            if (!TryFindSpot(radius, rnd, out Vector3 pos))
            {
                Failed?.Invoke($"Нет свободного места для {item.DisplayName}");
                Park(item);
                continue;
            }

            var go = Instantiate(storagePrefab, pos, Quaternion.identity);
            var socket = go.GetComponentInChildren<ItemSocket>();
            if (socket == null) socket = go.AddComponent<ItemSocket>();

            socket.MakeTemporary(destroyDelay);
            item.SetHidden(false);
            socket.Place(item);

            _spawned.Add(socket);
            _centers.Add(new Vector2(pos.x, pos.z));
            _radii.Add(radius);
            placed++;
        }

        Spawned?.Invoke(placed);
        return placed;
    }

    /// Убрать все созданные площадки, предметы вернуть на исходные места.
    [ContextMenu("Убрать")]
    public void Clear()
    {
        for (int i = 0; i < _spawned.Count; i++)
        {
            var socket = _spawned[i];
            if (socket == null) continue;

            if (socket.CurrentItem != null) Park(socket.CurrentItem);   // сначала снимаем предмет
            Destroy(socket.gameObject);                                  // потом удаляем площадку
        }

        _spawned.Clear();
        _centers.Clear();
        _radii.Clear();
    }

    // ---------- Размещение ----------

    private bool TryFindSpot(float radius, System.Random rnd, out Vector3 result)
    {
        result = Vector3.zero;

        Vector3 a = ToWorld(cornerA);
        Vector3 b = ToWorld(cornerB);

        float minX = Mathf.Min(a.x, b.x) + radius;
        float maxX = Mathf.Max(a.x, b.x) - radius;
        float minZ = Mathf.Min(a.z, b.z) + radius;
        float maxZ = Mathf.Max(a.z, b.z) - radius;

        if (maxX < minX || maxZ < minZ) return false;   // область меньше габарита предмета

        for (int attempt = 0; attempt < Mathf.Max(1, maxAttempts); attempt++)
        {
            float x = Mathf.Lerp(minX, maxX, (float)rnd.NextDouble());
            float z = Mathf.Lerp(minZ, maxZ, (float)rnd.NextDouble());
            var point = new Vector2(x, z);

            bool free = true;
            for (int i = 0; i < _centers.Count; i++)
            {
                float need = radius + _radii[i] + minGap;
                if ((_centers[i] - point).sqrMagnitude < need * need) { free = false; break; }
            }
            if (!free) continue;

            float y = ToWorld(Vector2.zero).y;

            if (snapToGround)
            {
                var from = new Vector3(x, y + snapHeight, z);
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit,
                                     snapHeight * 2f, groundMask, QueryTriggerInteraction.Ignore)) continue;
                if (Vector3.Dot(hit.normal, Vector3.up) < minUpDot) continue;
                y = hit.point.y;
            }

            var candidate = new Vector3(x, y, z);

            if (blockedMask.value != 0 &&
                Physics.CheckSphere(candidate + Vector3.up * radius * 0.5f, radius * 0.5f,
                                    blockedMask, QueryTriggerInteraction.Ignore)) continue;

            result = candidate + Vector3.up * 0.005f;
            return true;
        }

        return false;
    }

    /// Радиус габарита предмета в плане XZ (по мешам, работает и у спрятанных предметов).
    private static float FootprintRadius(InventoryItem item)
    {
        float r = 0f;

        foreach (var mf in item.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null || mf.sharedMesh == null) continue;
            Vector3 size = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
            r = Mathf.Max(r, 0.5f * Mathf.Max(size.x, size.z));
        }

        if (r <= 0.0001f)
        {
            foreach (var rend in item.GetComponentsInChildren<Renderer>(true))
            {
                if (rend == null) continue;
                Vector3 s = rend.bounds.size;
                r = Mathf.Max(r, 0.5f * Mathf.Max(s.x, s.z));
            }
        }

        return r;
    }

    private void Park(InventoryItem item)
    {
        if (item == null) return;

        var container = item.CurrentContainer;
        if (container != null) container.RemoveItem(item);

        if (_home.TryGetValue(item, out Pose pose) && pose.Parent != null)
        {
            item.transform.SetParent(pose.Parent, true);
            item.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            item.transform.localScale = pose.Scale;
        }
        else if (parkedParent != null)
        {
            item.transform.SetParent(parkedParent, true);
        }

        item.SetHidden(hideWhenParked);
    }

    private Vector3 ToWorld(Vector2 xz)
    {
        var local = new Vector3(xz.x, heightY, xz.y);
        return worldSpace ? local : transform.position + local;
    }

    private static void Shuffle<T>(IList<T> list, System.Random rnd)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 a = ToWorld(cornerA);
        Vector3 b = ToWorld(cornerB);
        float y = ToWorld(Vector2.zero).y;

        var min = new Vector3(Mathf.Min(a.x, b.x), y, Mathf.Min(a.z, b.z));
        var max = new Vector3(Mathf.Max(a.x, b.x), y, Mathf.Max(a.z, b.z));

        Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.9f);
        Gizmos.DrawWireCube((min + max) * 0.5f, new Vector3(max.x - min.x, 0.01f, max.z - min.z));

        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
        for (int i = 0; i < _centers.Count; i++)
            Gizmos.DrawWireSphere(new Vector3(_centers[i].x, y, _centers[i].y), _radii[i]);
    }
}