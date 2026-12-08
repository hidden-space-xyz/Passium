using Passium.Internal;

namespace Passium;

/// <summary>
/// A password held in a pinned buffer that is overwritten with zeros when the instance is disposed or, if it is never
/// disposed, finalized. It plays the role of <see cref="System.Security.SecureString"/>, which Microsoft no longer
/// recommends for new .NET code, while letting the characters be read as a span without creating a
/// <see cref="string"/> that cannot be erased.
/// </summary>
/// <remarks>
/// Dispose the instance as soon as the password is no longer needed, ideally with a <c>using</c> declaration.
/// <see cref="ToString()"/> never returns the password. Instances are not thread-safe.
/// </remarks>
public sealed class SecurePassword : IDisposable
{
    private readonly SensitiveBuffer<char> _buffer;
    private bool _disposed;

    internal SecurePassword(int length)
    {
        _buffer = new SensitiveBuffer<char>(length);
    }

    /// <summary>Finalizes the instance, zeroing the password if it was not disposed.</summary>
    ~SecurePassword()
    {
        Dispose(disposing: false);
    }

    /// <summary>Gets the number of characters in the password.</summary>
    /// <exception cref="ObjectDisposedException">The instance has been disposed.</exception>
    public int Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _buffer.Length;
        }
    }

    internal Span<char> Characters => _buffer.Span;

    /// <summary>
    /// Returns the password characters without copying them. The span is valid until the instance is disposed, after
    /// which its memory contains only zeros.
    /// </summary>
    /// <returns>The password characters.</returns>
    /// <exception cref="ObjectDisposedException">The instance has been disposed.</exception>
    public ReadOnlySpan<char> AsSpan()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _buffer.Span;
    }

    /// <summary>Returns the name of the type, never the password.</summary>
    /// <returns>The full name of <see cref="SecurePassword"/>.</returns>
    public override string ToString() => typeof(SecurePassword).FullName!;

    /// <summary>Overwrites the password with zeros and releases it.</summary>
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        _disposed = true;
        _buffer?.Dispose();
    }
}
