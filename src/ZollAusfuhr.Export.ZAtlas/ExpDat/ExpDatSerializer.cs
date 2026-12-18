using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Export.ZAtlas.ExpDat;

/// <summary>Creates the <c>E_EXP_DAT</c> file of a declaration and checks it against the schema before it is handed on (threat T3).</summary>
public sealed class ExpDatSerializer : IDeclarationSerializer
{
    /// <inheritdoc/>
    public Result<SerializedDeclaration> Serialize(ExportDeclaration declaration, DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        var content = ExpDatWriter.Write(declaration);
        var problems = ExpDatSchema.Validate(content);
        if (problems.Count > 0)
        {
            return new OperationError(ErrorKind.Invalid, ExportMessageKeys.SchemaViolation, [problems[0]]) { Detail = string.Join('\n', problems) };
        }

        return new SerializedDeclaration(ExpDatFileName.For(declaration.Reference, createdAt), content, declaration.Reference);
    }
}
