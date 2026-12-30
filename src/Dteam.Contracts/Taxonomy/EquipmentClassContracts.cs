namespace Dteam.Contracts.Taxonomy;

/// <summary>
/// Data transfer object representing an ISO 14224 equipment class.
/// </summary>
/// <param name="Id">Unique identifier of the equipment class.</param>
/// <param name="ClassName">Canonical name of the equipment class.</param>
/// <param name="Description">Optional description of the equipment class.</param>
/// <param name="ManufacturerStandard">Optional manufacturer or industry standard reference.</param>
public sealed record EquipmentClassDto(
    Guid Id,
    string ClassName,
    string? Description,
    string? ManufacturerStandard);

/// <summary>
/// Request payload to create a new equipment class.
/// </summary>
/// <param name="ClassName">Canonical name of the equipment class.</param>
/// <param name="Description">Optional description of the equipment class.</param>
/// <param name="ManufacturerStandard">Optional manufacturer or industry standard reference.</param>
public sealed record CreateEquipmentClassRequest(
    string ClassName,
    string? Description,
    string? ManufacturerStandard);

/// <summary>
/// Request payload to update an existing equipment class.
/// </summary>
/// <param name="ClassName">Canonical name of the equipment class.</param>
/// <param name="Description">Optional description of the equipment class.</param>
/// <param name="ManufacturerStandard">Optional manufacturer or industry standard reference.</param>
public sealed record UpdateEquipmentClassRequest(
    string ClassName,
    string? Description,
    string? ManufacturerStandard);
