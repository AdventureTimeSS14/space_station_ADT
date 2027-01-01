using System.Linq;
using System.Text.RegularExpressions;
using Content.Shared.Chat;

namespace Content.Client.ADT.Chat;

/// <summary>
/// Разбор пользовательских замен "триггер=эмоут" и их применение к сообщению.
/// </summary>
public static class CustomEmoteParser
{
    private const char Separator = '=';

    public const int MaxValueLength = 1000; // chat.max_message_length

    private static readonly char[] ChannelPrefixes =
    {
        SharedChatSystem.RadioCommonPrefix,
        SharedChatSystem.RadioChannelPrefix,
        SharedChatSystem.RadioChannelAltPrefix,
        SharedChatSystem.LocalPrefix,
    };

    /// <summary>
    /// Только форма строки, без проверок: то, что игрок написал, всегда сохраняется на диск.
    /// </summary>
    public static List<(string Trigger, string Emote)> SplitEntries(string raw)
    {
        var parsed = new List<(string Trigger, string Emote)>();

        foreach (var line in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var sep = line.IndexOf(Separator);
            if (sep <= 0)
                continue;

            var trigger = line[..sep].Trim();
            var emote = line[(sep + 1)..].Trim();

            if (trigger.Length == 0 || emote.Length == 0)
                continue;

            parsed.Add((trigger, emote));
        }

        return parsed;
    }

    public static List<(string Trigger, string Emote)> ParseEntries(string raw)
    {
        var parsed = new List<(string Trigger, string Emote)>();

        foreach (var entry in SplitEntries(raw))
        {
            if (entry.Emote.Length > MaxValueLength || Array.IndexOf(ChannelPrefixes, entry.Emote[0]) >= 0)
                continue;

            parsed.Add(entry);
        }

        return parsed;
    }

    public static List<(Regex Regex, string Value)> Parse(string raw, IReadOnlySet<string>? skip = null)
    {
        var result = new List<(Regex, string)>();
        var parsed = ParseEntries(raw);

        parsed.Sort((a, b) => b.Trigger.Length.CompareTo(a.Trigger.Length));

        foreach (var (trigger, value) in parsed)
        {
            if (skip != null && skip.Contains(trigger))
                continue;

            result.Add((BuildTriggerRegex(trigger), value));
        }

        return result;
    }

    /// <summary>
    /// Все автозамены складываются в одно выражение, текст проходится один раз.
    /// </summary>
    public static (Regex? Regex, Dictionary<string, string> Values) BuildReplacements(
        string raw,
        IReadOnlySet<string>? skip = null)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (trigger, value) in ParseEntries(raw))
        {
            if (skip == null || !skip.Contains(trigger))
                values[trigger] = value;
        }

        if (values.Count == 0)
            return (null, values);

        var triggers = values.Keys.ToList();
        triggers.Sort((a, b) => b.Length.CompareTo(a.Length));

        var pattern = string.Join('|', triggers.Select(Regex.Escape));

        return (
            new Regex(
                $@"(?<![\p{{L}}\p{{N}}])(?:{pattern})(?![\p{{L}}\p{{N}}])",
                RegexOptions.IgnoreCase),
            values);
    }

    public static string ApplyReplacements(
        Regex regex,
        IReadOnlyDictionary<string, string> values,
        string text,
        int start)
    {
        if (start >= text.Length)
            return text;

        return text[..start] + regex.Replace(
            text[start..],
            match => values.TryGetValue(match.Value, out var value) ? value : match.Value);
    }

    public static HashSet<string> FindConflicts(string emotes, string replacements)
    {
        var triggers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var conflicts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (trigger, _) in ParseEntries(emotes))
        {
            triggers.Add(trigger);
        }

        foreach (var (trigger, _) in ParseEntries(replacements))
        {
            if (triggers.Contains(trigger))
                conflicts.Add(trigger);
        }

        return conflicts;
    }

    public static int CountInvalidLines(string raw)
    {
        return raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length
            - ParseEntries(raw).Count;
    }

    public static int CountConflictLines(string raw, IReadOnlySet<string> conflicts)
    {
        var count = 0;

        foreach (var (trigger, _) in ParseEntries(raw))
        {
            if (conflicts.Contains(trigger))
                count++;
        }

        return count;
    }

    public static Regex BuildTriggerRegex(string trigger)
    {
        var escaped = Regex.Escape(trigger);
        var notRepeat = $"(?!{Regex.Escape(trigger[0].ToString())})";

        return new Regex(
            $@"\s{escaped}{notRepeat}(?=\p{{P}}|\s|$)|^{escaped}{notRepeat}(?:\p{{P}}|(?=\s|$))",
            RegexOptions.RightToLeft | RegexOptions.IgnoreCase);
    }

    public static int BodyStart(ChatSelectChannel channel, string text)
    {
        if (text.Length == 0)
            return 0;

        if (channel == ChatSelectChannel.Radio)
        {
            return text[0] is SharedChatSystem.RadioChannelPrefix or SharedChatSystem.RadioChannelAltPrefix
                ? Math.Min(2, text.Length)
                : 1;
        }

        if (channel == ChatSelectChannel.Local && text[0] == SharedChatSystem.LocalPrefix)
            return 1;

        return 0;
    }

    public static bool TryApply(
        IReadOnlyList<(Regex Regex, string Value)> entries,
        string text,
        out string cleaned,
        out string? emote)
    {
        emote = null;
        cleaned = text;

        var lastIndex = -1;

        foreach (var (regex, candidate) in entries)
        {
            var match = regex.Match(text);

            if (!match.Success)
                continue;

            if (match.Index > lastIndex)
            {
                lastIndex = match.Index;
                emote = candidate;
            }

            cleaned = regex.Replace(cleaned, string.Empty);
        }

        cleaned = cleaned.Trim();
        return emote is not null;
    }
}
