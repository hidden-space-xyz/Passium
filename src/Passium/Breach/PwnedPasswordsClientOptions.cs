namespace Passium.Breach;

/// <summary>Configuration for <see cref="PwnedPasswordsClient"/>.</summary>
public sealed class PwnedPasswordsClientOptions
{
    /// <summary>The public Pwned Passwords API endpoint.</summary>
    public static readonly Uri DefaultBaseAddress = new("https://api.pwnedpasswords.com/", UriKind.Absolute);

    /// <summary>
    /// Gets the HTTPS base address of the range API. Override it to use a self-hosted mirror that implements
    /// the same <c>range/{prefix}</c> contract. Plain HTTP is rejected.
    /// </summary>
    public Uri BaseAddress { get; init; } = DefaultBaseAddress;

    /// <summary>Gets the total time allowed for one lookup. Defaults to 5 seconds; allowed range 1 to 60 seconds.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets the maximum response size in bytes. Defaults to 1 MiB; allowed range 64 KiB to 16 MiB.</summary>
    public int MaxResponseBytes { get; init; } = 1024 * 1024;

    /// <summary>Gets the User-Agent sent to the service, which asks clients to identify themselves.</summary>
    public string UserAgent { get; init; } = "Passium/1.0";

    /// <summary>
    /// Gets a value indicating whether the client created by <see cref="PwnedPasswordsClient"/> checks certificate
    /// revocation online. Defaults to <see langword="true"/>. Ignored when an <see cref="HttpClient"/> is supplied.
    /// </summary>
    public bool CheckCertificateRevocation { get; init; } = true;

    internal void Validate(string paramName)
    {
        if (BaseAddress is null)
        {
            throw new ArgumentException("BaseAddress must not be null.", paramName);
        }
        if (!BaseAddress.IsAbsoluteUri
            || !string.Equals(BaseAddress.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !string.IsNullOrEmpty(BaseAddress.UserInfo)
            || !string.IsNullOrEmpty(BaseAddress.Query)
            || !string.IsNullOrEmpty(BaseAddress.Fragment)
            || !BaseAddress.AbsolutePath.EndsWith('/'))
        {
            throw new ArgumentException("BaseAddress: The base address must be an absolute HTTPS URI ending with '/', without credentials, query or fragment.", paramName);
        }

        if (Timeout < TimeSpan.FromSeconds(1) || Timeout > TimeSpan.FromSeconds(60))
        {
            throw new ArgumentOutOfRangeException(paramName, Timeout, "Timeout: Must be between 1 and 60 seconds.");
        }

        if (MaxResponseBytes is < 64 * 1024 or > 16 * 1024 * 1024)
        {
            throw new ArgumentOutOfRangeException(paramName, MaxResponseBytes, "MaxResponseBytes: Must be between 64 KiB and 16 MiB.");
        }

        if (string.IsNullOrWhiteSpace(UserAgent))
        {
            throw new ArgumentException("UserAgent must not be empty.", paramName);
        }
        if (UserAgent.Length > 256 || UserAgent.Any(c => c < 0x20 || c > 0x7E))
        {
            throw new ArgumentException("UserAgent: The User-Agent must contain at most 256 printable ASCII characters.", paramName);
        }
    }
}
