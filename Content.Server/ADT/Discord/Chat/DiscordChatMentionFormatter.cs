using System.Linq;
using System.Text;

namespace Content.Server.ADT.Discord.Chat;

public enum DiscordChatMentionAccess
{
    None,
    Mentions,
    Everyone,
}

public sealed record DiscordChatMentionUser(ulong Id, IReadOnlyList<string> Names, IReadOnlyList<ulong> RoleIds);

public sealed record DiscordChatMentionRole(ulong Id, string Name);

public sealed record DiscordChatMentionMessage(
    string Content,
    IReadOnlyList<ulong> UserIds,
    IReadOnlyList<ulong> RoleIds,
    bool Everyone);

public sealed class DiscordChatMentionSnapshot
{
    internal readonly record struct MentionTarget(ulong Id, bool IsRole);

    public static readonly DiscordChatMentionSnapshot Empty = Create([], []);

    private DiscordChatMentionSnapshot(
        IReadOnlyDictionary<ulong, DiscordChatMentionUser> users,
        IReadOnlyDictionary<string, MentionTarget[]> targets,
        IReadOnlyDictionary<string, MentionTarget[]> roleTargets,
        int maxNameLength)
    {
        Users = users;
        Targets = targets;
        RoleTargets = roleTargets;
        MaxNameLength = maxNameLength;
    }

    public IReadOnlyDictionary<ulong, DiscordChatMentionUser> Users { get; }
    internal IReadOnlyDictionary<string, MentionTarget[]> Targets { get; }
    internal IReadOnlyDictionary<string, MentionTarget[]> RoleTargets { get; }
    internal int MaxNameLength { get; }

    public static DiscordChatMentionSnapshot Create(
        IEnumerable<DiscordChatMentionUser> users,
        IEnumerable<DiscordChatMentionRole> roles,
        ulong everyoneRoleId = 0)
    {
        var userMap = users.ToDictionary(user => user.Id);
        var targetLists = new Dictionary<string, List<MentionTarget>>(StringComparer.OrdinalIgnoreCase);
        var roleTargetLists = new Dictionary<string, List<MentionTarget>>(StringComparer.OrdinalIgnoreCase);

        foreach (var user in userMap.Values)
        {
            foreach (var name in user.Names.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
                AddTarget(targetLists, name, new MentionTarget(user.Id, false));
        }

        foreach (var role in roles)
        {
            if (string.IsNullOrWhiteSpace(role.Name) ||
                role.Id == everyoneRoleId ||
                role.Name.Equals("@everyone", StringComparison.OrdinalIgnoreCase))
                continue;

            var target = new MentionTarget(role.Id, true);
            var name = role.Name.Trim();
            AddTarget(targetLists, name, target);
            AddTarget(roleTargetLists, name, target);
        }

        var targets = targetLists.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        var roleTargets = roleTargetLists.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        var maxNameLength = targets.Count == 0 ? 0 : targets.Keys.Max(name => name.Length);
        return new DiscordChatMentionSnapshot(userMap, targets, roleTargets, maxNameLength);
    }

    private static void AddTarget(Dictionary<string, List<MentionTarget>> targets, string name, MentionTarget target)
    {
        if (!targets.TryGetValue(name, out var list))
        {
            list = [];
            targets[name] = list;
        }

        if (!list.Contains(target))
            list.Add(target);
    }
}

public static class DiscordChatMentionFormatter
{
    public static DiscordChatMentionMessage Format(
        string message,
        DiscordChatMentionSnapshot snapshot,
        DiscordChatMentionAccess access)
    {
        if (access == DiscordChatMentionAccess.None)
            return new DiscordChatMentionMessage(Sanitize(message), [], [], false);

        var output = new StringBuilder(message.Length);
        var userIds = new HashSet<ulong>();
        var roleIds = new HashSet<ulong>();
        var everyone = false;

        for (var i = 0; i < message.Length; i++)
        {
            var character = message[i];
            if (character != '@')
            {
                AppendSanitized(output, character);
                continue;
            }

            var escaped = IsEscaped(message, i);
            if (escaped)
            {
                output.Append('@');
                continue;
            }

            var isEveryone = TryMatchKeyword(message, i, "everyone", out var keywordEnd);
            if (isEveryone || TryMatchKeyword(message, i, "here", out keywordEnd))
            {
                var keyword = isEveryone ? "everyone" : "here";
                if (access == DiscordChatMentionAccess.Everyone)
                {
                    output.Append('@').Append(keyword);
                    everyone = true;
                }
                else
                {
                    output.Append("\\@").Append(keyword);
                }

                i = keywordEnd - 1;
                continue;
            }

            if (TryResolve(message, i, snapshot, out var target, out var targetEnd))
            {
                if (target.IsRole)
                {
                    output.Append("<@&").Append(target.Id).Append('>');
                    roleIds.Add(target.Id);
                }
                else
                {
                    output.Append("<@").Append(target.Id).Append('>');
                    userIds.Add(target.Id);
                }

                i = targetEnd - 1;
            }
            else
            {
                output.Append("\\@");
            }
        }

        return new DiscordChatMentionMessage(output.ToString(), userIds.ToArray(), roleIds.ToArray(), everyone);
    }

    private static bool TryResolve(
        string message,
        int atIndex,
        DiscordChatMentionSnapshot snapshot,
        out DiscordChatMentionSnapshot.MentionTarget target,
        out int targetEnd)
    {
        target = default;
        targetEnd = atIndex + 1;

        var roleOnly = atIndex + 1 < message.Length && message[atIndex + 1] == '&';
        var nameStart = atIndex + (roleOnly ? 2 : 1);
        if (nameStart >= message.Length)
            return false;

        var targets = roleOnly ? snapshot.RoleTargets : snapshot.Targets;
        var maxLength = Math.Min(snapshot.MaxNameLength, message.Length - nameStart);
        for (var length = maxLength; length > 0; length--)
        {
            if (!targets.TryGetValue(message.Substring(nameStart, length), out var candidates))
                continue;

            targetEnd = nameStart + length;
            if (targetEnd < message.Length && IsNameCharacter(message[targetEnd]))
                continue;

            target = candidates[0];
            for (var i = 1; i < candidates.Length; i++)
            {
                if (candidates[i] != target)
                    return false;
            }

            return true;
        }

        return false;
    }

    private static bool IsEscaped(string message, int index)
    {
        var slashes = 0;
        for (var i = index - 1; i >= 0 && message[i] == '\\'; i--)
            slashes++;
        return slashes % 2 != 0;
    }

    private static bool TryMatchKeyword(string message, int atIndex, string keyword, out int end)
    {
        end = atIndex + 1 + keyword.Length;
        if (end > message.Length || !message.AsSpan(atIndex + 1, keyword.Length).Equals(keyword, StringComparison.OrdinalIgnoreCase))
            return false;

        return end == message.Length || !IsNameCharacter(message[end]);
    }

    private static bool IsNameCharacter(char character)
    {
        return char.IsLetterOrDigit(character) || character == '_';
    }

    private static string Sanitize(string message)
    {
        var output = new StringBuilder(message.Length);
        foreach (var character in message)
            AppendSanitized(output, character);
        return output.ToString();
    }

    private static void AppendSanitized(StringBuilder output, char character)
    {
        switch (character)
        {
            case '@':
                output.Append("\\@");
                break;
            case '<':
                output.Append("\\<");
                break;
            case '/':
                output.Append("\\/");
                break;
            default:
                output.Append(character);
                break;
        }
    }
}
