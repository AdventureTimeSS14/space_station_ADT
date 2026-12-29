using System.Text.RegularExpressions;
using Content.Shared.Chat;

namespace Content.Client.ADT.Chat;

/// <summary>
/// Разбор пользовательских замен "триггер=эмоут" и их применение к сообщению.
/// </summary>
public static class CustomEmoteParser
{
    private const char Separator = '=';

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

            if (trigger.Length == 0 || emote.Length == 0)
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

    /// <summary>
    /// Триггеры, заданные и в эмоутах, и в автозаменах: автозамена сработала бы первой и съела бы эмоут,
    /// поэтому такой триггер считается ошибочным в обоих списках и не применяется нигде.
    /// </summary>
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
        var bad = 0;

        foreach (var line in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var sep = line.IndexOf(Separator);

            if (sep <= 0 || sep == line.Length - 1 || line[(sep + 1)..].Trim().Length == 0)
                bad++;
        }

        return bad;
    }

    public static Regex BuildTriggerRegex(string trigger)
    {
        var escaped = Regex.Escape(trigger);
        var notRepeat = $"(?!{Regex.Escape(trigger[0].ToString())})";

        return new Regex(
            $@"\s{escaped}{notRepeat}(?=\p{{P}}|\s|$)|^{escaped}{notRepeat}(?:\p{{P}}|(?=\s|$))",
            RegexOptions.RightToLeft | RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// В отличие от <see cref="BuildTriggerRegex"/> не съедает соседние пробелы и знаки препинания:
    /// триггер подменяется на месте.
    /// </summary>
    public static Regex BuildReplacementRegex(string trigger)
    {
        return new Regex(
            $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(trigger)}(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// Префикс канала остаётся в тексте для Рядом и Радио, поэтому автозамены к нему не применяются:
    /// иначе короткий триггер съест ключ канала.
    /// </summary>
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

    public static string ApplyReplacements(
        IReadOnlyList<(Regex Regex, string Value)> entries,
        string text,
        int start = 0)
    {
        if (entries.Count == 0 || start >= text.Length)
            return text;

        var prefix = text[..start];
        var body = text[start..];

        foreach (var (regex, value) in entries)
        {
            body = regex.Replace(body, value.Replace("$", "$$"));
        }

        return prefix + body;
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
