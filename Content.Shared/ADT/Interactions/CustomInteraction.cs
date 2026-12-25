using System.Globalization;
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
    private static readonly Regex HtmlTag = new(@"</?[A-Za-z][\w:-]*(?:\s[^<>]*)?/?>");

    [DataField] public string Id = string.Empty;
    [DataField] public string Name = string.Empty;
    [DataField] public string Message = string.Empty;
    [DataField] public SocialScope Scope;
    [DataField] public SocialRequirement User;
    [DataField] public SocialRequirement Target;
    [DataField] public List<string> Sounds = new();

    [NonSerialized] private string[]? _variants;
    [NonSerialized] private string? _revision;

    public static string[] SplitVariants(string message) =>
        message.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public string[] Variants() => _variants ??= SplitVariants(Message);

    public bool Matches(CustomInteraction other) => ReferenceEquals(this, other) ||
        Id == other.Id && Name == other.Name && Message == other.Message && Scope == other.Scope &&
        User == other.User && Target == other.Target && Sounds.SequenceEqual(other.Sounds);

    public bool Sanitize(SocialSoundSystem catalogue)
    {
        if (!Guid.TryParseExact(Id, "N", out var id) || id == Guid.Empty || !Enum.IsDefined(Scope))
            return false;

        Id = id.ToString("N");
        Name = Clean(Name, MaxNameLength);
        Message = Clean(Message, MaxMessageLength);
        _variants = SplitVariants(Message);
        _revision = null;
        if (HasTarget(Message))
            Scope = SocialScope.Others;
        User &= ValidRequirements;
        Target &= ValidRequirements;
        Sounds = CleanSounds(Sounds, catalogue);
        return Name.Length != 0 && _variants.Length != 0;
    }

    public string Revision()
    {
        if (_revision != null)
            return _revision;

        var hash = Fnv128.Create();
        hash.AddString(Id);
        hash.AddString(Name);
        hash.AddString(Message);
        hash.AddByte((byte) Scope);
        hash.AddByte((byte) User);
        hash.AddByte((byte) Target);
        hash.AddUInt32((uint) Sounds.Count);
        foreach (var sound in Sounds)
            hash.AddString(sound);

        _revision = hash.Finish();
        return _revision;
    }

    private struct Fnv128
    {
        private const ulong BasisHigh = 0x6C62272E07BB0142UL;
        private const ulong BasisLow = 0x62B821756295C58DUL;
        private const ulong PrimeHigh = 0x0000000001000000UL;
        private const ulong PrimeLow = 0x000000000000013BUL;

        private ulong _high;
        private ulong _low;

        public static Fnv128 Create() => new() { _high = BasisHigh, _low = BasisLow };

        public void AddString(string value)
        {
            AddUInt32((uint) value.Length);
            foreach (var c in value)
            {
                AddByte((byte) c);
                AddByte((byte) (c >> 8));
            }
        }

        public void AddUInt32(uint value)
        {
            AddByte((byte) value);
            AddByte((byte) (value >> 8));
            AddByte((byte) (value >> 16));
            AddByte((byte) (value >> 24));
        }

        public void AddByte(byte value)
        {
            unchecked
            {
                var low = _low ^ value;
                var carry = Math.BigMul(low, PrimeLow, out var product);
                _high = _high * PrimeLow + low * PrimeHigh + carry;
                _low = product;
            }
        }

        public readonly string Finish() =>
            _high.ToString("X16", CultureInfo.InvariantCulture) +
            _low.ToString("X16", CultureInfo.InvariantCulture);
    }

    internal static List<string> CleanSounds(List<string>? sounds, SocialSoundSystem catalogue) =>
        (sounds ?? []).Take(MaxSounds).Where(sound => !string.IsNullOrEmpty(sound) && catalogue.GetSound(sound) != null)
            .Distinct().ToList();

    internal static string Clean(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var text = new StringBuilder(maxLength);
        foreach (var c in value.AsSpan(0, Math.Min(value.Length, maxLength)))
        {
            if (!char.IsControl(c))
                text.Append(c);
        }

        if (text.Length > 0 && char.IsHighSurrogate(text[^1]))
            text.Remove(text.Length - 1, 1);
        return HtmlTag.Replace(text.ToString(), string.Empty).Trim();
    }

    public static bool HasTarget(string message) => TargetPattern.IsMatch(message);

    public static bool HasUser(string message) => UserPattern.IsMatch(message);

    public static string Format(string variant, string user, string target) =>
        Participants.Replace(variant, match =>
            match.ValueSpan.Equals(TargetToken, StringComparison.OrdinalIgnoreCase) ? target : user);
}
