using System.Globalization;
using System.Resources;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Messages;

/// <summary>Turns message keys of issues and errors into German texts (Messages.resx).</summary>
public sealed class MessageCatalog
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private readonly ResourceManager _resources =
        new("ZollAusfuhr.Application.Messages.Messages", typeof(MessageCatalog).Assembly);

    /// <summary>Determines whether a text exists for a key.</summary>
    /// <param name="messageKey">The message key.</param>
    /// <returns><see langword="true"/> if the catalogue contains the key.</returns>
    public bool Contains(string messageKey) => _resources.GetString(messageKey, German) is not null;

    /// <summary>Formats the German text of a validation issue.</summary>
    /// <param name="issue">The issue.</param>
    /// <returns>The text.</returns>
    public string Format(ValidationIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return Format(issue.MessageKey, issue.Arguments);
    }

    /// <summary>Formats the German text of an operation error.</summary>
    /// <param name="error">The error.</param>
    /// <returns>The text.</returns>
    public string Format(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return Format(error.MessageKey, error.Arguments);
    }

    /// <summary>
    /// Formats a message. An unknown key is a programming error that tests catch; at run time the key itself
    /// is shown instead of failing, so that the user still sees which check failed.
    /// </summary>
    private string Format(string messageKey, IReadOnlyList<object> arguments)
    {
        var template = _resources.GetString(messageKey, German);
        if (template is null)
        {
            return messageKey;
        }

        try
        {
            return string.Format(German, template, [.. arguments]);
        }
        catch (FormatException)
        {
            // Too few arguments for the placeholders: show the text without values rather than failing.
            return template;
        }
    }
}
