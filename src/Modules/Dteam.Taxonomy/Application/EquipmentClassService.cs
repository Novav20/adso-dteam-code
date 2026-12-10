using Dteam.Contracts.Taxonomy;
using Dteam.Shared.Results;
using Dteam.Taxonomy.Domain;

namespace Dteam.Taxonomy.Application;

internal sealed class EquipmentClassService(IEquipmentClassRepository repository)
{
    public async Task<IReadOnlyList<EquipmentClassDto>> ListAsync(CancellationToken ct = default)
    {
        IReadOnlyList<EquipmentClass> items = await repository.ListAsync(ct);
        return [.. items.Select(e => new EquipmentClassDto(e.Id, e.ClassName, e.Description, e.ManufacturerStandard))];
    }

    public async Task<Result<EquipmentClassDto>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        EquipmentClass? entity = await repository.GetByIdAsync(id, ct);
        return entity is null
            ? Result.Failure<EquipmentClassDto>(new Error(
                "TAX.EQUIPMENT_CLASS.NOT_FOUND",
                $"Equipment class '{id}' was not found.",
                ErrorType.NotFound))
            : Result.Success(new EquipmentClassDto(entity.Id, entity.ClassName, entity.Description, entity.ManufacturerStandard));
    }

    public async Task<Result<EquipmentClassDto>> CreateAsync(CreateEquipmentClassRequest request, CancellationToken ct = default)
    {
        Result<EquipmentClass> created = EquipmentClass.Create(
            request.ClassName,
            request.Description,
            request.ManufacturerStandard);

        if (created.IsFailure)
        {
            return Result.Failure<EquipmentClassDto>(created.Error!);
        }

        EquipmentClass entity = created.Value!;
        if (await repository.ExistsByClassNameAsync(entity.ClassName, ct: ct))
        {
            return Result.Failure<EquipmentClassDto>(new Error(
                "TAX.EQUIPMENT_CLASS.DUPLICATE_CLASS_NAME",
                $"Equipment class '{entity.ClassName}' already exists.",
                ErrorType.Conflict));
        }

        repository.Add(entity);
        await repository.SaveChangesAsync(ct);

        return Result.Success(
            new EquipmentClassDto(entity.Id, entity.ClassName, entity.Description, entity.ManufacturerStandard));
    }

    public async Task<Result<EquipmentClassDto>> UpdateAsync(
        Guid id,
        UpdateEquipmentClassRequest request,
        CancellationToken ct = default)
    {
        EquipmentClass? entity = await repository.GetByIdAsync(id, ct);
        if (entity is null)
        {
            return Result.Failure<EquipmentClassDto>(new Error(
                "TAX.EQUIPMENT_CLASS.NOT_FOUND",
                $"Equipment class '{id}' was not found.",
                ErrorType.NotFound));
        }

        Result updated = entity.Update(request.ClassName, request.Description, request.ManufacturerStandard);
        if (updated.IsFailure)
        {
            return Result.Failure<EquipmentClassDto>(updated.Error!);
        }

        if (await repository.ExistsByClassNameAsync(entity.ClassName, excludeId: id, ct: ct))
        {
            return Result.Failure<EquipmentClassDto>(new Error(
                "TAX.EQUIPMENT_CLASS.DUPLICATE_CLASS_NAME",
                $"Equipment class '{entity.ClassName}' already exists.",
                ErrorType.Conflict));
        }

        await repository.SaveChangesAsync(ct);
        return Result.Success(
            new EquipmentClassDto(entity.Id, entity.ClassName, entity.Description, entity.ManufacturerStandard));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        EquipmentClass? entity = await repository.GetByIdAsync(id, ct);
        if (entity is null)
        {
            return Result.Failure(new Error(
                "TAX.EQUIPMENT_CLASS.NOT_FOUND",
                $"Equipment class '{id}' was not found.",
                ErrorType.NotFound));
        }

        repository.Remove(entity);
        await repository.SaveChangesAsync(ct);
        return Result.Success();
    }
}
