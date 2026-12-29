using Dteam.Contracts.Enums;
using Dteam.Shared.Kernel;
using Dteam.Shared.Results;
using Shouldly;

namespace Dteam.Domain.Tests.Shared;

public sealed class KernelAndResultTests
{
    private sealed record SampleEvent(Guid EventId, DateTimeOffset OccurredOnUtc) : IDomainEvent;

    private sealed class SampleAggregate : AggregateRoot<Guid>
    {
        public SampleAggregate(Guid id) : base(id)
        {
        }

        public void Trigger() => RaiseDomainEvent(new SampleEvent(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    private sealed class SampleEntity : Entity<Guid>
    {
        public SampleEntity(Guid id) : base(id)
        {
        }
    }

    private sealed class SampleValueObject(string code, int level) : ValueObject
    {
        protected override IEnumerable<object?> GetEqualityComponents()
        {
            yield return code;
            yield return level;
        }
    }

    [Fact]
    public void Entity_ShouldNotEqualAnotherTransientEntityWithDefaultId()
    {
        var a = new SampleEntity(Guid.Empty);
        var b = new SampleEntity(Guid.Empty);
        SampleEntity sameRef = a;

        a.Equals(b).ShouldBeFalse();
        (a == b).ShouldBeFalse();
        a.Equals(sameRef).ShouldBeTrue();
    }

    [Fact]
    public void Entity_ShouldCompareEqualWhenIdsMatchAndNonDefault()
    {
        var id = Guid.CreateVersion7();
        var a = new SampleEntity(id);
        var b = new SampleEntity(id);

        (a == b).ShouldBeTrue();
        a.GetHashCode().ShouldBe(b.GetHashCode());
    }

    [Fact]
    public void AggregateRoot_ShouldImplementIHasDomainEventsAndClearEvents()
    {
        var agg = new SampleAggregate(Guid.CreateVersion7());
        IHasDomainEvents hasEvents = agg;

        agg.Trigger();
        hasEvents.DomainEvents.Count.ShouldBe(1);

        hasEvents.ClearDomainEvents();
        hasEvents.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void ValueObject_ShouldCompareByStructuralEquality()
    {
        var a = new SampleValueObject("PUMP", 6);
        var b = new SampleValueObject("PUMP", 6);
        var c = new SampleValueObject("VALVE", 6);

        (a == b).ShouldBeTrue();
        (a != c).ShouldBeTrue();
    }

    [Fact]
    public void Result_ShouldEnforceInvariantsAndSupportMatch()
    {
        var ok = Result.Success();
        ok.IsSuccess.ShouldBeTrue();
        ok.Error.ShouldBe(Error.None);

        Result<int> typedOk = 42;
        typedOk.Match(v => v * 2, _ => -1).ShouldBe(84);

        var err = Error.Validation("TAX.LOCATION.EMPTY", "Name is required.");
        Result<int> fail = err;
        fail.IsFailure.ShouldBeTrue();
        fail.Match(_ => 0, e => e.Code.Length).ShouldBe(err.Code.Length);
        Should.Throw<InvalidOperationException>(() => _ = fail.Value);
    }

    [Fact]
    public void EnumWireExtensions_ShouldRoundTripPascalCaseAndWireString()
    {
        EquipmentUnitHealthStatus status = EquipmentUnitHealthStatus.SeriousButStable;
        status.ToWireString().ShouldBe("SERIOUS_BUT_STABLE");
        EnumWireExtensions.ParseWireString<EquipmentUnitHealthStatus>("SERIOUS_BUT_STABLE").ShouldBe(status);
    }
}
