using Dteam.Contracts.Taxonomy;
using Dteam.Shared.Results;
using Dteam.Taxonomy.Domain;

namespace Dteam.Taxonomy.Application;

internal sealed class EquipmentClassService(IEquipmentClassRepository repository)
{
    public async Task<IReadOnlyList<EquipmentClassDto>> ListAsync(CancellationToken ct = default)
    {
        IReadOnlyList<EquipmentClass> items = await repository.ListAsync(ct);
        return [.. items.Select(ToDto)];
    }

    public async Task<Result<EquipmentClassDto>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        EquipmentClass? entity = await repository.GetByIdAsync(id, ct);
        return entity is null
            ? Result.Failure<EquipmentClassDto>(TaxonomyErrors.NotFound(id))
            : Result.Success(ToDto(entity));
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
            return Result.Failure<EquipmentClassDto>(TaxonomyErrors.DuplicateClassName(entity.ClassName));
        }

        repository.Add(entity);
        Result saved = await repository.SaveChangesAsync(entity.ClassName, ct);
        return saved.IsFailure
            ? Result.Failure<EquipmentClassDto>(saved.Error!)
            : Result.Success(ToDto(entity));
    }

    public async Task<Result<EquipmentClassDto>> UpdateAsync(
        Guid id,
        UpdateEquipmentClassRequest request,
        CancellationToken ct = default)
    {
        EquipmentClass? entity = await repository.GetByIdAsync(id, ct);
        if (entity is null)
        {
            return Result.Failure<EquipmentClassDto>(TaxonomyErrors.NotFound(id));
        }

        Result updated = entity.Update(request.ClassName, request.Description, request.ManufacturerStandard);
        if (updated.IsFailure)
        {
            return Result.Failure<EquipmentClassDto>(updated.Error!);
        }

        if (await repository.ExistsByClassNameAsync(entity.ClassName, excludeId: id, ct: ct))
        {
            return Result.Failure<EquipmentClassDto>(TaxonomyErrors.DuplicateClassName(entity.ClassName));
        }

        Result saved = await repository.SaveChangesAsync(entity.ClassName, ct);
        return saved.IsFailure
            ? Result.Failure<EquipmentClassDto>(saved.Error!)
            : Result.Success(ToDto(entity));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        EquipmentClass? entity = await repository.GetByIdAsync(id, ct);
        if (entity is null)
        {
            return Result.Failure(TaxonomyErrors.NotFound(id));
        }

        repository.Remove(entity);
        return await repository.SaveChangesAsync(entity.ClassName, ct);
    }

    private static EquipmentClassDto ToDto(EquipmentClass entity) =>
        new(entity.Id, entity.ClassName, entity.Description, entity.ManufacturerStandard);
}
