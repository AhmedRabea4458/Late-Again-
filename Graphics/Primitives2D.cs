
using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace LateAgain.Graphics;

public static class Primitives2D
{
    /// <summary>
    /// Generates interleaved Position (X, Y) and RGB Color (R, G, B) vertex data for a 2D line segment.
    /// </summary>
    public static float[] GenerateLineVertices(
        Vector2 startPosition,
        Vector2 endPosition,
        Vector3 color)
    {
        ValidateFinite(startPosition, nameof(startPosition));
        ValidateFinite(endPosition, nameof(endPosition));
        ValidateFinite(color, nameof(color));

        var vertices = new List<float>(PositionColorLayout.FloatsPerVertex * 2);
        PositionColorLayout.AppendVertex(vertices, startPosition.X, startPosition.Y, color);
        PositionColorLayout.AppendVertex(vertices, endPosition.X, endPosition.Y, color);
        return vertices.ToArray();
    }

    /// <summary>
    /// Creates a reusable <see cref="Geometry"/> instance for a 2D line segment using the shared vertex layout.
    /// </summary>
    public static Geometry CreateLine(
        Vector2 startPosition,
        Vector2 endPosition,
        Vector3 color,
        BufferUsageHint usage = BufferUsageHint.StaticDraw)
    {
        float[] vertices = GenerateLineVertices(startPosition, endPosition, color);
        return CreateGeometry(vertices, usage);
    }

    /// <summary>
    /// Generates interleaved Position (X, Y) and RGB Color (R, G, B) vertex data for a 2D filled or outlined circle.
    /// </summary>
    public static float[] GenerateCircleVertices(
        Vector2 center,
        float radius,
        Vector3 color,
        int segments = 32,
        bool filled = true)
    {
        ValidateFinite(center, nameof(center));

        if (!float.IsFinite(radius) || radius <= 0f)
            throw new ArgumentOutOfRangeException(nameof(radius), "Circle radius must be positive and finite.");

        ValidateFinite(color, nameof(color));

        if (segments < 3)
            throw new ArgumentOutOfRangeException(nameof(segments), "Circle must have at least 3 segments.");

        int vertexCount = filled ? segments + 2 : segments;
        var vertices = new List<float>(PositionColorLayout.FloatsPerVertex * vertexCount);

        if (filled)
            PositionColorLayout.AppendVertex(vertices, center.X, center.Y, color);

        // Filled circles repeat the first perimeter vertex to close the TriangleFan; outlined circles use LineLoop.
        int perimeterPointCount = filled ? segments + 1 : segments;
        for (int i = 0; i < perimeterPointCount; i++)
        {
            double angle = (2.0 * Math.PI * (i % segments)) / segments;
            float x = center.X + radius * (float)Math.Cos(angle);
            float y = center.Y + radius * (float)Math.Sin(angle);
            PositionColorLayout.AppendVertex(vertices, x, y, color);
        }

        return vertices.ToArray();
    }

    /// <summary>
    /// Returns the OpenGL primitive type matching circle vertex data generated for the specified fill mode.
    /// </summary>
    public static PrimitiveType GetCirclePrimitiveType(bool filled = true) =>
        filled ? PrimitiveType.TriangleFan : PrimitiveType.LineLoop;

    /// <summary>
    /// Creates a reusable <see cref="Geometry"/> instance for a 2D filled or outlined circle using the shared vertex layout.
    /// </summary>
    public static Geometry CreateCircle(
        Vector2 center,
        float radius,
        Vector3 color,
        int segments = 32,
        bool filled = true,
        BufferUsageHint usage = BufferUsageHint.StaticDraw)
    {
        float[] vertices = GenerateCircleVertices(center, radius, color, segments, filled);
        return CreateGeometry(vertices, usage);
    }

    private static Geometry CreateGeometry(float[] vertices, BufferUsageHint usage) =>
        new Geometry(
            vertices,
            PositionColorLayout.GetVertexCount(vertices),
            PositionColorLayout.Attributes,
            usage);

    private static void ValidateFinite(Vector2 value, string paramName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
            throw new ArgumentException("Coordinates must be finite.", paramName);
    }

    private static void ValidateFinite(Vector3 value, string paramName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
            throw new ArgumentException("Color components must be finite.", paramName);
    }
    
    public static float[] GenerateEllipseVertices(
        Vector2 center,
        int radiusX,
        int radiusY,
        Vector3 color,
        int viewportWidth,
        int viewportHeight)
    {
        if (radiusX <= 0 || radiusY <= 0)
            throw new ArgumentException("Ellipse radii must be positive.");

        if (viewportWidth <= 0 || viewportHeight <= 0)
            throw new ArgumentException("Viewport dimensions must be positive.");

        double a2 = (double)radiusX * radiusX;
        double b2 = (double)radiusY * radiusY;

        int x = 0;
        int y = radiusY;

        double dx = 0;
        double dy = 2 * a2 * y;

        double p1 = b2 - a2 * radiusY + 0.25 * a2;

        var vertices = new List<float>();
        var plottedPoints = new HashSet<(int X, int Y)>();

        void AddPoint(int px, int py)
        {
            if (!plottedPoints.Add((px, py)))
                return;

            float ndcX = center.X + (2f * px / viewportWidth);
            float ndcY = center.Y + (2f * py / viewportHeight);

            PositionColorLayout.AppendVertex(vertices, ndcX, ndcY, color);
        }

        void PlotSymmetricPoints(int px, int py)
        {
            AddPoint(px, py);
            AddPoint(-px, py);
            AddPoint(px, -py);
            AddPoint(-px, -py);
        }

        // Region 1: slope magnitude is less than 1.
        while (dx < dy)
        {
            PlotSymmetricPoints(x, y);

            x++;

            dx += 2 * b2;

            if (p1 < 0)
            {
                p1 += b2 + dx;
            }
            else
            {
                y--;
                dy -= 2 * a2;

                p1 += b2 + dx - dy;
            }
        }

        // Initial decision parameter for Region 2.
        double p2 =
            b2 * Math.Pow(x + 0.5, 2) +
            a2 * Math.Pow(y - 1, 2) -
            a2 * b2;

        // Region 2: slope magnitude is greater than 1.
        while (y >= 0)
        {
            PlotSymmetricPoints(x, y);

            y--;

            dy -= 2 * a2;

            if (p2 > 0)
            {
                p2 += a2 - dy;
            }
            else
            {
                x++;
                dx += 2 * b2;

                p2 += a2 - dy + dx;
            }
        }

        return vertices.ToArray();
    }
}
