using System.Diagnostics.Contracts;
using System.Text;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.RichText;

/// <summary>
///
/// </summary>
public static class MarkupSanitizer
{
    public static readonly IReadOnlySet<string> LabelTags = new HashSet<string>
    {
        "bold",
        "italic",
        "bolditalic",
        "color",
        "mono",
    };

    [Pure]
    public static string SanitizeLabel(string text)
    {
        return Sanitize(text, LabelTags);
    }

    [Pure]
    public static string Sanitize(string text, IReadOnlySet<string> allowedTags)
    {
        var message = FormattedMessage.FromMarkupPermissive(text);

        var sb = new StringBuilder(text.Length);
        var open = new List<string>();
        foreach (var node in message.Nodes)
        {
            if (node.Name == null)
            {
                sb.Append(node);
                continue;
            }

            if (!allowedTags.Contains(node.Name))
                continue;

            if (!node.Closing)
            {
                open.Add(node.Name);
                sb.Append(node);
                continue;
            }

            var index = open.LastIndexOf(node.Name);
            if (index < 0)
                continue;

            for (var i = open.Count - 1; i >= index; i--)
            {
                AppendClosing(sb, open[i]);
            }

            open.RemoveRange(index, open.Count - index);
        }

        for (var i = open.Count - 1; i >= 0; i--)
        {
            AppendClosing(sb, open[i]);
        }

        return sb.ToString();
    }

    private static void AppendClosing(StringBuilder sb, string name)
    {
        sb.Append("[/");
        sb.Append(name);
        sb.Append(']');
    }
}
