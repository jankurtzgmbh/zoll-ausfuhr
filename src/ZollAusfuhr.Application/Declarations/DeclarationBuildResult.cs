using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>The outcome of putting a declaration together.</summary>
/// <param name="Declaration">The declaration, or <see langword="null"/> if a finding of severity error prevents it.</param>
/// <param name="Issues">The findings (<c>EXP001</c> and following), in the order they were found.</param>
public sealed record DeclarationBuildResult(ExportDeclaration? Declaration, IReadOnlyList<ValidationIssue> Issues);
