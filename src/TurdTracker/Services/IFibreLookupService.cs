using TurdTracker.Models;

namespace TurdTracker.Services;

public interface IFibreLookupService
{
    Task<List<FibreSearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default);
}
