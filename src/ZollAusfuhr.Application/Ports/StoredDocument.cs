using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Ports;

/// <summary>A configuration document as loaded from storage.</summary>
/// <typeparam name="T">The domain type of the document.</typeparam>
/// <param name="Value">The document content.</param>
/// <param name="Revision">The revision read; pass it back when saving to detect concurrent changes.</param>
/// <param name="StorageIssues">Findings of the storage layer (e.g. a referenced file is missing).</param>
public sealed record StoredDocument<T>(T Value, long Revision, IReadOnlyList<ValidationIssue> StorageIssues);
