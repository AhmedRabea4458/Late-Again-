using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Axis-aligned 2D bounding rectangle in classroom world coordinates.
/// </summary>
/// <param name="Min">Minimum corner (left, bottom).</param>
/// <param name="Max">Maximum corner (right, top).</param>
public readonly record struct AxisAlignedBox(Vector2 Min, Vector2 Max)
{
    public Vector2 Center => (Min + Max) * 0.5f;
    public Vector2 Size => Max - Min;
    public float Width => Max.X - Min.X;
    public float Height => Max.Y - Min.Y;

    public bool Contains(Vector2 point) =>
        point.X >= Min.X && point.X <= Max.X &&
        point.Y >= Min.Y && point.Y <= Max.Y;

    /// <summary>
    /// Returns <see langword="true"/> when two boxes have a non-zero interior overlap
    /// (flush edge contact alone does not count as penetration).
    /// </summary>
    public bool Intersects(AxisAlignedBox other) =>
        Min.X < other.Max.X && Max.X > other.Min.X &&
        Min.Y < other.Max.Y && Max.Y > other.Min.Y;
}

/// <summary>
/// Placement metadata for a classroom desk instance in world coordinates.
/// </summary>
/// <param name="Id">Unique logical identifier.</param>
/// <param name="Position">World-space center position.</param>
/// <param name="Size">Full width and height in world units.</param>
/// <param name="IsTeacherDesk">Whether this desk belongs to the front teacher area.</param>
public readonly record struct DeskPlacement(
    string Id,
    Vector2 Position,
    Vector2 Size,
    bool IsTeacherDesk = false)
{
    public AxisAlignedBox Bounds => new(Position - (Size * 0.5f), Position + (Size * 0.5f));
}

/// <summary>
/// Placement metadata for a classroom chair instance in world coordinates.
/// </summary>
/// <param name="Id">Unique logical identifier.</param>
/// <param name="Position">World-space center position.</param>
/// <param name="Size">Full width and height in world units.</param>
/// <param name="IsTarget">Whether this chair is the empty target seat the player must reach.</param>
public readonly record struct ChairPlacement(
    string Id,
    Vector2 Position,
    Vector2 Size,
    bool IsTarget = false)
{
    public AxisAlignedBox Bounds => new(Position - (Size * 0.5f), Position + (Size * 0.5f));
}

/// <summary>
/// Read-only world-space collision rectangle for a solid classroom obstacle (M3-10).
/// </summary>
/// <param name="Id">Unique logical identifier from the classroom layout.</param>
/// <param name="Bounds">Axis-aligned blocking rectangle in world coordinates.</param>
public readonly record struct ObstacleBounds(string Id, AxisAlignedBox Bounds);

/// <summary>
/// Defines the classroom world coordinate convention, fixed architectural bounds,
/// furniture placements, and character starting positions (M3-01, M3-05).
/// </summary>
/// <remarks>
/// <para>
/// <b>World Coordinate Convention:</b>
/// Classroom world space spans <c>X in [-1.0, +1.0]</c> (left to right) and
/// <c>Y in [-1.0, +1.0]</c> (bottom to top), with <c>(0, 0)</c> at the center of the view.
/// Because <c>Shaders/vertex.glsl</c> transforms local positions directly by <c>uModel</c> into clip
/// space, world coordinates align 1:1 with Normalized Device Coordinates.
/// </para>
/// <para>
/// <b>Classroom Layout Zones:</b>
/// The back wall occupies <c>Y in [0.36, 1.00]</c> (housing the entrance door on the left, window,
/// central blackboard, and wall clock on the right). The playable floor spans
/// <c>X in [-0.92, +0.92]</c> and <c>Y in [-0.88, +0.33]</c>, containing the front teacher area,
/// two rows of three student desks and chairs separated by navigable aisles, and the target chair
/// at the back-right corner.
/// </para>
/// </remarks>
public static class ClassroomLayout
{
    public const int DefaultWindowWidth = 1000;
    public const int DefaultWindowHeight = 600;

    /// <summary>
    /// Horizontal-to-vertical pixel aspect ratio of the default 1000x600 viewport (<c>5 / 3</c>).
    /// </summary>
    public const float DefaultAspectRatio = (float)DefaultWindowWidth / DefaultWindowHeight;

    /// <summary>
    /// Multiplier applied to horizontal radii (<c>3 / 5 = 0.6</c>) so isotropic circles stay round on a 1000x600 viewport.
    /// </summary>
    public const float AspectScaleX = (float)DefaultWindowHeight / DefaultWindowWidth;

    /// <summary>
    /// World Y coordinate where the playable classroom floor meets the back wall.
    /// </summary>
    public const float FloorTopY = 0.36f;

    public static AxisAlignedBox WorldBounds { get; } =
        new(new Vector2(-1.00f, -1.00f), new Vector2(1.00f, 1.00f));

    public static AxisAlignedBox PlayableBounds { get; } =
        new(new Vector2(-0.92f, -0.88f), new Vector2(0.92f, 0.33f));

    public static AxisAlignedBox TeacherAreaBounds { get; } =
        new(new Vector2(-0.30f, 0.14f), new Vector2(0.68f, 0.35f));

    public static AxisAlignedBox DoorBounds { get; } =
        new(new Vector2(-0.93f, FloorTopY), new Vector2(-0.77f, 0.86f));

    public static AxisAlignedBox WindowBounds { get; } =
        new(new Vector2(-0.66f, 0.52f), new Vector2(-0.42f, 0.84f));

    public static AxisAlignedBox BlackboardBounds { get; } =
        new(new Vector2(-0.28f, 0.48f), new Vector2(0.44f, 0.88f));

    public static Vector2 WallClockPosition { get; } = new(0.72f, 0.70f);

    public static Vector2 WindowCloudAnchor { get; } = new(-0.54f, 0.71f);

    /// <summary>
    /// Student starting position just inside the back-left classroom entrance door.
    /// </summary>
    public static Vector2 PlayerStartPosition { get; } = new(-0.83f, 0.20f);

    /// <summary>
    /// Teacher starting position in front of the blackboard.
    /// </summary>
    public static Vector2 TeacherStartPosition { get; } = new(0.12f, 0.27f);

    /// <summary>
    /// Teacher initial facing vector (pointing left toward the blackboard diagram).
    /// </summary>
    public static Vector2 TeacherInitialFacing { get; } = new(-1.0f, 0.0f);

    /// <summary>
    /// Half-width and half-height of the player's axis-aligned collision footprint in world units (M3-09, M3-10).
    /// </summary>
    public static Vector2 PlayerCollisionHalfExtents { get; } = new(0.036f, 0.050f);

    /// <summary>
    /// Full width and height of the player's axis-aligned collision footprint in world units.
    /// </summary>
    public static Vector2 PlayerCollisionSize => PlayerCollisionHalfExtents * 2f;

    public static Vector2 StudentDeskSize { get; } = new(0.20f, 0.12f);
    public static Vector2 TeacherDeskSize { get; } = new(0.22f, 0.14f);
    public static Vector2 StudentChairSize { get; } = new(0.11f, 0.12f);

    public static IReadOnlyList<DeskPlacement> Desks { get; } = new DeskPlacement[]
    {
        new("Desk_Teacher", new Vector2(0.54f, 0.23f), TeacherDeskSize, IsTeacherDesk: true),

        // Front student row (Row 1)
        new("Desk_R1C1", new Vector2(-0.42f, -0.02f), StudentDeskSize),
        new("Desk_R1C2", new Vector2( 0.04f, -0.02f), StudentDeskSize),
        new("Desk_R1C3", new Vector2( 0.50f, -0.02f), StudentDeskSize),

        // Back student row (Row 2)
        new("Desk_R2C1", new Vector2(-0.42f, -0.48f), StudentDeskSize),
        new("Desk_R2C2", new Vector2( 0.04f, -0.48f), StudentDeskSize),
        new("Desk_R2C3", new Vector2( 0.50f, -0.48f), StudentDeskSize)
    };

    public static IReadOnlyList<ChairPlacement> Chairs { get; } = new ChairPlacement[]
    {
        // Front student row chairs (tucked behind Row 1 desks)
        new("Chair_R1C1", new Vector2(-0.42f, -0.17f), StudentChairSize, IsTarget: false),
        new("Chair_R1C2", new Vector2( 0.04f, -0.17f), StudentChairSize, IsTarget: false),
        new("Chair_R1C3", new Vector2( 0.50f, -0.17f), StudentChairSize, IsTarget: false),

        // Back student row chairs (Row 2, Column 3 is the empty target chair)
        new("Chair_R2C1", new Vector2(-0.42f, -0.63f), StudentChairSize, IsTarget: false),
        new("Chair_R2C2", new Vector2( 0.04f, -0.63f), StudentChairSize, IsTarget: false),
        new("Chair_R2C3_Target", new Vector2( 0.50f, -0.63f), StudentChairSize, IsTarget: true)
    };

    /// <summary>
    /// Gets the designated empty target chair that wins the round when reached.
    /// </summary>
    public static ChairPlacement TargetChair { get; } = Chairs[Chairs.Count - 1];

    /// <summary>
    /// Gets the read-only solid classroom obstacles (all teacher/student desks and non-target chairs).
    /// The empty <see cref="TargetChair"/> is intentionally excluded so the player can reach it.
    /// </summary>
    public static IReadOnlyList<ObstacleBounds> Obstacles { get; } = BuildObstacles();

    private static ObstacleBounds[] BuildObstacles()
    {
        var list = new List<ObstacleBounds>(Desks.Count + Chairs.Count - 1);

        for (int i = 0; i < Desks.Count; i++)
        {
            DeskPlacement desk = Desks[i];
            list.Add(new ObstacleBounds(desk.Id, desk.Bounds));
        }

        for (int i = 0; i < Chairs.Count; i++)
        {
            ChairPlacement chair = Chairs[i];
            if (!chair.IsTarget)
            {
                list.Add(new ObstacleBounds(chair.Id, chair.Bounds));
            }
        }

        return list.ToArray();
    }

    /// <summary>
    /// Attempts to convert window client-space mouse/pixel coordinates (origin at top-left, +X right, +Y down)
    /// into classroom world coordinates (<c>[-1, 1] x [-1, 1]</c>, +X right, +Y up) while accounting for
    /// dynamic window resizing and rejecting zero, negative, or non-finite inputs safely (M5-02).
    /// </summary>
    /// <param name="screenPixel">Mouse or pixel position in client coordinates.</param>
    /// <param name="viewportSize">Current client window dimensions (<c>ClientSize</c>).</param>
    /// <param name="worldPosition">Converted classroom world position, or <see cref="Vector2.Zero"/> if invalid.</param>
    /// <param name="clampToWorldBounds">
    /// When <see langword="true"/>, clamps out-of-window cursor coordinates to <see cref="WorldBounds"/>.
    /// </param>
    /// <returns><see langword="true"/> when dimensions and coordinates are valid; otherwise, <see langword="false"/>.</returns>
    public static bool TryScreenToWorld(
        Vector2 screenPixel,
        Vector2i viewportSize,
        out Vector2 worldPosition,
        bool clampToWorldBounds = false)
    {
        if (viewportSize.X <= 0 || viewportSize.Y <= 0 ||
            !float.IsFinite(screenPixel.X) || !float.IsFinite(screenPixel.Y))
        {
            worldPosition = Vector2.Zero;
            return false;
        }

        // Convert client pixels -> NDC [-1, 1] -> classroom world space (1:1 with NDC).
        float worldX = (2f * screenPixel.X / viewportSize.X) - 1f;
        float worldY = 1f - (2f * screenPixel.Y / viewportSize.Y);

        if (clampToWorldBounds)
        {
            worldX = Math.Clamp(worldX, WorldBounds.Min.X, WorldBounds.Max.X);
            worldY = Math.Clamp(worldY, WorldBounds.Min.Y, WorldBounds.Max.Y);
        }

        worldPosition = new Vector2(worldX, worldY);
        return true;
    }

    /// <summary>
    /// Converts window client-space pixel coordinates (origin at top-left, +X right, +Y down)
    /// into classroom world coordinates (<c>[-1, 1] x [-1, 1]</c>, +X right, +Y up).
    /// Returns <see cref="Vector2.Zero"/> safely when <paramref name="viewportSize"/> is zero/invalid
    /// (such as when the window is minimized) or <paramref name="screenPixel"/> is non-finite (M5-02).
    /// </summary>
    public static Vector2 ScreenToWorld(
        Vector2 screenPixel,
        Vector2i viewportSize,
        bool clampToWorldBounds = false) =>
        TryScreenToWorld(screenPixel, viewportSize, out Vector2 worldPosition, clampToWorldBounds)
            ? worldPosition
            : Vector2.Zero;

    /// <summary>
    /// Converts window client-space pixel coordinates into classroom world coordinates, returning
    /// <paramref name="fallback"/> when <paramref name="viewportSize"/> is zero/invalid or non-finite.
    /// </summary>
    public static Vector2 ScreenToWorld(
        Vector2 screenPixel,
        Vector2i viewportSize,
        Vector2 fallback,
        bool clampToWorldBounds = false) =>
        TryScreenToWorld(screenPixel, viewportSize, out Vector2 worldPosition, clampToWorldBounds)
            ? worldPosition
            : fallback;

    /// <summary>
    /// Attempts to convert classroom world coordinates (<c>[-1, 1] x [-1, 1]</c>) back to client-space pixels,
    /// handling zero or invalid viewport dimensions safely.
    /// </summary>
    public static bool TryWorldToScreen(
        Vector2 worldPosition,
        Vector2i viewportSize,
        out Vector2 screenPixel)
    {
        if (viewportSize.X <= 0 || viewportSize.Y <= 0 ||
            !float.IsFinite(worldPosition.X) || !float.IsFinite(worldPosition.Y))
        {
            screenPixel = Vector2.Zero;
            return false;
        }

        float pixelX = (worldPosition.X + 1f) * 0.5f * viewportSize.X;
        float pixelY = (1f - worldPosition.Y) * 0.5f * viewportSize.Y;
        screenPixel = new Vector2(pixelX, pixelY);
        return true;
    }

    /// <summary>
    /// Converts classroom world coordinates (<c>[-1, 1] x [-1, 1]</c>) back to client-space pixels,
    /// returning <see cref="Vector2.Zero"/> safely if <paramref name="viewportSize"/> is zero or invalid.
    /// </summary>
    public static Vector2 WorldToScreen(Vector2 worldPosition, Vector2i viewportSize) =>
        TryWorldToScreen(worldPosition, viewportSize, out Vector2 screenPixel)
            ? screenPixel
            : Vector2.Zero;
}
