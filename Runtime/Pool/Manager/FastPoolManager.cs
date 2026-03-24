using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Singleton manager that owns and coordinates all <see cref="FastObjectPool{T}"/> instances in the scene.
/// Provides a single access point for creating pools, spawning objects, returning objects,
/// and managing grouped batches of pooled UI or world objects.
/// </summary>
/// <remarks>
/// <b>Setup:</b>
/// Attach this component to a persistent GameObject in your scene (e.g. "PoolManager").
/// Access it from anywhere via <c>FastPoolManager.Instance</c>.
///
/// <b>Typical workflow:</b>
/// <code>
/// // 1. Pre-create a pool at startup (optional but recommended)
/// FastPoolManager.Instance.CreatePool(bulletPrefab, 50, poolRoot);
///
/// // 2. Spawn when needed
/// BulletController bullet = FastPoolManager.Instance.Spawn(bulletPrefab, spawnPoint, position, rotation);
///
/// // 3. Return when done
/// FastPoolManager.Instance.Return(bulletPrefab, bullet);
/// </code>
///
/// <b>Group / batch workflow (UI lists, grids, etc.):</b>
/// <code>
/// List&lt;ThumbnailPrefab&gt; items = FastPoolManager.Instance.SpawnBatch(thumbPrefab, content, "THUMBNAILS", 20);
/// // Calling SpawnBatch again with the same group name auto-returns the previous batch first.
/// </code>
/// </remarks>
public class FastPoolManager : MonoBehaviour {
    public static FastPoolManager Instance;

    private Dictionary<int, object> _pools = new Dictionary<int, object>();
    private Dictionary<string, List<(int key, Component obj)>> _activeGroups = new Dictionary<string, List<(int key, Component obj)>>();

    private void Awake() {
        Instance = this;
    }

    /// <summary>
    /// Returns a stable integer key for a given prefab based on its Unity instance ID.
    /// Used internally to look up the correct pool in <see cref="_pools"/>.
    /// </summary>
    private int GetKey<T>(T prefab) where T : Component {
        return prefab.GetInstanceID();
    }

    /// <summary>
    /// Pre-creates a pool for the given prefab with a fixed initial capacity.
    /// Call this at startup (e.g. in <c>Awake</c> or <c>Start</c>) to avoid
    /// auto-creation warnings and runtime allocation spikes during gameplay.
    /// If a pool for this prefab already exists, the call is silently ignored.
    /// </summary>
    /// <typeparam name="T">Any <see cref="Component"/> type on the prefab root.</typeparam>
    /// <param name="prefab">The prefab to pool. Must not be null.</param>
    /// <param name="size">Number of instances to pre-instantiate immediately.</param>
    /// <param name="parent">
    /// Optional Transform that inactive pooled objects are parented to.
    /// If null, objects are placed at the scene root while inactive.
    /// </param>
    /// <example>
    /// <code>
    /// // Pre-create 50 bullet instances under a dedicated pool root
    /// FastPoolManager.Instance.CreatePool(bulletPrefab, 50, poolRoot);
    ///
    /// // Pre-create 20 UI cards with no explicit parent
    /// FastPoolManager.Instance.CreatePool(cardPrefab, 20);
    /// </code>
    /// </example>
    public void CreatePool<T>(T prefab, int size, Transform parent = null) where T : Component {
        int key = GetKey(prefab);

        if (_pools.ContainsKey(key)) {
            return;
        }

        FastObjectPool<T> pool = new FastObjectPool<T>(prefab, size, parent);
        _pools[key] = pool;
    }

    /// <summary>
    /// Spawns an object from the pool at the scene root (no parent assigned).
    /// If no pool exists for this prefab, one is auto-created with a default size of 10.
    /// The spawned object is activated and its <see cref="IPoolable.OnSpawn"/> is called if implemented.
    /// </summary>
    /// <typeparam name="T">Any <see cref="Component"/> type on the prefab root.</typeparam>
    /// <param name="prefab">The prefab whose pool to draw from.</param>
    /// <returns>The activated instance, or null if the pool is exhausted and cannot expand.</returns>
    /// <example>
    /// <code>
    /// // Spawn a bullet with no parent — position/rotation set manually afterward
    /// BulletController bullet = FastPoolManager.Instance.Spawn(bulletPrefab);
    /// bullet.transform.position = muzzle.position;
    /// </code>
    /// </example>
    public T Spawn<T>(T prefab) where T : Component {
        int key = GetKey(prefab);

        if (!_pools.TryGetValue(key, out object objPool)) {
            Debug.LogWarning($"[{nameof(FastPoolManager)}] Pool not found for {prefab.name}! Creating one automatically.");
            CreatePool(prefab, 10);
            objPool = _pools[key];
        }

        return ((FastObjectPool<T>)objPool).Get();
    }

    /// <summary>
    /// Spawns an object from the pool and parents it to the given Transform.
    /// Position and rotation are preserved relative to the new parent (worldPositionStays = false).
    /// If no pool exists for this prefab, one is auto-created with a default size of 10.
    /// </summary>
    /// <typeparam name="T">Any <see cref="Component"/> type on the prefab root.</typeparam>
    /// <param name="prefab">The prefab whose pool to draw from.</param>
    /// <param name="parent">The Transform to parent the spawned object under.</param>
    /// <returns>The activated instance parented to <paramref name="parent"/>.</returns>
    /// <example>
    /// <code>
    /// // Spawn a UI card and place it inside a scroll view content transform
    /// CardView card = FastPoolManager.Instance.Spawn(cardPrefab, scrollContent);
    /// </code>
    /// </example>
    public T Spawn<T>(T prefab, Transform parent) where T : Component {
        int key = GetKey(prefab);

        if (!_pools.TryGetValue(key, out object objPool)) {
            Debug.LogWarning($"[{nameof(FastPoolManager)}] Pool not found for {prefab.name}! Creating one automatically.");
            CreatePool(prefab, 10, parent);
            objPool = _pools[key];
        }

        T obj = ((FastObjectPool<T>)objPool).Get();
        obj.transform.SetParent(parent, false);

        return obj;
    }

    /// <summary>
    /// Spawns an object from the pool, parents it, and sets its world position and rotation in one call.
    /// This is the most common overload for 3D world objects such as projectiles, enemies, or effects.
    /// If no pool exists for this prefab, one is auto-created with a default size of 10.
    /// </summary>
    /// <typeparam name="T">Any <see cref="Component"/> type on the prefab root.</typeparam>
    /// <param name="prefab">The prefab whose pool to draw from.</param>
    /// <param name="parent">The Transform to parent the spawned object under.</param>
    /// <param name="position">World-space position to place the object at.</param>
    /// <param name="rotation">World-space rotation to apply to the object.</param>
    /// <returns>The activated instance at the specified world position and rotation.</returns>
    /// <example>
    /// <code>
    /// // Spawn a bullet at the muzzle point facing the muzzle direction
    /// BulletController bullet = FastPoolManager.Instance.Spawn(
    ///     bulletPrefab,
    ///     worldRoot,
    ///     muzzle.position,
    ///     muzzle.rotation
    /// );
    /// </code>
    /// </example>
    public T Spawn<T>(T prefab, Transform parent, Vector3 position, Quaternion rotation) where T : Component {
        int key = GetKey(prefab);

        if (!_pools.TryGetValue(key, out object objPool)) {
            Debug.LogWarning($"[{nameof(FastPoolManager)}] Pool not found for {prefab.name}! Creating one automatically.");
            CreatePool(prefab, 10, parent);
            objPool = _pools[key];
        }

        T obj = ((FastObjectPool<T>)objPool).Get();
        Transform t = obj.transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(position, rotation);

        return obj;
    }

    /// <summary>
    /// Returns a previously spawned object back to its pool.
    /// The object is deactivated, optionally re-parented to the pool root,
    /// and its <see cref="IPoolable.OnDespawn"/> is called if implemented.
    /// Always pass the same prefab reference that was used to spawn the object.
    /// </summary>
    /// <typeparam name="T">Any <see cref="Component"/> type on the prefab root.</typeparam>
    /// <param name="prefab">The original prefab reference used when spawning.</param>
    /// <param name="obj">The active instance to return.</param>
    /// <example>
    /// <code>
    /// // Return a bullet to the pool when it hits something
    /// FastPoolManager.Instance.Return(bulletPrefab, this);
    /// </code>
    /// </example>
    public void Return<T>(T prefab, T obj) where T : Component {
        int key = GetKey(prefab);

        if (!_pools.TryGetValue(key, out object objPool)) {
            Debug.LogError($"[{nameof(FastPoolManager)}] Pool not found for {prefab.name}! Cannot return object.");
            return;
        }

        ((FastObjectPool<T>)objPool).Return(obj);
    }

    /// <summary>
    /// Spawns a single object from the pool, parents it, and registers it under a named group.
    /// Grouped objects can all be returned at once via <see cref="ReturnGroup"/>.
    /// Use this overload when spawning items one-by-one that still belong to a logical group
    /// (e.g. incrementally adding items to a list).
    /// If no pool exists for this prefab, one is auto-created with a default size of 10.
    /// </summary>
    /// <typeparam name="T">Any <see cref="Component"/> type on the prefab root.</typeparam>
    /// <param name="prefab">The prefab whose pool to draw from.</param>
    /// <param name="parent">The Transform to parent the spawned object under.</param>
    /// <param name="group">
    /// A unique string key identifying this group (e.g. <c>"INVENTORY_SLOTS"</c>).
    /// Use the same key across all spawns that belong together.
    /// </param>
    /// <returns>The activated instance parented to <paramref name="parent"/>.</returns>
    /// <example>
    /// <code>
    /// // Incrementally spawn items one-by-one into a group
    /// foreach (ItemData item in playerInventory) {
    ///     ItemSlot slot = FastPoolManager.Instance.Spawn(slotPrefab, inventoryPanel, "INVENTORY");
    ///     slot.Setup(item);
    /// }
    /// </code>
    /// </example>
    public T Spawn<T>(T prefab, Transform parent, string group) where T : Component {
        int key = GetKey(prefab);

        if (!_pools.TryGetValue(key, out object objPool)) {
            CreatePool(prefab, 10, parent);
            objPool = _pools[key];
        }

        T obj = ((FastObjectPool<T>)objPool).Get();
        obj.transform.SetParent(parent, false);

        if (!_activeGroups.TryGetValue(group, out List<(int, Component)> list)) {
            list = new List<(int, Component)>();
            _activeGroups[group] = list;
        }

        list.Add((key, obj));

        return obj;
    }

    /// <summary>
    /// Spawns a fixed number of objects from the pool in a single call, parents them all,
    /// registers them under a named group, and guarantees hierarchy order (0, 1, 2, … count-1).
    /// If the group already has active objects from a previous call, they are automatically
    /// returned to the pool before new ones are spawned — no manual cleanup needed.
    /// If no pool exists for this prefab, one is auto-created sized to <paramref name="count"/>.
    /// </summary>
    /// <typeparam name="T">Any <see cref="Component"/> type on the prefab root.</typeparam>
    /// <param name="prefab">The prefab whose pool to draw from.</param>
    /// <param name="parent">The Transform to parent all spawned objects under (e.g. a ScrollView content RectTransform).</param>
    /// <param name="group">
    /// A unique string key identifying this batch group (e.g. <c>"UI_THUMBNAILS"</c>).
    /// Reusing the same key on a subsequent call returns the old batch automatically.
    /// </param>
    /// <param name="count">Number of objects to spawn. Must be greater than zero.</param>
    /// <returns>
    /// An ordered <see cref="List{T}"/> of activated instances where index 0 is sibling 0
    /// in the hierarchy, index 1 is sibling 1, and so on.
    /// Returns an empty list if <paramref name="count"/> is zero or negative.
    /// </returns>
    /// <example>
    /// <code>
    /// // Initial spawn of 10 thumbnails
    /// List&lt;ThumbnailPrefab&gt; thumbs = FastPoolManager.Instance.SpawnBatch(
    ///     thumbnailPrefab, content, "UI_THUMBNAILS", 10
    /// );
    ///
    /// // Re-calling with a different count auto-returns the old 10 and spawns 100
    /// thumbs = FastPoolManager.Instance.SpawnBatch(
    ///     thumbnailPrefab, content, "UI_THUMBNAILS", 100
    /// );
    ///
    /// for (int i = 0; i &lt; thumbs.Count; i++) {
    ///     thumbs[i].Setup(dataList[i]);
    /// }
    /// </code>
    /// </example>
    public List<T> SpawnBatch<T>(
        T prefab,
        Transform parent,
        string group,
        int count
    ) where T : Component {
        if (count <= 0) {
            Debug.LogError($"[{nameof(FastPoolManager)}] SpawnBatch called with invalid count ({count}) for prefab '{prefab.name}'. Count must be greater than zero.");
            return new List<T>();
        }

        int key = GetKey(prefab);

        if (!_pools.TryGetValue(key, out object objPool)) {
            CreatePool(prefab, count, parent);
            objPool = _pools[key];
        }

        // Return all active group objects BEFORE spawning new ones
        ReturnGroup(group);

        List<T> result = new List<T>(count);

        List<(int, Component)> groupList = new List<(int, Component)>(count);
        _activeGroups[group] = groupList;

        FastObjectPool<T> pool = (FastObjectPool<T>)objPool;

        // Spawn all objects first, parenting only — no sibling index yet
        for (int i = 0; i < count; i++) {
            T obj = pool.Get();
            obj.transform.SetParent(parent, false);
            result.Add(obj);
            groupList.Add((key, obj));
        }

        // Apply sibling indices in a separate pass AFTER all objects are parented
        // This guarantees correct 0,1,2,...,n order in the hierarchy
        for (int i = 0; i < result.Count; i++) {
            result[i].transform.SetSiblingIndex(i);
        }

        return result;
    }

    /// <summary>
    /// Returns all objects belonging to the named group back to their respective pools.
    /// Each object is deactivated and its <see cref="IPoolable.OnDespawn"/> is called if implemented.
    /// The group entry is cleared after all objects are returned.
    /// This is called automatically by <see cref="SpawnBatch{T}"/> before each new batch,
    /// but can also be called manually to clean up a group at any time
    /// (e.g. when closing a screen or clearing a list).
    /// </summary>
    /// <param name="group">The group key used when the objects were spawned.</param>
    /// <example>
    /// <code>
    /// // Manually return all objects in a group on screen close
    /// FastPoolManager.Instance.ReturnGroup("UI_THUMBNAILS");
    /// </code>
    /// </example>
    private void ReturnGroup(string group) {
        if (!_activeGroups.TryGetValue(group, out List<(int key, Component obj)> list)) {
            return;
        }

        foreach ((int key, Component obj) in list) {
            if (!_pools.TryGetValue(key, out object objPool)) {
                continue;
            }

            IPool pool = objPool as IPool;
            pool?.Return(obj);
        }

        list.Clear();
    }
}
