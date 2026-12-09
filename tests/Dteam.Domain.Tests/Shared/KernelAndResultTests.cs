using Dteam.Shared.Kernel;
using Dteam.Shared.Results;
using Shouldly;

namespace Dteam.Domain.Tests.Shared;

public sealed class KernelAndResultTests
{
    private sealed record SampleEvent(Guid EventId, DateTimeOffset OccurredOnUtc) : IDomainEvent;

    private sealed class SampleAggregate : AggregateRoot<Guid>
    {
        public SampleAggregate(Guid id) : base(id) { }

        public void Trigger() => RaiseDomainEvent(new SampleEvent(Guid.NewGuid(), DateTimeOffset.UtcNow));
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
    public void AggregateRoot_ShouldAccumulateAndClearDomainEvents()
    {
        var agg = new SampleAggregate(Guid.CreateVersion7());
        agg.Trigger();
        agg.DomainEvents.Count.ShouldBe(1);

        agg.ClearDomainEvents();
        agg.DomainEvents.ShouldBeEmpty();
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
    public void Result_ShouldExposeValueOnSuccessAndThrowOnFailure()
    {
        Result<int> ok = 42;
        ok.IsSuccess.ShouldBeTrue();
        ok.Value.ShouldBe(42);

        var err = Error.Validation("TAX.LOCATION.EMPTY", "Name is required.");
        Result<int> fail = err;
        fail.IsFailure.ShouldBeTrue();
        fail.Error.ShouldBe(err);
        Should.Throw<InvalidOperationException>(() => _ = fail.Value);
    }
}
