using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using LateAgain.Graphics;
using LateAgain.Scene;

namespace LateAgain.UI;

/// <summary>
/// Shared 2D UI batch renderer for panels, borders, progress meters, buttons, and 5x7 bitmap text
/// built atop the existing <see cref="Geometry"/> and <see cref="PositionColorLayout"/> pipeline (M6-01).
/// </summary>
/// <remarks>
/// UI coordinates use normalized screen space (<c>X in [-1, 1]</c> left-to-right, <c>Y in [-1, 1]</c>
/// bottom-to-top) uploaded with <c>uModel = Matrix3.Identity</c>. Rendering never modifies gameplay state.
/// </remarks>
public sealed class UiRenderer : IDisposable
{
    private readonly Geometry _batchGeometry;
    private readonly List<float> _vertices = new(8192);
    private float _aspectScaleX = ClassroomLayout.AspectScaleX;
    private bool _disposed;

    public bool IsDisposed => _disposed;

    /// <summary>
    /// Gets the current horizontal aspect-ratio compensation factor (<c>height / width</c>) so glyphs and icons stay proportional.
    /// </summary>
    public float AspectScaleX => _aspectScaleX;

    public UiRenderer()
    {
        try
        {
            _batchGeometry = new Geometry();
            _batchGeometry.ConfigureAttributes(PositionColorLayout.Attributes);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Begins a new UI draw batch for the current frame and updates aspect scaling from <paramref name="clientSize"/>.
    /// </summary>
    public void Begin(Vector2i clientSize)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _vertices.Clear();
        _aspectScaleX = clientSize.X > 0 && clientSize.Y > 0
            ? Math.Clamp((float)clientSize.Y / clientSize.X, 0.30f, 1.50f)
            : ClassroomLayout.AspectScaleX;
    }

    /// <summary>
    /// Uploads accumulated UI triangles and draws them in a single draw call with <c>uModel = Identity</c>.
    /// </summary>
    public void End(ShaderProgram shader)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(shader);

        if (_vertices.Count == 0)
        {
            return;
        }

        float[] data = _vertices.ToArray();
        int vertexCount = PositionColorLayout.GetVertexCount(data);
        if (vertexCount <= 0)
        {
            return;
        }

        _batchGeometry.UploadData(data, vertexCount, BufferUsageHint.DynamicDraw);
        shader.SetMatrix3(GameScene.ModelUniformName, Matrix3.Identity);
        _batchGeometry.Draw(PrimitiveType.Triangles);
    }

    public void DrawRect(AxisAlignedBox bounds, Vector3 color) =>
        DrawGradientRect(bounds.Min.X, bounds.Min.Y, bounds.Max.X, bounds.Max.Y, color, color);

    public void DrawRect(float minX, float minY, float maxX, float maxY, Vector3 color) =>
        DrawGradientRect(minX, minY, maxX, maxY, color, color);

    public void DrawGradientRect(
        AxisAlignedBox bounds,
        Vector3 bottomColor,
        Vector3 topColor) =>
        DrawGradientRect(bounds.Min.X, bounds.Min.Y, bounds.Max.X, bounds.Max.Y, bottomColor, topColor);

    public void DrawGradientRect(
        float minX,
        float minY,
        float maxX,
        float maxY,
        Vector3 bottomColor,
        Vector3 topColor)
    {
        if (maxX <= minX || maxY <= minY)
        {
            return;
        }

        PositionColorLayout.AppendVertex(_vertices, minX, minY, bottomColor);
        PositionColorLayout.AppendVertex(_vertices, maxX, minY, bottomColor);
        PositionColorLayout.AppendVertex(_vertices, maxX, maxY, topColor);

        PositionColorLayout.AppendVertex(_vertices, minX, minY, bottomColor);
        PositionColorLayout.AppendVertex(_vertices, maxX, maxY, topColor);
        PositionColorLayout.AppendVertex(_vertices, minX, maxY, topColor);
    }

    /// <summary>
    /// Draws a crisp 4-edge rectangular border inside <paramref name="bounds"/>.
    /// </summary>
    public void DrawBorder(AxisAlignedBox bounds, float verticalThickness, Vector3 color)
    {
        if (verticalThickness <= 0f)
        {
            return;
        }

        float horizontalThickness = verticalThickness * _aspectScaleX;
        float minX = bounds.Min.X;
        float minY = bounds.Min.Y;
        float maxX = bounds.Max.X;
        float maxY = bounds.Max.Y;

        // Top and bottom bars
        DrawRect(minX, maxY - verticalThickness, maxX, maxY, color);
        DrawRect(minX, minY, maxX, minY + verticalThickness, color);

        // Left and right bars
        DrawRect(minX, minY + verticalThickness, minX + horizontalThickness, maxY - verticalThickness, color);
        DrawRect(maxX - horizontalThickness, minY + verticalThickness, maxX, maxY - verticalThickness, color);
    }

    /// <summary>
    /// Draws a framed UI card/panel with optional drop shadow.
    /// </summary>
    public void DrawPanel(
        AxisAlignedBox bounds,
        Vector3 bottomColor,
        Vector3 topColor,
        Vector3 borderColor,
        float borderThickness = 0.008f,
        bool drawShadow = true)
    {
        if (drawShadow)
        {
            Vector2 shadowOffset = new(0.014f * _aspectScaleX, -0.018f);
            DrawRect(
                bounds.Min.X + shadowOffset.X,
                bounds.Min.Y + shadowOffset.Y,
                bounds.Max.X + shadowOffset.X,
                bounds.Max.Y + shadowOffset.Y,
                new Vector3(0.05f, 0.03f, 0.08f));
        }

        DrawGradientRect(bounds, bottomColor, topColor);
        DrawBorder(bounds, borderThickness, borderColor);
    }

    /// <summary>
    /// Draws a horizontal progress meter clamped to <c>[0, 1]</c>.
    /// </summary>
    public void DrawProgressBar(
        AxisAlignedBox bounds,
        float normalizedValue,
        Vector3 trackColor,
        Vector3 fillColor,
        Vector3 borderColor,
        float borderThickness = 0.005f)
    {
        float clamped = float.IsFinite(normalizedValue) ? Math.Clamp(normalizedValue, 0f, 1f) : 0f;

        DrawRect(bounds, trackColor);

        float padX = borderThickness * _aspectScaleX * 1.4f;
        float padY = borderThickness * 1.4f;
        float innerMinX = bounds.Min.X + padX;
        float innerMaxX = bounds.Max.X - padX;
        float innerMinY = bounds.Min.Y + padY;
        float innerMaxY = bounds.Max.Y - padY;

        if (clamped > 0f && innerMaxX > innerMinX && innerMaxY > innerMinY)
        {
            float fillMaxX = innerMinX + ((innerMaxX - innerMinX) * clamped);
            Vector3 highlightTop = Vector3.Clamp(fillColor * 1.18f, Vector3.Zero, Vector3.One);
            DrawGradientRect(innerMinX, innerMinY, fillMaxX, innerMaxY, fillColor, highlightTop);
        }

        DrawBorder(bounds, borderThickness, borderColor);
    }

    /// <summary>
    /// Draws an interactive menu/overlay button with centered label text.
    /// </summary>
    public void DrawButton(
        AxisAlignedBox bounds,
        string label,
        bool isHovered,
        Vector3 baseColor,
        Vector3 hoverColor,
        Vector3 borderColor,
        Vector3 textColor,
        float textScale = 0.0056f)
    {
        Vector3 fill = isHovered ? hoverColor : baseColor;
        Vector3 topFill = Vector3.Clamp(fill * 1.16f, Vector3.Zero, Vector3.One);
        Vector3 activeBorder = isHovered
            ? new Vector3(1.00f, 0.94f, 0.55f)
            : borderColor;

        DrawPanel(bounds, fill, topFill, activeBorder, borderThickness: isHovered ? 0.008f : 0.006f, drawShadow: false);

        float textHeight = GetTextHeight(textScale);
        float topY = bounds.Center.Y + (textHeight * 0.5f);
        DrawCenteredText(label, bounds.Center.X, topY, textScale, textColor);
    }

    /// <summary>
    /// Measures the world/UI width of <paramref name="text"/> at <paramref name="pixelScale"/>.
    /// </summary>
    public float MeasureTextWidth(string text, float pixelScale)
    {
        if (string.IsNullOrEmpty(text) || pixelScale <= 0f)
        {
            return 0f;
        }

        float cellWidth = pixelScale * _aspectScaleX;
        int totalColumns = (text.Length * PixelFont5x7.AdvanceColumns) - 1;
        return totalColumns * cellWidth;
    }

    /// <summary>
    /// Gets the vertical height of a single line of 5x7 text at <paramref name="pixelScale"/>.
    /// </summary>
    public static float GetTextHeight(float pixelScale) =>
        pixelScale > 0f ? PixelFont5x7.GlyphRows * pixelScale : 0f;

    /// <summary>
    /// Draws left-aligned text starting from <paramref name="topLeft"/> (<c>+X</c> right, <c>-Y</c> down per glyph row).
    /// </summary>
    public void DrawText(string text, Vector2 topLeft, float pixelScale, Vector3 color)
    {
        if (string.IsNullOrEmpty(text) || pixelScale <= 0f)
        {
            return;
        }

        float cellWidth = pixelScale * _aspectScaleX;
        float cellHeight = pixelScale;
        float cursorX = topLeft.X;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c != ' ')
            {
                byte[] rows = PixelFont5x7.GetGlyphRows(c);
                for (int row = 0; row < PixelFont5x7.GlyphRows; row++)
                {
                    byte mask = rows[row];
                    if (mask == 0)
                    {
                        continue;
                    }

                    float rowTop = topLeft.Y - (row * cellHeight);
                    float rowBottom = rowTop - cellHeight;

                    for (int col = 0; col < PixelFont5x7.GlyphColumns; col++)
                    {
                        int bit = 1 << (PixelFont5x7.GlyphColumns - 1 - col);
                        if ((mask & bit) != 0)
                        {
                            float colLeft = cursorX + (col * cellWidth);
                            DrawRect(colLeft, rowBottom, colLeft + cellWidth, rowTop, color);
                        }
                    }
                }
            }

            cursorX += PixelFont5x7.AdvanceColumns * cellWidth;
        }
    }

    /// <summary>
    /// Draws horizontally centered text around <paramref name="centerX"/> with its top edge at <paramref name="topY"/>.
    /// </summary>
    public void DrawCenteredText(string text, float centerX, float topY, float pixelScale, Vector3 color)
    {
        float width = MeasureTextWidth(text, pixelScale);
        DrawText(text, new Vector2(centerX - (width * 0.5f), topY), pixelScale, color);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _vertices.Clear();
        _batchGeometry?.Dispose();
    }
}
