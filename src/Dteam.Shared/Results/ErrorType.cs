namespace Dteam.Shared.Results;

/// <summary>
/// Categorizes domain and application errors for HTTP and UI mapping.
/// </summary>
public enum ErrorType
{
    /// <summary>No error.</summary>
    None = 0,

    /// <summary>Input or domain validation failure.</summary>
    Validation = 1,

    /// <summary>Requested resource was not found.</summary>
    NotFound = 2,

    /// <summary>Operation conflicts with current state or uniqueness constraints.</summary>
    Conflict = 3,

    /// <summary>Caller is not authenticated.</summary>
    Unauthorized = 4,

    /// <summary>Caller lacks permission for the operation.</summary>
    Forbidden = 5,

    /// <summary>Unexpected or internal failure.</summary>
    Failure = 6
}
