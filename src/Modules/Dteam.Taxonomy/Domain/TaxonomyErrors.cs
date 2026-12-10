using Dteam.Shared.Results;

namespace Dteam.Taxonomy.Domain;

internal static class TaxonomyErrors
{
    public static readonly Error ClassNameRequired = Error.Validation(
        "TAX.EQUIPMENT_CLASS.CLASS_NAME_REQUIRED",
        "Equipment class name is required.");

    public static readonly Error ClassNameTooLong = Error.Validation(
        "TAX.EQUIPMENT_CLASS.CLASS_NAME_TOO_LONG",
        $"Equipment class name must not exceed {EquipmentClass.ClassNameMaxLength} characters.");

    public static readonly Error DescriptionTooLong = Error.Validation(
        "TAX.EQUIPMENT_CLASS.DESCRIPTION_TOO_LONG",
        $"Description must not exceed {EquipmentClass.DescriptionMaxLength} characters.");

    public static readonly Error StandardTooLong = Error.Validation(
        "TAX.EQUIPMENT_CLASS.STANDARD_TOO_LONG",
        $"Manufacturer standard must not exceed {EquipmentClass.ManufacturerStandardMaxLength} characters.");

    public static Error NotFound(Guid id) => Error.NotFound(
        "TAX.EQUIPMENT_CLASS.NOT_FOUND",
        $"Equipment class '{id}' was not found.");

    public static Error DuplicateClassName(string className) => Error.Conflict(
        "TAX.EQUIPMENT_CLASS.DUPLICATE_CLASS_NAME",
        $"Equipment class '{className}' already exists.");
}
