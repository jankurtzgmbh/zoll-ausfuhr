using System.Reflection;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Tests;

/// <summary>Finds every <see cref="IssueDefinition"/> declared in the domain assembly.</summary>
internal static class IssueCatalog
{
    public static IEnumerable<IssueDefinition> Definitions() =>
        AssemblyReference.Assembly.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.FieldType == typeof(IssueDefinition))
            .Select(f => (IssueDefinition)f.GetValue(null)!);
}
