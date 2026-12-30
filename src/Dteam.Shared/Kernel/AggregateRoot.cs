namespace Dteam.Shared.Kernel;

/// <summary>
/// Base class for domain aggregate roots that raise and track domain events.
/// </summary>
/// <typeparam name="TId">The strongly-typed identifier type.</typeparam>
public abstract class AggregateRoot<TId> : Entity<TId>, IHasDomainEvents
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>Initializes a new aggregate root with the specified identifier.</summary>
    /// <param name="id">The aggregate identifier.</param>
    protected AggregateRoot(TId id)
        : base(id)
    {
    }

    /// <summary>Initializes a new aggregate root for ORM materialization.</summary>
    protected AggregateRoot()
    {
    }

    /// <summary>Gets the read-only collection of domain events raised by this aggregate.</summary>
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>Records a domain event to be dispatched after persistence.</summary>
    /// <param name="domainEvent">The domain event to raise.</param>
    protected void RaiseDomainEvent(IDomainEvent domainEvent) =>
        _domainEvents.Add(domainEvent);

    /// <summary>Clears all pending domain events from this aggregate.</summary>
    public void ClearDomainEvents() =>
        _domainEvents.Clear();
}
