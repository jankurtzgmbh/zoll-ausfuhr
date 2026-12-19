using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Storage.Json.Files;

namespace ZollAusfuhr.Storage.Json;

/// <summary>The logo of a tenant, a file inside <c>&lt;root&gt;/tenants/&lt;ID&gt;/</c>.</summary>
public sealed class JsonTenantLogoSource : ITenantLogoSource
{
    private readonly ConfigurationPaths _paths;

    /// <summary>Initializes a new instance of the <see cref="JsonTenantLogoSource"/> class.</summary>
    /// <param name="options">The storage options.</param>
    public JsonTenantLogoSource(JsonStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _paths = new ConfigurationPaths(options.ConfigRoot);
    }

    /// <inheritdoc/>
    public async Task<Result<byte[]?>> ReadAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        if (string.IsNullOrWhiteSpace(tenant.Logo))
        {
            return Result.Ok<byte[]?>(null);
        }

        // The name is checked to stay inside the tenant folder (threat T2); the message shows the name as configured.
        var path = _paths.FileInTenantFolder(tenant.Id, tenant.Logo);
        if (path is null || !File.Exists(path))
        {
            return OperationError.Create(ErrorKind.NotFound, StorageMessageKeys.NotFound, tenant.Logo);
        }

        try
        {
            var length = new FileInfo(path).Length;
            if (length > ITenantLogoSource.MaxBytes)
            {
                return OperationError.Create(ErrorKind.TooLarge, StorageMessageKeys.TooLarge, tenant.Logo, ITenantLogoSource.MaxBytes);
            }

            return Result.Ok<byte[]?>(await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, tenant.Logo) with { Detail = exception.Message };
        }
    }
}
