using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A generic, high-performance object pool for any Unity <see cref="Component"/> type.
/// Manages a reusable queue of pre-instantiated GameObjects to eliminate runtime
/// allocation costs from frequent spawn/destroy cycles.
/// </summary>
/// <typeparam name="T">
/// The <see cref="Component"/> type on the prefab root (e.g. <c>BulletController</c>, <c>ParticleSystem</c>).
/// </typeparam>
/// <remarks>
/// <b>How it works:</b>
/// On construction, <paramref name="initialSize"/> instances are pre-instantiated and stored
/// in an internal <see cref="Queue{T}"/>. When <see cref="Get"/> is called, an inactive instance
/// is dequeued, activated, and returned. When <see cref="Return(T)"/> is called, the instance
/// is deactivated and re-enqueued for future use.
///
/// <b>IPoolable lifecycle:</b>
/// If the prefab's root component implements <see cref="IPoolable"/>, its reference is cached
/// once at instantiation time to avoid per-frame <c>GetComponent</c> calls.
/// <see cref="IPoolable.OnSpawn"/> is called automatically on <see cref="Get"/>,
/// and <see cref="IPoolable.OnDespawn"/> is called automatically on <see cref="Return(T)"/>.
///
/// <b>Expansion:</b>
/// If the pool runs out of inactive instances and <c>canExpand</c> is <c>true</c> (default),
/// a new instance is created on demand. If <c>canExpand</c> is <c>false</c>, <see cref="Get"/>
/// returns <c>null</c> and logs a warning.
///
/// <b>Direct usage (without FastPoolManager):</b>
/// <code>
/// // Create a pool of 20 bullets under a pool root transform
/// FastObjectPool&lt;BulletController&gt; bulletPool =
///     new FastObjectPool&lt;BulletController&gt;(bulletPrefab, 20, poolRoot);
///
/// // Spawn
/// BulletController bullet = bulletPool.Get(spawnParent);
///
/// // Return when done
/// bulletPool.Return(bullet);
/// </code>
/// </remarks>
public class FastObjectPool<T>:IPool where T : Component {
    private readonly T _prefab;
    private readonly Queue<T> _poolQueue;
    private readonly Transform _defaultParent;
    private readonly bool _canExpand;

    /// <summary>
    /// Cache of <see cref="IPoolable"/> references keyed by instance.
    /// Populated once at instantiation time to avoid repeated <c>GetComponent</c> calls at runtime.
    /// </summary>
    private readonly Dictionary<T,IPoolable> _poolableCache;

    /// <summary>
    /// The number of instances currently inactive and available in the pool queue.
    /// </summary>
    public int CountInactive {
        get { return _poolQueue.Count; }
    }

    /// <summary>
    /// Initialises the pool, pre-instantiates <paramref name="initialSize"/> instances,
    /// and caches any <see cref="IPoolable"/> references found on each instance.
    /// </summary>
    /// <param name="prefab">The prefab to clone. Must not be null.</param>
    /// <param name="initialSize">Number of instances to pre-instantiate immediately (prewarm count).</param>
    /// <param name="parent">
    /// Optional Transform that all inactive instances are parented to.
    /// Keeps the hierarchy organised. If null, instances are placed at the scene root.
    /// </param>
    /// <param name="canExpand">
    /// If <c>true</c> (default), new instances are created on demand when the pool is empty.
    /// If <c>false</c>, <see cref="Get"/> returns <c>null</c> and logs a warning when exhausted.
    /// </param>
    /// <example>
    /// <code>
    /// // Expandable pool of 20 bullets under a dedicated root
    /// FastObjectPool&lt;BulletController&gt; pool =
    ///     new FastObjectPool&lt;BulletController&gt;(bulletPrefab, 20, poolRoot);
    ///
    /// // Fixed-size pool of 5 boss instances — no expansion allowed
    /// FastObjectPool&lt;BossController&gt; bossPool =
    ///     new FastObjectPool&lt;BossController&gt;(bossPrefab, 5, bossRoot, canExpand: false);
    /// </code>
    /// </example>
    public FastObjectPool(T prefab,int initialSize,Transform parent = null,bool canExpand = true) {
        _prefab = prefab;
        _defaultParent = parent;
        _canExpand = canExpand;

        _poolQueue = new Queue<T>(initialSize);
        _poolableCache = new Dictionary<T,IPoolable>(initialSize);

        Prewarm(initialSize);
    }

    /// <summary>
    /// Synchronously instantiates <paramref name="count"/> additional instances and adds them
    /// to the pool queue. All instances are created in the same frame, which may cause a
    /// brief hitch for large counts. Use <see cref="PrewarmAsync"/> to spread the cost
    /// across multiple frames.
    /// </summary>
    /// <param name="count">Number of additional instances to create.</param>
    /// <example>
    /// <code>
    /// // Add 10 more instances to an existing pool before a wave starts
    /// bulletPool.Prewarm(10);
    /// </code>
    /// </example>
    public void Prewarm(int count) {
        for (int i = 0;i < count;i++) {
            CreateAndEnqueue();
        }
    }

    /// <summary>
    /// Coroutine that instantiates instances in batches spread across multiple frames,
    /// avoiding the frame spike caused by <see cref="Prewarm"/> for large counts.
    /// Yields once after each batch so the engine can process other work in between.
    /// </summary>
    /// <param name="totalCount">Total number of instances to create.</param>
    /// <param name="batchSize">Number of instances to create per frame before yielding.</param>
    /// <returns>An <see cref="IEnumerator"/> to be started as a coroutine.</returns>
    /// <example>
    /// <code>
    /// // Create 200 instances over multiple frames, 20 per frame
    /// StartCoroutine(bulletPool.PrewarmAsync(200, 20));
    /// </code>
    /// </example>
    public IEnumerator PrewarmAsync(int totalCount,int batchSize) {
        int created = 0;

        while (created < totalCount) {
            int batch = Mathf.Min(batchSize,totalCount - created);

            for (int i = 0;i < batch;i++) {
                CreateAndEnqueue();
            }

            created += batch;
            yield return null;
        }
    }

    /// <summary>
    /// Instantiates one instance, deactivates it, caches its <see cref="IPoolable"/> reference
    /// if present, and enqueues it into the pool. Used by <see cref="Prewarm"/> and
    /// <see cref="PrewarmAsync"/> to build up pool capacity.
    /// </summary>
    private void CreateAndEnqueue() {
        T obj = Object.Instantiate(_prefab,_defaultParent);
        obj.gameObject.SetActive(false);

        if (obj.TryGetComponent<IPoolable>(out IPoolable poolable)) {
            _poolableCache[obj] = poolable;
        }

        _poolQueue.Enqueue(obj);
    }

    /// <summary>
    /// Instantiates one instance without enqueuing it into the pool.
    /// Used exclusively by <see cref="Get"/> when the pool is empty and <c>_canExpand</c>
    /// is <c>true</c>, avoiding an unnecessary enqueue/dequeue round-trip.
    /// </summary>
    private T CreateExpanded() {
        T obj = Object.Instantiate(_prefab,_defaultParent);
        obj.gameObject.SetActive(false);

        if (obj.TryGetComponent<IPoolable>(out IPoolable poolable)) {
            _poolableCache[obj] = poolable;
        }

        return obj;
    }

    /// <summary>
    /// Retrieves an inactive instance from the pool, activates it, and calls
    /// <see cref="IPoolable.OnSpawn"/> if the instance implements <see cref="IPoolable"/>.
    /// If the pool is empty and <c>canExpand</c> is <c>true</c>, a new instance is created.
    /// If the pool is empty and <c>canExpand</c> is <c>false</c>, returns <c>null</c>.
    /// </summary>
    /// <param name="parent">
    /// Optional Transform to parent the instance under before activation.
    /// If null, the instance keeps its current parent.
    /// </param>
    /// <returns>
    /// An activated instance of type <typeparamref name="T"/>,
    /// or <c>null</c> if the pool is exhausted and cannot expand.
    /// </returns>
    /// <example>
    /// <code>
    /// // Get an instance with no reparenting
    /// BulletController bullet = bulletPool.Get();
    ///
    /// // Get an instance and place it under a specific parent
    /// BulletController bullet = bulletPool.Get(muzzleTransform);
    /// </code>
    /// </example>
    public T Get(Transform parent = null) {
        T obj;

        if (_poolQueue.Count == 0) {
            if (!_canExpand) {
                Debug.LogWarning($"[{nameof(FastObjectPool<T>)}] Pool exhausted: {_prefab.name}");
                return null;
            }

            // Expand: create directly, skip enqueue/dequeue round-trip
            obj = CreateExpanded();
        } else {
            obj = _poolQueue.Dequeue();
        }

        if (parent != null) {
            obj.transform.SetParent(parent,false);
        }

        obj.gameObject.SetActive(true);

        if (_poolableCache.TryGetValue(obj,out IPoolable poolable)) {
            poolable.OnSpawn();
        }

        return obj;
    }

    /// <summary>
    /// Returns a typed instance back to the pool.
    /// Deactivates the object, optionally re-parents it to <c>_defaultParent</c>
    /// to keep the hierarchy clean, and calls <see cref="IPoolable.OnDespawn"/>
    /// if the instance implements <see cref="IPoolable"/>.
    /// </summary>
    /// <param name="obj">The active instance to return. Logs an error if null.</param>
    /// <example>
    /// <code>
    /// // Return a bullet when it hits a target
    /// bulletPool.Return(this);
    /// </code>
    /// </example>
    public void Return(T obj) {
        if (obj == null) {
            Debug.LogError($"[{nameof(FastObjectPool<T>)}] Attempted to return a null object to pool.");
            return;
        }

        obj.gameObject.SetActive(false);

        if (_defaultParent != null) {
            obj.transform.SetParent(_defaultParent,false);
        }

        if (_poolableCache.TryGetValue(obj,out IPoolable poolable)) {
            poolable.OnDespawn();
        }

        _poolQueue.Enqueue(obj);
    }

    /// <summary>
    /// Non-generic <see cref="IPool"/> implementation used by <c>FastPoolManager</c>
    /// to return objects without knowing their concrete type at compile time.
    /// Casts <paramref name="obj"/> to <typeparamref name="T"/> and delegates to <see cref="Return(T)"/>.
    /// </summary>
    /// <param name="obj">The component instance to return. Must be castable to <typeparamref name="T"/>.</param>
    public void Return(Component obj) {
        Return((T)obj);
    }
}
