namespace ZollAusfuhr.Application.Ports;

/// <summary>Tells whether a folder named in the settings of a tenant is there.</summary>
public interface IFolderProbe
{
    /// <summary>
    /// Tells whether the folder exists and can be reached now. A share that is offline can take a while to answer, so this must not be called
    /// on the thread of a window.
    /// </summary>
    /// <param name="folderPattern">The folder; <c>%DOCUMENTS%</c> and <c>%TENANT%</c> are replaced.</param>
    /// <param name="tenantId">The tenant code for <c>%TENANT%</c>.</param>
    /// <returns><see langword="false"/> if there is no such folder, it cannot be reached, or the text is no usable folder.</returns>
    bool FolderExists(string folderPattern, string tenantId);
}
