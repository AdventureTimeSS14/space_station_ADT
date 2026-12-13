using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Interactions;

[Serializable, NetSerializable, DataDefinition]
public sealed partial class CustomInteraction
{
    public const int MaxNameLength = 100;
    public const int MaxMessageLength = 500;
    public const int MaxSounds = 16;
    public const SocialRequirement ValidRequirements = SocialRequirement.Hands | SocialRequirement.Mouth |
        SocialRequirement.Tail | SocialRequirement.Wings | SocialRequirement.Telekinesis;

    public const string UserToken = "USER";
    public const string TargetToken = "TARGET";
    private const RegexOptions ParticipantOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex UserPattern = new($@"\b{UserToken}\b", ParticipantOptions);
    private static readonly Regex TargetPattern = new($@"\b{TargetToken}\b", ParticipantOptions);
    private static readonly Regex Participants = new($@"\b(?:{UserToken}|{TargetToken})\b", ParticipantOptions);

    [DataField] public string Id = string.Empty;
    [DataField] public string Name = string.Empty;
    [DataField] public string Message = string.Empty;
    [DataField] public SocialScope Scope;
    [DataField] public SocialRequirement User;
    [DataField] public SocialRequirement Target;
    [DataField] public int Range = 1;
    [DataField] public List<string> Sounds = new();

    [NonSerialized] private string[]? _variants;

    public static string[] SplitVariants(string message) =>
        message.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public string[] Variants() => _variants ??= SplitVariants(Message);

    public bool Matches(CustomInteraction other) => ReferenceEquals(this, other) ||
        Id == other.Id && Name == other.Name && Message == other.Message && Scope == other.Scope &&
        Range == other.Range && User == other.User && Target == other.Target && Sounds.SequenceEqual(other.Sounds);

    public bool Sanitize(SocialSoundSystem catalogue, SocialPanelPrototype rules)
    {
        if (!Guid.TryParseExact(Id, "N", out var id) || id == Guid.Empty || !Enum.IsDefined(Scope))
            return false;

        Id = id.ToString("N");
        Name = Clean(Name, MaxNameLength);
        Message = Clean(Message, MaxMessageLength);
        _variants = SplitVariants(Message);
        if (HasTarget(Message))
            Scope = SocialScope.Others;
        User &= ValidRequirements;
        Target &= ValidRequirements;
        Range = Math.Clamp(Range, 1, rules.MaxRange(User, Target));
        Sounds = CleanSounds(Sounds, catalogue);
        return Name.Length != 0 && _variants.Length != 0;
    }

    internal static List<string> CleanSounds(List<string>? sounds, SocialSoundSystem catalogue) =>
        (sounds ?? []).Take(MaxSounds).Where(sound => !string.IsNullOrEmpty(sound) && catalogue.GetSound(sound) != null)
            .Distinct().ToList();

    internal static string Clean(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var text = new StringBuilder(maxLength);
        var tag = false;
        foreach (var c in value.AsSpan(0, Math.Min(value.Length, maxLength)))
        {
            if (c == '<')
                tag = true;
            else if (c == '>')
                tag = false;
            else if (!tag && !char.IsControl(c))
                text.Append(c);
        }

        if (text.Length > 0 && char.IsHighSurrogate(text[^1]))
            text.Remove(text.Length - 1, 1);
        return text.ToString().Trim();
    }

    public static bool HasTarget(string message) => TargetPattern.IsMatch(message);

    public static bool HasUser(string message) => UserPattern.IsMatch(message);

    public static string Format(string variant, string user, string target) =>
        Participants.Replace(variant, match =>
            match.ValueSpan.Equals(TargetToken, StringComparison.OrdinalIgnoreCase) ? target : user);
}
