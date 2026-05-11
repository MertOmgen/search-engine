namespace SearchEngine.Domain.Providers;

/// <summary>
/// Represents an external content provider configuration.
/// </summary>
public sealed class Provider
{
    private Provider()
    {
        Name = string.Empty;
        Code = string.Empty;
        BaseUrl = string.Empty;
    }

    /// <summary>Creates a provider configuration.</summary>
    public Provider(string name, string code, string baseUrl, bool isActive = true)
    {
        Id = Guid.NewGuid();
        Name = name;
        Code = code;
        BaseUrl = baseUrl;
        IsActive = isActive;
    }

    /// <summary>Gets the provider identifier.</summary>
    public Guid Id { get; private set; }

    /// <summary>Gets the provider display name.</summary>
    public string Name { get; private set; }

    /// <summary>Gets the provider code used for client selection.</summary>
    public string Code { get; private set; }

    /// <summary>Gets the provider base URL.</summary>
    public string BaseUrl { get; private set; }

    /// <summary>Gets a value indicating whether this provider should be synchronized.</summary>
    public bool IsActive { get; private set; }
}
