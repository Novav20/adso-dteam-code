using Dteam.Shared.Kernel;
using Dteam.Shared.Results;

namespace Dteam.Taxonomy.Domain;

internal sealed class EquipmentClass : Entity<Guid>
{
    public const int ClassNameMaxLength = 120;
    public const int DescriptionMaxLength = 255;
    public const int ManufacturerStandardMaxLength = 120;

    private EquipmentClass()
    {
    }

    private EquipmentClass(
        Guid id,
        string className,
        string? description,
        string? manufacturerStandard)
        : base(id)
    {
        ClassName = className;
        Description = description;
        ManufacturerStandard = manufacturerStandard;
    }

    public string ClassName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string? ManufacturerStandard { get; private set; }

    public static Result<EquipmentClass> Create(
        string className,
        string? description = null,
        string? manufacturerStandard = null)
    {
        Result validation = Validate(className, description, manufacturerStandard);
        if (validation.IsFailure)
        {
            return Result.Failure<EquipmentClass>(validation.Error!);
        }

        return Result.Success(
            new EquipmentClass(
                Guid.CreateVersion7(),
                className.Trim(),
                string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                string.IsNullOrWhiteSpace(manufacturerStandard) ? null : manufacturerStandard.Trim()));
    }

    public Result Update(
        string className,
        string? description = null,
        string? manufacturerStandard = null)
    {
        Result validation = Validate(className, description, manufacturerStandard);
        if (validation.IsFailure)
        {
            return validation;
        }

        ClassName = className.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        ManufacturerStandard = string.IsNullOrWhiteSpace(manufacturerStandard) ? null : manufacturerStandard.Trim();
        return Result.Success();
    }

    private static Result Validate(
        string className,
        string? description,
        string? manufacturerStandard)
    {
        if (string.IsNullOrWhiteSpace(className))
        {
            return Result.Failure(TaxonomyErrors.ClassNameRequired);
        }

        if (className.Trim().Length > ClassNameMaxLength)
        {
            return Result.Failure(TaxonomyErrors.ClassNameTooLong);
        }

        if (description is not null && description.Trim().Length > DescriptionMaxLength)
        {
            return Result.Failure(TaxonomyErrors.DescriptionTooLong);
        }

        if (manufacturerStandard is not null && manufacturerStandard.Trim().Length > ManufacturerStandardMaxLength)
        {
            return Result.Failure(TaxonomyErrors.StandardTooLong);
        }

        return Result.Success();
    }
}
