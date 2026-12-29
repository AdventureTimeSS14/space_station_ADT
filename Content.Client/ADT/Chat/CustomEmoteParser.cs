using System.Text.RegularExpressions;
using Content.Shared.Chat;

namespace Content.Client.ADT.Chat;

/// <summary>
/// Разбор пользовательских замен "триггер=эмоут" и их применение к сообщению.
/// </summary>
public static class CustomEmoteParser
{
    private const char Separator = '=';

    private static readonly char[] ChatPrefixes =
    {
        SharedChatSystem.RadioCommonPrefix,
        SharedChatSystem.RadioChannelPrefix,
        SharedChatSystem.RadioChannelAltPrefix,
        SharedChatSystem.LocalPrefix,
        SharedChatSystem.ConsolePrefix,
        SharedChatSystem.DeadPrefix,
        SharedChatSystem.LOOCPrefix,
        SharedChatSystem.OOCPrefix,
        SharedChatSystem.EmotesPrefix,
        SharedChatSystem.EmotesAltPrefix,
        SharedChatSystem.AdminPrefix,
        SharedChatSystem.WhisperPrefix,
    };

    public static List<(string Trigger, string Emote)> ParseEntries(string raw)
    {
        var parsed = new List<(string Trigger, string Emote)>();

        foreach (var line in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var sep = line.IndexOf(Separator);
            if (sep <= 0 || sep == line.Length - 1)
                continue;

            var trigger = line[..sep].Trim();
            var emote = line[(sep + 1)..].Trim();

            if (trigger.Length == 0 || emote.Length == 0 || Array.IndexOf(ChatPrefixes, emote[0]) >= 0)
                continue;

            parsed.Add((trigger, emote));
        }

        return parsed;
    }

    public static List<(Regex Regex, string Value)> Parse(string raw, IReadOnlySet<string>? skip = null)
    {
        return Build(raw, BuildTriggerRegex, skip);
    }

    public static List<(Regex Regex, string Value)> ParseReplacements(string raw, IReadOnlySet<string>? skip = null)
    {
        return Build(raw, BuildReplacementRegex, skip);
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

    private static List<(Regex Regex, string Value)> Build(string raw, Func<string, Regex> build, IReadOnlySet<string>? skip)
    {
        var result = new List<(Regex, string)>();
        var parsed = ParseEntries(raw);

        parsed.Sort((a, b) => b.Trigger.Length.CompareTo(a.Trigger.Length));

        foreach (var (trigger, value) in parsed)
        {
            if (skip != null && skip.Contains(trigger))
                continue;

            result.Add((build(trigger), value));
        }

        return result;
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

    public static Regex BuildReplacementRegex(string trigger)
    {
        return new Regex(
            $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(trigger)}(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase);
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

    public static bool TryApplyReplacements(
        IReadOnlyList<(Regex Regex, string Value)> entries,
        string text,
        int start,
        int maxLength,
        out string result)
    {
        result = text;

        if (entries.Count == 0 || start >= text.Length)
            return true;

        var prefix = text[..start];
        var body = text[start..];

        foreach (var (regex, value) in entries)
        {
            var length = prefix.Length + body.Length;

            foreach (var match in regex.EnumerateMatches(body))
            {
                length += value.Length - match.Length;
            }

            if (length > maxLength)
                return false;

            body = regex.Replace(body, value.Replace("$", "$$"));
        }

        result = prefix + body;
        return true;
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
