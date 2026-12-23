using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Stores declaration files in the output folder of a tenant.</summary>
public interface IDeclarationFileStore : IFolderProbe
{
    /// <summary>
    /// Writes a new file: first into a temporary file, then moved to its name. An existing file is never replaced, and the
    /// result must stay inside the folder (threat T2).
    /// </summary>
    /// <param name="folderPattern">The output folder of the tenant; <c>%DOCUMENTS%</c> and <c>%TENANT%</c> are replaced. It must resolve to a full path and is created if needed.</param>
    /// <param name="tenantId">The tenant code for <c>%TENANT%</c>.</param>
    /// <param name="fileName">The file name without a folder.</param>
    /// <param name="content">The content.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The full path of the file, or an error.</returns>
    Task<Result<string>> SaveNewAsync(string folderPattern, string tenantId, string fileName, byte[] content, CancellationToken cancellationToken);

    /// <summary>
    /// Writes several new files as one unit: all are written into temporary files first, and only if that worked for every file
    /// are they moved to their names. If anything fails, the files already named are taken back, last first, and the error is
    /// <c>Export_WriteFailed</c>. An existing file is never replaced. A file that cannot be removed gives <c>Export_RollbackFailed</c>;
    /// a file that is no longer there when it is taken back (picked up by another program) gives <c>Export_RollbackFileGone</c>, and
    /// the files written before it are kept. A copy that would lie next to a file with <see cref="NewFile.PickedUp"/> although its folder
    /// has another path gives <c>Export_FolderShared</c> before any file has its name. The folder of a file with
    /// <see cref="NewFile.PickedUp"/> is never created: if it is missing the error is <c>Export_ImportFolderMissing</c> and nothing is written.
    /// </summary>
    /// <param name="files">The files; each into its own folder, with the same rules as <see cref="SaveNewAsync"/>.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The full paths in the order of <paramref name="files"/>, or an error.</returns>
    Task<Result<IReadOnlyList<string>>> SaveAllNewAsync(IReadOnlyList<NewFile> files, CancellationToken cancellationToken);

    /// <summary>
    /// Tells whether a file of that name is in the folder, for example a declaration file that the customs software has not picked
    /// up yet. A folder or name that cannot be used counts as no file.
    /// </summary>
    /// <param name="folderPattern">The folder; <c>%DOCUMENTS%</c> and <c>%TENANT%</c> are replaced.</param>
    /// <param name="tenantId">The tenant code for <c>%TENANT%</c>.</param>
    /// <param name="fileName">The file name without a folder.</param>
    /// <returns><see langword="true"/> if the file exists.</returns>
    bool Exists(string folderPattern, string tenantId, string fileName);

    /// <summary>
    /// Tells whether a file is in the folder, with a third answer: <see cref="FilePresence.Unknown"/> if that cannot be told (the folder
    /// is not reachable, for example a network share that is offline, or access is denied). Only <see cref="FilePresence.Absent"/> says
    /// that the folder was reachable and the file is not in it.
    /// </summary>
    /// <param name="folderPattern">The folder; <c>%DOCUMENTS%</c> and <c>%TENANT%</c> are replaced (a full path without them is used as it is).</param>
    /// <param name="tenantId">The tenant code for <c>%TENANT%</c>.</param>
    /// <param name="fileName">The file name without a folder.</param>
    /// <returns>Whether the file is there, is not there, or cannot be told.</returns>
    FilePresence Probe(string folderPattern, string tenantId, string fileName);

    /// <summary>
    /// Tells whether a folder is on a drive of this computer, so that another computer means another folder by the same path. A share
    /// (by its path or by a drive letter) is not.
    /// </summary>
    /// <param name="folderPattern">The folder; <c>%DOCUMENTS%</c> and <c>%TENANT%</c> are replaced.</param>
    /// <param name="tenantId">The tenant code for <c>%TENANT%</c>.</param>
    /// <returns><see langword="true"/> for a local drive; <see langword="false"/> for a share or a folder that cannot be used.</returns>
    bool IsOnLocalDrive(string folderPattern, string tenantId);

    /// <summary>Resolves the output folder of a tenant to the full path that a file written now would get.</summary>
    /// <param name="folderPattern">The folder; <c>%DOCUMENTS%</c> and <c>%TENANT%</c> are replaced.</param>
    /// <param name="tenantId">The tenant code for <c>%TENANT%</c>.</param>
    /// <returns>The full path, or <see langword="null"/> if the folder cannot be used.</returns>
    string? ResolveFolder(string folderPattern, string tenantId);

    /// <summary>Removes a file written by <see cref="SaveNewAsync"/>; used to undo a partly written export.</summary>
    /// <param name="path">The full path returned by <see cref="SaveNewAsync"/>.</param>
    void Remove(string path);
}

/// <summary>A file to be written by <see cref="IDeclarationFileStore.SaveAllNewAsync"/>.</summary>
/// <param name="FolderPattern">The output folder; <c>%DOCUMENTS%</c> and <c>%TENANT%</c> are replaced.</param>
/// <param name="TenantId">The tenant code for <c>%TENANT%</c>.</param>
/// <param name="FileName">The file name without a folder.</param>
/// <param name="Content">The content.</param>
/// <param name="MakeNameUnique">If the name is taken, <c>_2</c>, <c>_3</c>, … is put before the extension until a free name is found, instead of failing.</param>
/// <param name="NameFollows">The index of an earlier file of the batch whose final name (after <paramref name="MakeNameUnique"/>) this file takes, with its own extension: a companion that always carries the name of its main file. Its own name is ignored apart from the extension.</param>
/// <param name="NameSuffix">Put between the name of the main file and the extension of this file (only with <paramref name="NameFollows"/>).</param>
/// <param name="PickedUp">The customs software reads the folder of this file: no other file of the batch with the same extension may end up there, and the folder must exist.</param>
public sealed record NewFile(string FolderPattern, string TenantId, string FileName, byte[] Content, bool MakeNameUnique = false, int? NameFollows = null, string NameSuffix = "", bool PickedUp = false);

/// <summary>Whether a file is in a folder, as far as that can be told.</summary>
public enum FilePresence
{
    /// <summary>The folder was reachable and the file is not in it.</summary>
    Absent,

    /// <summary>The file is in the folder.</summary>
    Present,

    /// <summary>It cannot be told: the folder is not reachable or access is denied.</summary>
    Unknown,
}
