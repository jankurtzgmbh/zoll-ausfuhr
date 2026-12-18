using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Turns a declaration into the file that is handed to the customs software.</summary>
public interface IDeclarationSerializer
{
    /// <summary>Creates the file content and its name; the content is checked against the target format before it is returned.</summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="createdAt">The local time of the export (part of the file name).</param>
    /// <returns>The file, or an error if the content does not conform to the target format.</returns>
    Result<SerializedDeclaration> Serialize(ExportDeclaration declaration, DateTime createdAt);
}

/// <summary>A declaration as a file.</summary>
/// <param name="FileName">The file name without a folder.</param>
/// <param name="Content">The bytes of the file.</param>
/// <param name="Reference">The reference of the declaration that the file holds.</param>
public sealed record SerializedDeclaration(string FileName, byte[] Content, string Reference);
