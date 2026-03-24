using UnityEngine;

/// <summary>
/// Lifecycle contract for any pooled object that needs to react
/// when it is retrieved from or returned to a <see cref="FastObjectPool{T}"/>.
/// Implement this interface on the root <see cref="UnityEngine.Component"/> of a pooled prefab
/// to receive spawn and despawn callbacks without polling or coroutines.
/// </summary>
/// <remarks>
/// <b>When to implement:</b>
/// Implement <see cref="IPoolable"/> whenever a pooled object needs to reset its state,
/// play an effect, register listeners, or perform any setup/teardown tied to its
/// active lifetime rather than its instantiation lifetime.
///
/// <b>Execution order:</b>
/// <list type="number">
///   <item><see cref="OnSpawn"/> is called immediately after the object is activated by <c>FastObjectPool.Get</c>.</item>
///   <item><see cref="OnDespawn"/> is called immediately before the object is deactivated by <c>FastObjectPool.Return</c>.</item>
/// </list>
///
/// <b>Usage example:</b>
/// <code>
/// public class BulletController : MonoBehaviour, IPoolable {
///     private Rigidbody _rb;
///
///     private void Awake() {
///         _rb = GetComponent&lt;Rigidbody&gt;();
///     }
///
///     public void OnSpawn() {
///         // Reset velocity so the bullet doesn't carry over momentum from a previous use
///         _rb.linearVelocity = Vector3.zero;
///     }
///
///     public void OnDespawn() {
///         // Stop any in-flight effects or timers before the object goes inactive
///         _rb.linearVelocity = Vector3.zero;
///     }
/// }
/// </code>
/// </remarks>
public interface IPoolable {
    /// <summary>
    /// Called by <c>FastObjectPool.Get</c> immediately after the object is activated.
    /// Use this to reset state, start effects, or register event listeners
    /// that should only be active while the object is in use.
    /// </summary>
    void OnSpawn();

    /// <summary>
    /// Called by <c>FastObjectPool.Return</c> immediately before the object is deactivated.
    /// Use this to clean up state, stop effects, or unregister event listeners
    /// before the object goes back into the pool.
    /// </summary>
    void OnDespawn();
}

/// <summary>
/// Non-generic return contract used by <c>FastPoolManager</c> to return pooled objects
/// without needing to know their concrete type at compile time.
/// Implemented by <c>FastObjectPool&lt;T&gt;</c> to allow the manager to store all pools
/// in a single <c>Dictionary&lt;int, object&gt;</c> and call <see cref="Return"/> uniformly.
/// </summary>
/// <remarks>
/// <b>Note:</b>
/// You do not need to implement this interface yourself.
/// It is an internal bridge between <c>FastPoolManager</c> and <c>FastObjectPool&lt;T&gt;</c>
/// and is only relevant if you are building a custom pool type that integrates with the manager.
///
/// <b>Custom pool example:</b>
/// <code>
/// public class MyCustomPool : IPool {
///     public void Return(Component obj) {
///         // Cast to your concrete type and handle return logic
///         MyComponent typed = (MyComponent)obj;
///         typed.gameObject.SetActive(false);
///     }
/// }
/// </code>
/// </remarks>
public interface IPool {
    /// <summary>
    /// Returns a pooled <see cref="Component"/> instance back to the pool.
    /// The implementation is responsible for casting to the correct concrete type,
    /// deactivating the object, and re-enqueuing it for future use.
    /// </summary>
    /// <param name="obj">The active instance to return. Must be castable to the pool's concrete type.</param>
    void Return(Component obj);
}
