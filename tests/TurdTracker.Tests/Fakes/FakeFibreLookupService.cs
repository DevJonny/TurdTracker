using TurdTracker.Models;
using TurdTracker.Services;

namespace TurdTracker.Tests.Fakes;

public class FakeFibreLookupService : IFibreLookupService
{
    public List<FibreSearchResult> Results { get; set; } = [];
    public Exception? ExceptionToThrow { get; set; }
    public List<string> Queries { get; } = [];

    public Task<List<FibreSearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        Queries.Add(query);
        if (ExceptionToThrow != null)
            throw ExceptionToThrow;

        return Task.FromResult(Results.ToList());
    }
}
