using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using OpenTK.Graphics.OpenGL4;

namespace LateAgain.Graphics;

/// <summary>
/// Describes a single vertex attribute within a vertex buffer layout.
/// </summary>
public readonly record struct VertexAttribute
{
    public int Location { get; }
    public int ComponentCount { get; }
    public VertexAttribPointerType Type { get; }
    public bool Normalized { get; }
    public int Stride { get; }
    public int Offset { get; }

    public int ByteSize => checked(ComponentCount * GetComponentByteSize(Type));

    public VertexAttribute(
        int location,
        int componentCount,
        VertexAttribPointerType type = VertexAttribPointerType.Float,
        bool normalized = false,
        int stride = 0,
        int offset = 0)
    {
        Validate(location, componentCount, type, stride, offset);

        Location = location;
        ComponentCount = componentCount;
        Type = type;
        Normalized = normalized;
        Stride = stride;
        Offset = offset;
    }

    internal static void Validate(
        int location,
        int componentCount,
        VertexAttribPointerType type,
        int stride,
        int offset)
    {
        if (location < 0)
            throw new ArgumentOutOfRangeException(nameof(location), "Attribute location cannot be negative.");

        if (componentCount < 1 || componentCount > 4)
            throw new ArgumentOutOfRangeException(nameof(componentCount), "Component count must be between 1 and 4.");

        int componentByteSize = GetComponentByteSize(type);

        if (stride < 0)
            throw new ArgumentOutOfRangeException(nameof(stride), "Stride cannot be negative.");

        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(offset), "Offset cannot be negative.");

        int attributeByteSize = checked(componentCount * componentByteSize);
        if (stride > 0 && checked(offset + attributeByteSize) > stride)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset),
                "Attribute offset plus byte size cannot exceed stride.");
        }
    }

    public static int GetComponentByteSize(VertexAttribPointerType type) => type switch
    {
        VertexAttribPointerType.Byte => sizeof(sbyte),
        VertexAttribPointerType.UnsignedByte => sizeof(byte),
        VertexAttribPointerType.Short => sizeof(short),
        VertexAttribPointerType.UnsignedShort => sizeof(ushort),
        VertexAttribPointerType.Int => sizeof(int),
        VertexAttribPointerType.UnsignedInt => sizeof(uint),
        VertexAttribPointerType.HalfFloat => 2,
        VertexAttribPointerType.Float => sizeof(float),
        VertexAttribPointerType.Double => sizeof(double),
        _ => throw new ArgumentOutOfRangeException(nameof(type), $"Unsupported vertex attribute type: {type}.")
    };
}

/// <summary>
/// Shared definition for the interleaved Position (X, Y) + RGB Color (R, G, B) vertex layout.
/// </summary>
public static class PositionColorLayout
{
    public const int PositionComponentCount = 2;
    public const int ColorComponentCount = 3;
    public const int FloatsPerVertex = PositionComponentCount + ColorComponentCount;
    public const int StrideInBytes = FloatsPerVertex * sizeof(float);

    public static IReadOnlyList<VertexAttribute> Attributes { get; } = new VertexAttribute[]
    {
        new VertexAttribute(
            location: 0,
            componentCount: PositionComponentCount,
            type: VertexAttribPointerType.Float,
            normalized: false,
            stride: StrideInBytes,
            offset: 0),
        new VertexAttribute(
            location: 1,
            componentCount: ColorComponentCount,
            type: VertexAttribPointerType.Float,
            normalized: false,
            stride: StrideInBytes,
            offset: PositionComponentCount * sizeof(float))
    };

    public static int GetVertexCount(float[] vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        return vertices.Length / FloatsPerVertex;
    }

    public static void AppendVertex(List<float> vertices, float x, float y, OpenTK.Mathematics.Vector3 color)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        vertices.Add(x);
        vertices.Add(y);
        vertices.Add(color.X);
        vertices.Add(color.Y);
        vertices.Add(color.Z);
    }
}

/// <summary>
/// Manages an OpenGL VAO/VBO pair, vertex data upload, attribute layout, and drawing.
/// </summary>
public sealed class Geometry : IDisposable
{
    private int _uploadedByteSize;
    private VertexAttribute[]? _configuredAttributes;
    private bool _hasData;
    private bool _hasAttributes;
    private bool _disposed;

    public int VaoHandle { get; private set; }
    public int VboHandle { get; private set; }
    public int VertexCount { get; private set; }

    public Geometry()
    {
        int vao = 0;
        int vbo = 0;

        try
        {
            vao = GL.GenVertexArray();
            CheckOpenGlError("GL.GenVertexArray");

            vbo = GL.GenBuffer();
            CheckOpenGlError("GL.GenBuffer");

            if (vao == 0 || vbo == 0)
                throw new InvalidOperationException("Failed to generate OpenGL VAO/VBO handles.");

            VaoHandle = vao;
            VboHandle = vbo;
        }
        catch
        {
            if (vao != 0)
                GL.DeleteVertexArray(vao);

            if (vbo != 0)
                GL.DeleteBuffer(vbo);

            throw;
        }
    }

    public Geometry(
        float[] vertices,
        int vertexCount,
        IReadOnlyList<VertexAttribute> attributes,
        BufferUsageHint usage = BufferUsageHint.StaticDraw)
        : this()
    {
        try
        {
            UploadData(vertices, vertexCount, usage);
            ConfigureAttributes(attributes);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void UploadData<T>(
        T[] vertices,
        int vertexCount,
        BufferUsageHint usage = BufferUsageHint.StaticDraw)
        where T : unmanaged
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(vertices);

        if (vertices.Length == 0)
            throw new ArgumentException("Vertex data cannot be empty.", nameof(vertices));

        if (vertexCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(vertexCount), "Vertex count must be greater than zero.");

        if (!Enum.IsDefined(usage))
            throw new ArgumentOutOfRangeException(nameof(usage), $"Invalid buffer usage hint: {usage}.");

        int sizeInBytes = checked(vertices.Length * Unsafe.SizeOf<T>());

        if (_configuredAttributes is not null)
            ValidateBufferCompatibility(sizeInBytes, vertexCount, _configuredAttributes);

        try
        {
            GL.BindBuffer(BufferTarget.ArrayBuffer, VboHandle);
            GL.BufferData(BufferTarget.ArrayBuffer, sizeInBytes, vertices, usage);
            CheckOpenGlError("GL.BufferData");

            _uploadedByteSize = sizeInBytes;
            VertexCount = vertexCount;
            _hasData = true;
        }
        finally
        {
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
        }
    }

    public void ConfigureAttributes(params VertexAttribute[] attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        ConfigureAttributes((IReadOnlyList<VertexAttribute>)attributes);
    }

    public void ConfigureAttributes(IReadOnlyList<VertexAttribute> attributes)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(attributes);

        if (attributes.Count == 0)
            throw new ArgumentException("At least one vertex attribute must be configured.", nameof(attributes));

        HashSet<int> seenLocations = new();
        VertexAttribute[] validatedAttributes = new VertexAttribute[attributes.Count];

        for (int i = 0; i < attributes.Count; i++)
        {
            VertexAttribute attribute = attributes[i];
            VertexAttribute.Validate(
                attribute.Location,
                attribute.ComponentCount,
                attribute.Type,
                attribute.Stride,
                attribute.Offset);

            if (!seenLocations.Add(attribute.Location))
            {
                throw new ArgumentException(
                    $"Duplicate vertex attribute location {attribute.Location}.",
                    nameof(attributes));
            }

            validatedAttributes[i] = attribute;
        }

        if (_hasData)
            ValidateBufferCompatibility(_uploadedByteSize, VertexCount, validatedAttributes);

        try
        {
            GL.BindVertexArray(VaoHandle);

            if (_configuredAttributes is not null)
            {
                foreach (VertexAttribute previous in _configuredAttributes)
                    GL.DisableVertexAttribArray(previous.Location);
            }

            GL.BindBuffer(BufferTarget.ArrayBuffer, VboHandle);

            foreach (VertexAttribute attribute in validatedAttributes)
            {
                GL.VertexAttribPointer(
                    attribute.Location,
                    attribute.ComponentCount,
                    attribute.Type,
                    attribute.Normalized,
                    attribute.Stride,
                    attribute.Offset);
                GL.EnableVertexAttribArray(attribute.Location);
            }

            CheckOpenGlError("ConfigureAttributes");
            _configuredAttributes = validatedAttributes;
            _hasAttributes = true;
        }
        finally
        {
            // Unbind VAO before ArrayBuffer so the VAO keeps its attribute buffer binding.
            GL.BindVertexArray(0);
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
        }
    }

    public void Draw(PrimitiveType primitiveType = PrimitiveType.Triangles)
    {
        ThrowIfDisposed();

        if (!Enum.IsDefined(primitiveType))
            throw new ArgumentOutOfRangeException(nameof(primitiveType), $"Invalid primitive type: {primitiveType}.");

        if (!_hasData || VertexCount <= 0)
            throw new InvalidOperationException("Cannot draw geometry before valid vertex data is uploaded.");

        if (!_hasAttributes)
            throw new InvalidOperationException("Cannot draw geometry before vertex attributes are configured.");

        try
        {
            GL.BindVertexArray(VaoHandle);
            GL.DrawArrays(primitiveType, 0, VertexCount);
            CheckOpenGlError("GL.DrawArrays");
        }
        finally
        {
            GL.BindVertexArray(0);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        if (VaoHandle != 0)
        {
            GL.DeleteVertexArray(VaoHandle);
            VaoHandle = 0;
        }

        if (VboHandle != 0)
        {
            GL.DeleteBuffer(VboHandle);
            VboHandle = 0;
        }

        _uploadedByteSize = 0;
        _configuredAttributes = null;
        VertexCount = 0;
        _hasData = false;
        _hasAttributes = false;
        _disposed = true;
    }

    private static void ValidateBufferCompatibility(
        int bufferByteSize,
        int vertexCount,
        IReadOnlyList<VertexAttribute> attributes)
    {
        foreach (VertexAttribute attribute in attributes)
        {
            int attributeByteSize = attribute.ByteSize;
            long effectiveStride = attribute.Stride > 0 ? attribute.Stride : attributeByteSize;
            long requiredBytes = checked((long)attribute.Offset + (long)(vertexCount - 1) * effectiveStride + attributeByteSize);

            if (requiredBytes > bufferByteSize)
            {
                throw new ArgumentException(
                    $"Uploaded buffer size ({bufferByteSize} bytes) is insufficient for {vertexCount} vertices " +
                    $"at attribute location {attribute.Location} (requires {requiredBytes} bytes).");
            }
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed || VaoHandle == 0 || VboHandle == 0)
            throw new ObjectDisposedException(nameof(Geometry));
    }

    private static void CheckOpenGlError(string operation)
    {
        ErrorCode error = GL.GetError();
        if (error != ErrorCode.NoError)
            throw new InvalidOperationException($"OpenGL error during {operation}: {error}");
    }
}
