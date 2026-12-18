using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;

namespace ZollAusfuhr.Application.Tests.Fakes;

internal sealed class InMemoryGlobalSettingsRepository(Result<StoredDocument<GlobalSettings>> loadResult) : IGlobalSettingsRepository
{
    public Task<Result<StoredDocument<GlobalSettings>>> LoadAsync(CancellationToken cancellationToken) =>
        Task.FromResult(loadResult);

    public Task<Result<long>> SaveAsync(GlobalSettings settings, long expectedRevision, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
