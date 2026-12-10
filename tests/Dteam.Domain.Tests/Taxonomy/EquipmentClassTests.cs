using Dteam.Contracts.Enums;
using Dteam.Shared.Results;
using Dteam.Taxonomy.Domain;
using Shouldly;

namespace Dteam.Domain.Tests.Taxonomy;

public sealed class EquipmentClassTests
{
    [Fact]
    public void Create_WithValidData_ShouldSucceed_AndTrimFields()
    {
        Result<EquipmentClass> result = EquipmentClass.Create(
            "  Centrifugal Pump  ",
            "  API 610 process pump  ",
            "  API 610  ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldNotBe(Guid.Empty);
        result.Value.ClassName.ShouldBe("Centrifugal Pump");
        result.Value.Description.ShouldBe("API 610 process pump");
        result.Value.ManufacturerStandard.ShouldBe("API 610");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyClassName_ShouldFailValidation(string className)
    {
        Result<EquipmentClass> result = EquipmentClass.Create(className);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Code.ShouldBe(TaxonomyErrors.ClassNameRequired.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Create_WithClassNameExceedingMaxLength_ShouldFailValidation()
    {
        string tooLong = new('A', EquipmentClass.ClassNameMaxLength + 1);
        Result<EquipmentClass> result = EquipmentClass.Create(tooLong);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Code.ShouldBe(TaxonomyErrors.ClassNameTooLong.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Create_WithDescriptionExceedingMaxLength_ShouldFailValidation()
    {
        string tooLong = new('D', EquipmentClass.DescriptionMaxLength + 1);
        Result<EquipmentClass> result = EquipmentClass.Create("Pump", tooLong);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Code.ShouldBe(TaxonomyErrors.DescriptionTooLong.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Create_WithManufacturerStandardExceedingMaxLength_ShouldFailValidation()
    {
        string tooLong = new('S', EquipmentClass.ManufacturerStandardMaxLength + 1);
        Result<EquipmentClass> result = EquipmentClass.Create("Pump", null, tooLong);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Code.ShouldBe(TaxonomyErrors.StandardTooLong.Code);
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Update_WithValidData_ShouldMutateEntity()
    {
        EquipmentClass entity = EquipmentClass.Create("Pump").Value!;
        Result update = entity.Update("Positive Displacement Pump", "Updated", "API 674");

        update.IsSuccess.ShouldBeTrue();
        entity.ClassName.ShouldBe("Positive Displacement Pump");
        entity.Description.ShouldBe("Updated");
        entity.ManufacturerStandard.ShouldBe("API 674");
    }

    [Fact]
    public void Update_WithInvalidClassName_ShouldFailAndPreserveOriginalState()
    {
        EquipmentClass entity = EquipmentClass.Create("Original Pump", "Desc", "API 610").Value!;
        Result update = entity.Update("   ");

        update.IsFailure.ShouldBeTrue();
        update.Error!.Code.ShouldBe(TaxonomyErrors.ClassNameRequired.Code);
        entity.ClassName.ShouldBe("Original Pump");
    }

    [Fact]
    public void EnumWireExtensions_ShouldRoundTrip_UsingFrozenDictionaryCache()
    {
        EquipmentUnitHealthStatus sample = Enum.GetValues<EquipmentUnitHealthStatus>()[0];
        string wire = sample.ToWireString();
        EquipmentUnitHealthStatus parsed = EnumWireExtensions.ParseWireString<EquipmentUnitHealthStatus>(wire);

        wire.ShouldNotBeNullOrWhiteSpace();
        parsed.ShouldBe(sample);
    }
}
