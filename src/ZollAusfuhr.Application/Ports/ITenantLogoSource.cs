using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Reads the optional logo file of a tenant (<c>docs/ui-guidelines.md</c> 2.1). The logo is only shown on screen.</summary>
public interface ITenantLogoSource
{
    /// <summary>The largest logo file that is read, in bytes (1 MB). A larger file is not read at all.</summary>
    const int MaxBytes = 1024 * 1024;

    /// <summary>Reads the logo file of a tenant.</summary>
    /// <param name="tenant">The tenant; its <see cref="Tenant.Logo"/> names the file inside the tenant folder.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>
    /// The content of the file; <see langword="null"/> if the tenant has no logo; or an error if the file is missing, larger
    /// than <see cref="MaxBytes"/> (<see cref="ErrorKind.TooLarge"/>) or cannot be read.
    /// </returns>
    Task<Result<byte[]?>> ReadAsync(Tenant tenant, CancellationToken cancellationToken);
}
