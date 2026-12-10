using Dteam.Taxonomy.Application;
using Dteam.Taxonomy.Domain;
using Microsoft.EntityFrameworkCore;

namespace Dteam.Taxonomy.Infrastructure;

internal sealed class EquipmentClassRepository(TaxonomyDbContext db) : IEquipmentClassRepository
{
    public async Task<IReadOnlyList<EquipmentClass>> ListAsync(CancellationToken ct = default)
    {
        return await db.EquipmentClasses
            .AsNoTracking()
            .OrderBy(e => e.ClassName)
            .ToListAsync(ct);
    }

    public Task<EquipmentClass?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return db.EquipmentClasses.FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public Task<bool> ExistsByClassNameAsync(string className, Guid? excludeId = null, CancellationToken ct = default)
    {
        return excludeId is null
            ? db.EquipmentClasses.AnyAsync(e => e.ClassName == className, ct)
            : db.EquipmentClasses.AnyAsync(e => e.Id != excludeId && e.ClassName == className, ct);
    }

    public void Add(EquipmentClass entity) => db.EquipmentClasses.Add(entity);

    public void Remove(EquipmentClass entity) => db.EquipmentClasses.Remove(entity);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
