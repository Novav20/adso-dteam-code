using Dteam.Shared.Results;
using Dteam.Taxonomy.Domain;

namespace Dteam.Taxonomy.Application;

internal interface IEquipmentClassRepository
{
    Task<IReadOnlyList<EquipmentClass>> ListAsync(CancellationToken ct = default);
    Task<EquipmentClass?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsByClassNameAsync(string className, Guid? excludeId = null, CancellationToken ct = default);
    void Add(EquipmentClass entity);
    void Remove(EquipmentClass entity);
    Task<Result> SaveChangesAsync(string classNameForConflict, CancellationToken ct = default);
}
