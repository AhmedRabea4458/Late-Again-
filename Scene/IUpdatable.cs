namespace LateAgain.Scene;

/// <summary>
/// Defines a scene object or gameplay component that updates its time-dependent state each frame.
/// </summary>
/// <remarks>
/// Implementations should express movement and animation speeds in units (or radians) per second
/// scaled by <c>deltaTime</c>, and keep all state mutations inside <see cref="Update"/> so rendering
/// remains side-effect-free and pausing gameplay stops time-dependent updates cleanly.
/// </remarks>
public interface IUpdatable
{
    /// <summary>
    /// Advances this object's time-dependent state by the elapsed frame time.
    /// </summary>
    /// <param name="deltaTime">
    /// Elapsed time since the previous update frame, measured in seconds.
    /// </param>
    void Update(float deltaTime);
}
