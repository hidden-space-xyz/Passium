using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Passium.Internal;

internal sealed class SensitiveBuffer<T> : IDisposable
    where T : unmanaged
{
    private T[]? _array;
    private int _length;

    public SensitiveBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        _array = GC.AllocateArray<T>(Math.Max(capacity, 1), pinned: true);
        _length = capacity;
    }

    public int Capacity => Array.Length;

    public int Length
    {
        get => _length;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, Capacity);
            _length = value;
        }
    }

    public Span<T> Span => Array.AsSpan(0, _length);

    public Memory<T> Memory => Array.AsMemory(0, _length);

    public Span<T> FullSpan => Array.AsSpan();

    private T[] Array => _array ?? throw new ObjectDisposedException(nameof(SensitiveBuffer<T>));

    public void Dispose()
    {
        T[]? array = _array;
        if (array is not null)
        {
            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(array.AsSpan()));
            _array = null;
            _length = 0;
        }
    }
}
