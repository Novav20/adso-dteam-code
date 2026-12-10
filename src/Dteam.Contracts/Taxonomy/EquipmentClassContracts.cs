namespace Dteam.Contracts.Taxonomy;

public sealed record EquipmentClassDto(
    Guid Id,
    string ClassName,
    string? Description,
    string? ManufacturerStandard);

public sealed record CreateEquipmentClassRequest(
    string ClassName,
    string? Description,
    string? ManufacturerStandard);

public sealed record UpdateEquipmentClassRequest(
    string ClassName,
    string? Description,
    string? ManufacturerStandard);
