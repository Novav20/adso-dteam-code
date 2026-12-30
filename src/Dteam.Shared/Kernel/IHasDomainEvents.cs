namespace Dteam.Shared.Kernel;

/// <summary>
/// Exposes pending domain events on an aggregate root for post-persistence dispatch.
/// </summary>
public interface IHasDomainEvents
{
    /// <summary>Gets the read-only collection of pending domain events.</summary>
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    /// <summary>Clears all pending domain events.</summary>
    void ClearDomainEvents();
}
