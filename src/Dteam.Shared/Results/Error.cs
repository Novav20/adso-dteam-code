namespace Dteam.Shared.Results;

/// <summary>
/// Canonical domain/application error using <c>&lt;MODULE&gt;.&lt;ENTITY&gt;.&lt;RULE&gt;</c> codes.
/// </summary>
/// <param name="Code">Canonical error code.</param>
/// <param name="Description">Human-readable description of the error.</param>
/// <param name="Type">Category of the error.</param>
public sealed record Error(string Code, string Description, ErrorType Type)
{
    /// <summary>Represents the absence of an error.</summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.None);

    /// <summary>Creates a validation error.</summary>
    /// <param name="code">Canonical error code.</param>
    /// <param name="description">Human-readable error description.</param>
    /// <returns>A validation <see cref="Error"/>.</returns>
    public static Error Validation(string code, string description) =>
        new(code, description, ErrorType.Validation);

    /// <summary>Creates a not-found error.</summary>
    /// <param name="code">Canonical error code.</param>
    /// <param name="description">Human-readable error description.</param>
    /// <returns>A not-found <see cref="Error"/>.</returns>
    public static Error NotFound(string code, string description) =>
        new(code, description, ErrorType.NotFound);

    /// <summary>Creates a conflict error.</summary>
    /// <param name="code">Canonical error code.</param>
    /// <param name="description">Human-readable error description.</param>
    /// <returns>A conflict <see cref="Error"/>.</returns>
    public static Error Conflict(string code, string description) =>
        new(code, description, ErrorType.Conflict);

    /// <summary>Creates an unauthorized error.</summary>
    /// <param name="code">Canonical error code.</param>
    /// <param name="description">Human-readable error description.</param>
    /// <returns>An unauthorized <see cref="Error"/>.</returns>
    public static Error Unauthorized(string code, string description) =>
        new(code, description, ErrorType.Unauthorized);

    /// <summary>Creates a forbidden error.</summary>
    /// <param name="code">Canonical error code.</param>
    /// <param name="description">Human-readable error description.</param>
    /// <returns>A forbidden <see cref="Error"/>.</returns>
    public static Error Forbidden(string code, string description) =>
        new(code, description, ErrorType.Forbidden);

    /// <summary>Creates a general failure error.</summary>
    /// <param name="code">Canonical error code.</param>
    /// <param name="description">Human-readable error description.</param>
    /// <returns>A failure <see cref="Error"/>.</returns>
    public static Error Failure(string code, string description) =>
        new(code, description, ErrorType.Failure);
}
