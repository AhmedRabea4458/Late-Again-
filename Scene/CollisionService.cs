using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace LateAgain.Scene;

/// <summary>
/// Rendering-independent collision and playable-area boundary constraint service for the classroom scene
/// (M3-09, M3-10).
/// </summary>
/// <remarks>
/// <para>
/// Enforces two guarantees on player movement:
/// </para>
/// <list type="number">
/// <item>
/// <description>
/// <b>Playable-Area Clamping (M3-09):</b> The player's full axis-aligned collision box stays inside
/// <see cref="PlayableBounds"/> across all four edges (left, right, bottom, top) without position jumps.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>Obstacle Resolution (M3-10):</b> Proposed movement is resolved per-axis with sub-stepping against all
/// solid classroom obstacles (<see cref="Obstacles"/>), preventing tunneling in all four directions while
/// allowing smooth sliding along obstacle edges and preserving a clear path to <see cref="ClassroomLayout.TargetChair"/>.
/// </description>
/// </item>
/// </list>
/// </remarks>
public sealed class CollisionService
{
    private const float ContactEpsilon = 1e-5f;

    public AxisAlignedBox PlayableBounds { get; }
    public Vector2 PlayerHalfExtents { get; }
    public AxisAlignedBox AllowedPlayerCenterBounds { get; }
    public IReadOnlyList<ObstacleBounds> Obstacles { get; }

    /// <summary>
    /// Initializes a <see cref="CollisionService"/> using the default <see cref="ClassroomLayout"/> bounds and obstacles.
    /// </summary>
    public CollisionService()
        : this(
            ClassroomLayout.PlayableBounds,
            ClassroomLayout.Obstacles,
            ClassroomLayout.PlayerCollisionHalfExtents)
    {
    }

    /// <summary>
    /// Initializes a <see cref="CollisionService"/> with explicit playable bounds, obstacles, and player half-extents.
    /// </summary>
    public CollisionService(
        AxisAlignedBox playableBounds,
        IReadOnlyList<ObstacleBounds> obstacles,
        Vector2 playerHalfExtents)
    {
        ArgumentNullException.ThrowIfNull(obstacles);

        if (!float.IsFinite(playerHalfExtents.X) || !float.IsFinite(playerHalfExtents.Y) ||
            playerHalfExtents.X <= 0f || playerHalfExtents.Y <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(playerHalfExtents),
                "Player collision half-extents must be positive finite values.");
        }

        if (playableBounds.Width < playerHalfExtents.X * 2f ||
            playableBounds.Height < playerHalfExtents.Y * 2f)
        {
            throw new ArgumentException(
                "Playable bounds must be large enough to contain the player's collision box.",
                nameof(playableBounds));
        }

        PlayableBounds = playableBounds;
        PlayerHalfExtents = playerHalfExtents;
        AllowedPlayerCenterBounds = new AxisAlignedBox(
            playableBounds.Min + playerHalfExtents,
            playableBounds.Max - playerHalfExtents);
        Obstacles = obstacles;
    }

    /// <summary>
    /// Builds the player's world-space axis-aligned collision box centered at <paramref name="playerCenter"/>.
    /// </summary>
    public AxisAlignedBox GetPlayerBounds(Vector2 playerCenter) =>
        new(playerCenter - PlayerHalfExtents, playerCenter + PlayerHalfExtents);

    /// <summary>
    /// Returns <see langword="true"/> when two axis-aligned boxes have a strict interior overlap.
    /// </summary>
    public static bool BoxesOverlap(AxisAlignedBox a, AxisAlignedBox b) =>
        a.Intersects(b);

    /// <summary>
    /// Returns <see langword="true"/> when the player's full collision box at <paramref name="playerCenter"/>
    /// lies completely within <see cref="PlayableBounds"/>.
    /// </summary>
    public bool IsWithinPlayableArea(Vector2 playerCenter) =>
        float.IsFinite(playerCenter.X) &&
        float.IsFinite(playerCenter.Y) &&
        AllowedPlayerCenterBounds.Contains(playerCenter);

    /// <summary>
    /// Clamps <paramref name="proposedPosition"/> so the player's full collision box stays inside
    /// <see cref="PlayableBounds"/> across all four edges without sudden jumps (M3-09).
    /// </summary>
    public Vector2 ClampToPlayableArea(Vector2 proposedPosition)
    {
        if (!float.IsFinite(proposedPosition.X) || !float.IsFinite(proposedPosition.Y))
        {
            throw new ArgumentException("Proposed position must have finite coordinates.", nameof(proposedPosition));
        }

        float clampedX = Math.Clamp(
            proposedPosition.X,
            AllowedPlayerCenterBounds.Min.X,
            AllowedPlayerCenterBounds.Max.X);

        float clampedY = Math.Clamp(
            proposedPosition.Y,
            AllowedPlayerCenterBounds.Min.Y,
            AllowedPlayerCenterBounds.Max.Y);

        return new Vector2(clampedX, clampedY);
    }

    /// <summary>
    /// Checks whether the player's collision box at <paramref name="playerCenter"/> penetrates any solid obstacle.
    /// </summary>
    public bool OverlapsAnyObstacle(Vector2 playerCenter) =>
        OverlapsAnyObstacle(playerCenter, out _);

    /// <summary>
    /// Checks whether the player's collision box at <paramref name="playerCenter"/> penetrates any solid obstacle,
    /// returning the first intersecting obstacle when found.
    /// </summary>
    public bool OverlapsAnyObstacle(Vector2 playerCenter, out ObstacleBounds hitObstacle)
    {
        AxisAlignedBox playerBox = GetPlayerBounds(playerCenter);

        for (int i = 0; i < Obstacles.Count; i++)
        {
            ObstacleBounds obstacle = Obstacles[i];
            if (playerBox.Intersects(obstacle.Bounds))
            {
                hitObstacle = obstacle;
                return true;
            }
        }

        hitObstacle = default;
        return false;
    }

    /// <summary>
    /// Checks whether a single world-space point lies inside any solid classroom obstacle.
    /// </summary>
    public bool PointHitsObstacle(Vector2 worldPoint, out ObstacleBounds hitObstacle)
    {
        for (int i = 0; i < Obstacles.Count; i++)
        {
            ObstacleBounds obstacle = Obstacles[i];
            if (obstacle.Bounds.Contains(worldPoint))
            {
                hitObstacle = obstacle;
                return true;
            }
        }

        hitObstacle = default;
        return false;
    }

    /// <summary>
    /// Resolves player movement by <paramref name="movementDelta"/> from <paramref name="currentPosition"/>,
    /// enforcing playable-area boundaries and obstacle collisions across all four directions.
    /// </summary>
    public Vector2 MovePlayer(Vector2 currentPosition, Vector2 movementDelta)
    {
        if (!float.IsFinite(movementDelta.X) || !float.IsFinite(movementDelta.Y))
        {
            return ClampToPlayableArea(currentPosition);
        }

        return ResolveMovement(currentPosition, currentPosition + movementDelta);
    }

    /// <summary>
    /// Resolves a transition from <paramref name="currentPosition"/> to <paramref name="proposedPosition"/>
    /// by clamping against all four playable-area walls and sliding smoothly along solid obstacles (M3-09, M3-10).
    /// </summary>
    public Vector2 ResolveMovement(Vector2 currentPosition, Vector2 proposedPosition)
    {
        if (!float.IsFinite(currentPosition.X) || !float.IsFinite(currentPosition.Y))
        {
            throw new ArgumentException("Current position must have finite coordinates.", nameof(currentPosition));
        }

        Vector2 safeStart = ClampToPlayableArea(currentPosition);
        if (!float.IsFinite(proposedPosition.X) || !float.IsFinite(proposedPosition.Y))
        {
            return safeStart;
        }

        Vector2 totalDelta = proposedPosition - safeStart;
        float maxComponentMove = MathF.Max(MathF.Abs(totalDelta.X), MathF.Abs(totalDelta.Y));
        if (maxComponentMove <= 0f)
        {
            return safeStart;
        }

        // Sub-step large displacements so fast moves cannot tunnel across narrow obstacles.
        float maxSafeStep = MathF.Min(PlayerHalfExtents.X, PlayerHalfExtents.Y) * 0.5f;
        int steps = Math.Max(1, (int)MathF.Ceiling(maxComponentMove / maxSafeStep));
        Vector2 stepDelta = totalDelta / steps;

        Vector2 position = safeStart;
        for (int step = 0; step < steps; step++)
        {
            float resolvedX = ResolveAxisX(position, stepDelta.X);
            position = new Vector2(resolvedX, position.Y);

            float resolvedY = ResolveAxisY(position, stepDelta.Y);
            position = new Vector2(position.X, resolvedY);
        }

        return position;
    }

    private float ResolveAxisX(Vector2 current, float deltaX)
    {
        float candidateX = Math.Clamp(
            current.X + deltaX,
            AllowedPlayerCenterBounds.Min.X,
            AllowedPlayerCenterBounds.Max.X);

        if (MathF.Abs(candidateX - current.X) <= 0f)
        {
            return current.X;
        }

        for (int i = 0; i < Obstacles.Count; i++)
        {
            AxisAlignedBox obs = Obstacles[i].Bounds;
            AxisAlignedBox playerBox = GetPlayerBounds(new Vector2(candidateX, current.Y));

            if (!playerBox.Intersects(obs))
            {
                continue;
            }

            if (deltaX > 0f && current.X <= obs.Min.X - PlayerHalfExtents.X + ContactEpsilon)
            {
                candidateX = MathF.Min(candidateX, obs.Min.X - PlayerHalfExtents.X);
            }
            else if (deltaX < 0f && current.X >= obs.Max.X + PlayerHalfExtents.X - ContactEpsilon)
            {
                candidateX = MathF.Max(candidateX, obs.Max.X + PlayerHalfExtents.X);
            }
            else
            {
                candidateX = current.X;
                break;
            }
        }

        candidateX = Math.Clamp(
            candidateX,
            AllowedPlayerCenterBounds.Min.X,
            AllowedPlayerCenterBounds.Max.X);

        return OverlapsAnyObstacle(new Vector2(candidateX, current.Y))
            ? current.X
            : candidateX;
    }

    private float ResolveAxisY(Vector2 current, float deltaY)
    {
        float candidateY = Math.Clamp(
            current.Y + deltaY,
            AllowedPlayerCenterBounds.Min.Y,
            AllowedPlayerCenterBounds.Max.Y);

        if (MathF.Abs(candidateY - current.Y) <= 0f)
        {
            return current.Y;
        }

        for (int i = 0; i < Obstacles.Count; i++)
        {
            AxisAlignedBox obs = Obstacles[i].Bounds;
            AxisAlignedBox playerBox = GetPlayerBounds(new Vector2(current.X, candidateY));

            if (!playerBox.Intersects(obs))
            {
                continue;
            }

            if (deltaY > 0f && current.Y <= obs.Min.Y - PlayerHalfExtents.Y + ContactEpsilon)
            {
                candidateY = MathF.Min(candidateY, obs.Min.Y - PlayerHalfExtents.Y);
            }
            else if (deltaY < 0f && current.Y >= obs.Max.Y + PlayerHalfExtents.Y - ContactEpsilon)
            {
                candidateY = MathF.Max(candidateY, obs.Max.Y + PlayerHalfExtents.Y);
            }
            else
            {
                candidateY = current.Y;
                break;
            }
        }

        candidateY = Math.Clamp(
            candidateY,
            AllowedPlayerCenterBounds.Min.Y,
            AllowedPlayerCenterBounds.Max.Y);

        return OverlapsAnyObstacle(new Vector2(current.X, candidateY))
            ? current.Y
            : candidateY;
    }

    /// <summary>
    /// Isolated verification suite for M3-09 playable bounds and M3-10 four-direction obstacle collision
    /// and path navigability to <see cref="ClassroomLayout.TargetChair"/>.
    /// </summary>
    /// <remarks>
    /// Mirrors <c>Transform2DChecks.RunAll()</c>: has zero OpenGL dependency and does not alter runtime rendering.
    /// Throws <see cref="InvalidOperationException"/> if any verification case fails.
    /// </remarks>
    public static void RunSelfChecks()
    {
        const float Tol = 1e-4f;
        var service = new CollisionService();
        var failures = new List<string>();

        void Check(bool condition, string name, string detail)
        {
            if (!condition)
            {
                failures.Add($"{name}: {detail}");
            }
        }

        // 1. Spawn validity: start position must be inside playable area and obstacle-free.
        Vector2 start = ClassroomLayout.PlayerStartPosition;
        Check(service.IsWithinPlayableArea(start), "StartWithinPlayable", $"start={start}");
        Check(!service.OverlapsAnyObstacle(start), "StartObstacleFree", $"start={start}");
        Check((service.ClampToPlayableArea(start) - start).Length < Tol, "StartNoJump", $"start={start}");

        // 2. M3-09: All four playable-area edges clamp smoothly without perpendicular jumps.
        AxisAlignedBox centerBounds = service.AllowedPlayerCenterBounds;

        Vector2 leftEdge = service.ResolveMovement(new Vector2(-0.80f, 0.15f), new Vector2(-1.50f, 0.15f));
        Check(MathF.Abs(leftEdge.X - centerBounds.Min.X) < Tol && MathF.Abs(leftEdge.Y - 0.15f) < Tol,
            "Boundary_Left", $"got {leftEdge}, expected ({centerBounds.Min.X}, 0.15)");

        Vector2 rightEdge = service.ResolveMovement(new Vector2(0.80f, -0.30f), new Vector2(1.50f, -0.30f));
        Check(MathF.Abs(rightEdge.X - centerBounds.Max.X) < Tol && MathF.Abs(rightEdge.Y - (-0.30f)) < Tol,
            "Boundary_Right", $"got {rightEdge}, expected ({centerBounds.Max.X}, -0.30)");

        Vector2 bottomEdge = service.ResolveMovement(new Vector2(0.00f, -0.78f), new Vector2(0.00f, -1.50f));
        Check(MathF.Abs(bottomEdge.Y - centerBounds.Min.Y) < Tol && MathF.Abs(bottomEdge.X) < Tol,
            "Boundary_Bottom", $"got {bottomEdge}, expected (0, {centerBounds.Min.Y})");

        Vector2 topEdge = service.ResolveMovement(new Vector2(-0.20f, 0.22f), new Vector2(-0.20f, 0.90f));
        Check(MathF.Abs(topEdge.Y - centerBounds.Max.Y) < Tol && MathF.Abs(topEdge.X - (-0.20f)) < Tol,
            "Boundary_Top", $"got {topEdge}, expected (-0.20, {centerBounds.Max.Y})");

        // Diagonal slide along top boundary preserves horizontal delta without jumping.
        Vector2 topSlide = service.ResolveMovement(new Vector2(-0.20f, 0.25f), new Vector2(-0.10f, 0.50f));
        Check(MathF.Abs(topSlide.X - (-0.10f)) < Tol && MathF.Abs(topSlide.Y - centerBounds.Max.Y) < Tol,
            "Boundary_DiagonalSlide", $"got {topSlide}");

        // 3. M3-10: Four-direction collision resolution across multiple classroom obstacles.
        string[] testedObstacleIds = { "Desk_R1C1", "Desk_R1C2", "Desk_R2C2", "Desk_Teacher", "Chair_R1C2" };
        foreach (string id in testedObstacleIds)
        {
            ObstacleBounds obstacle = default;
            bool found = false;
            for (int i = 0; i < service.Obstacles.Count; i++)
            {
                if (service.Obstacles[i].Id == id)
                {
                    obstacle = service.Obstacles[i];
                    found = true;
                    break;
                }
            }

            Check(found, $"Find_{id}", "Obstacle missing from ClassroomLayout.Obstacles");
            if (!found)
            {
                continue;
            }

            AxisAlignedBox box = obstacle.Bounds;
            Vector2 half = service.PlayerHalfExtents;

            // Approach from Left (+X movement into obstacle's Min.X face)
            Vector2 fromLeftStart = new(box.Min.X - half.X - 0.04f, box.Center.Y);
            if (service.IsWithinPlayableArea(fromLeftStart) && !service.OverlapsAnyObstacle(fromLeftStart))
            {
                Vector2 hitLeft = service.ResolveMovement(fromLeftStart, new Vector2(box.Center.X, box.Center.Y));
                Check(MathF.Abs(hitLeft.X - (box.Min.X - half.X)) < Tol && !service.OverlapsAnyObstacle(hitLeft),
                    $"{id}_FromLeft", $"got {hitLeft}");
            }

            // Approach from Right (-X movement into obstacle's Max.X face)
            Vector2 fromRightStart = new(box.Max.X + half.X + 0.04f, box.Center.Y);
            if (service.IsWithinPlayableArea(fromRightStart) && !service.OverlapsAnyObstacle(fromRightStart))
            {
                Vector2 hitRight = service.ResolveMovement(fromRightStart, new Vector2(box.Center.X, box.Center.Y));
                Check(MathF.Abs(hitRight.X - (box.Max.X + half.X)) < Tol && !service.OverlapsAnyObstacle(hitRight),
                    $"{id}_FromRight", $"got {hitRight}");
            }

            // Approach from Top (-Y movement into obstacle's Max.Y face)
            Vector2 fromTopStart = new(box.Center.X, box.Max.Y + half.Y + 0.04f);
            if (service.IsWithinPlayableArea(fromTopStart) && !service.OverlapsAnyObstacle(fromTopStart))
            {
                Vector2 hitTop = service.ResolveMovement(fromTopStart, new Vector2(box.Center.X, box.Center.Y));
                Check(MathF.Abs(hitTop.Y - (box.Max.Y + half.Y)) < Tol && !service.OverlapsAnyObstacle(hitTop),
                    $"{id}_FromTop", $"got {hitTop}");
            }

            // Approach from Bottom (+Y movement into obstacle's Min.Y face)
            Vector2 fromBottomStart = new(box.Center.X, box.Min.Y - half.Y - 0.04f);
            if (service.IsWithinPlayableArea(fromBottomStart) && !service.OverlapsAnyObstacle(fromBottomStart))
            {
                Vector2 hitBottom = service.ResolveMovement(fromBottomStart, new Vector2(box.Center.X, box.Center.Y));
                Check(MathF.Abs(hitBottom.Y - (box.Min.Y - half.Y)) < Tol && !service.OverlapsAnyObstacle(hitBottom),
                    $"{id}_FromBottom", $"got {hitBottom}");
            }
        }

        // 4. M3-10: Full simulated aisle navigation from PlayerStartPosition to TargetChair.Position.
        Vector2[] waypoints =
        {
            new(-0.70f,  0.20f),
            new(-0.70f, -0.32f), // Down left aisle to middle horizontal corridor
            new( 0.27f, -0.32f), // Across middle corridor between Row 1 chairs and Row 2 desks
            new( 0.27f, -0.63f), // Down aisle between Column 2 and Column 3
            ClassroomLayout.TargetChair.Position // Onto the empty target chair (0.50, -0.63)
        };

        Vector2 simulatedPos = start;
        const float StepSpeed = 0.02f;
        foreach (Vector2 waypoint in waypoints)
        {
            int safetyIterations = 0;
            while ((waypoint - simulatedPos).Length > 1e-4f && safetyIterations < 500)
            {
                safetyIterations++;
                Vector2 remaining = waypoint - simulatedPos;
                Vector2 delta = remaining.Length <= StepSpeed
                    ? remaining
                    : remaining.Normalized() * StepSpeed;

                simulatedPos = service.MovePlayer(simulatedPos, delta);

                if (!service.IsWithinPlayableArea(simulatedPos) || service.OverlapsAnyObstacle(simulatedPos))
                {
                    failures.Add($"NavigationInvariant: invalid intermediate pos {simulatedPos} toward {waypoint}");
                    break;
                }
            }
        }

        Check(
            (simulatedPos - ClassroomLayout.TargetChair.Position).Length < Tol,
            "NavigateToTargetChair",
            $"ended at {simulatedPos}, target is {ClassroomLayout.TargetChair.Position}");

        if (failures.Count > 0)
        {
            throw new InvalidOperationException(
                $"CollisionService self-checks failed ({failures.Count}):\n - " +
                string.Join("\n - ", failures));
        }
    }
}
