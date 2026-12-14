using Dteam.Visualization.Domain;

namespace Dteam.Visualization.Application;

internal interface ITelemetryRepository
{
    Task BulkInsertAsync(IReadOnlyCollection<TelemetrySignal> signals, CancellationToken ct = default);
    Task<IReadOnlyList<TelemetrySignal>> GetByEquipmentAsync(
        Guid equipmentUnitId,
        bool latestOnly = false,
        int limit = 100,
        CancellationToken ct = default);
}
