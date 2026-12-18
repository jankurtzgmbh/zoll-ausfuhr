using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tests.Fakes;

internal sealed class InMemoryTenantRepository : ITenantRepository
{
    public Dictionary<TenantId, Tenant> Tenants { get; } = [];

    public Dictionary<TenantId, OperationError> Broken { get; } = [];

    public OperationError? ListError { get; set; }

    public Task<Result<IReadOnlyList<TenantId>>> ListAsync(CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<TenantId>> result = ListError is null
            ? Result.Ok<IReadOnlyList<TenantId>>([.. Tenants.Keys.Concat(Broken.Keys).OrderBy(i => i.Value, StringComparer.Ordinal)])
            : ListError;
        return Task.FromResult(result);
    }

    public Task<Result<StoredDocument<Tenant>>> LoadAsync(TenantId id, CancellationToken cancellationToken)
    {
        Result<StoredDocument<Tenant>> result = Broken.TryGetValue(id, out var error)
            ? error
            : Tenants.TryGetValue(id, out var tenant)
                ? new StoredDocument<Tenant>(tenant, 1, [])
                : OperationError.Create(ErrorKind.NotFound, StorageMessageKeys.NotFound, id.Value);
        return Task.FromResult(result);
    }

    public Task<Result<long>> SaveAsync(Tenant tenant, long expectedRevision, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
