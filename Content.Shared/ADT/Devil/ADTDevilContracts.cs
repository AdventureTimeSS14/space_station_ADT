using System.Linq;
using Content.Shared.ADT.Conjurer;
using Content.Shared.Body;
using Content.Shared.Eui;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Devil;

[Serializable, NetSerializable]
public enum DevilContractEffect : byte
{
    SummonItem,
    Flash,
    Stun,
    Burn,
    RestoreLeftHand,
    RestoreRightHand,
    Roleplay,
    Sparks,
    TeslaSparks,
    Exclamation,
    Hearts,
    GravityPulse,
    EmpVisual,
    VoidBlink,
    Bell,
    EtherealSound,
    Knockdown,
    SuperSlip,
    Electrocute,
    CreamPie,
    BackwardsSpeech,
    BodyChange,
    WhiteFlash,
    SmokeCloud,
    MouseForm,
    LizardForm,
    Silence,
    BloodHaste,
    ChronoSlow,
    ChronoEcho,
    Sparkle,
    MagicRumble,
    Love,
    Separation,
    Hatred,
    CancelContracts,
}

[Serializable, NetSerializable]
public enum DevilContractTrigger : byte
{
    Signing,
    Delay,
    Death,
    Damage,
}

[Serializable, NetSerializable]
public enum DevilContractEffectType : byte
{
    Spawn,
    Effect,
    Punishment,
    Change,
    Roleplay,
    Cancellation,
}

[Serializable, NetSerializable]
public enum DevilBodyChangeKind : byte
{
    Walk,
    Sprint,
    RestoreOrgan,
    Acceleration,
    Braking,
    WeightlessAcceleration,
    Hunger,
    Thirst,
    Bleeding,
    Clotting,
    HeatExchange,
    BluntDamage,
    SlashDamage,
    PiercingDamage,
    HeatDamage,
    ShockDamage,
    RadiationDamage,
    PoisonDamage,
    NightVision,
    ThermalVision,
    XrayVision,
}

[Prototype("adtDevilContractCard")]
public sealed partial class DevilContractCardPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public DevilContractEffectType Section;

    [DataField]
    public float Cost;

    [DataField]
    public float? Duration;

    [DataField]
    public SpriteSpecifier? Icon;

    [DataField]
    public EntProtoId? Visual;

    [DataField]
    public SoundSpecifier? Sound;
}

public static class DevilContractRules
{
    public const int MaxTerms = 8;
    public const int MaxDelaySeconds = 3600;
    public const int MaxDamage = 1000;
    public const int MaxRoleplayLength = 240;
    public const int MaxRoleplayTitle = 64;

    public static bool IsRelationship(DevilContractEffect effect)
    {
        return effect is DevilContractEffect.Love or DevilContractEffect.Separation or DevilContractEffect.Hatred;
    }

    public static bool TryGetCard(IPrototypeManager prototypes, DevilContractEffect effect, out DevilContractCardPrototype card)
    {
        if (prototypes.TryIndex<DevilContractCardPrototype>(effect.ToString(), out var found))
        {
            card = found;
            return true;
        }

        card = default!;
        return false;
    }

    public static string EffectName(DevilContractEffect effect)
    {
        return Loc.GetString($"adt-devil-effect-{effect.ToString().ToLowerInvariant()}");
    }
}

[Serializable, NetSerializable]
public readonly record struct DevilBodyChange(DevilBodyChangeKind Kind, int Amount, int Minutes, string? Organ = null);

public static class DevilBodyChanges
{
    public static readonly int[] Durations = { 5, 10, 15, 20, 25, 30, 35, 40, 0 };

    public static readonly int[] Steps = Enumerable.Range(-10, 21).Where(step => step != 0).Select(step => step * 5).ToArray();

    public static readonly string[] Groups = { "all", "movement", "organs", "temperature", "metabolism", "blood", "senses", "resistance" };

    public static readonly ProtoId<OrganCategoryPrototype>[] Organs =
    {
        "ArmLeft",
        "ArmRight",
        "HandLeft",
        "HandRight",
        "LegLeft",
        "LegRight",
        "FootLeft",
        "FootRight",
        "Eyes",
        "Ears",
        "Tongue",
        "Lungs",
        "Heart",
        "Stomach",
        "Liver",
        "Kidneys",
    };

    private static readonly Dictionary<DevilBodyChangeKind, (string Group, decimal Factor)> Modifiers = new()
    {
        [DevilBodyChangeKind.Acceleration] = ("movement", 1m),
        [DevilBodyChangeKind.Braking] = ("movement", 1m),
        [DevilBodyChangeKind.WeightlessAcceleration] = ("movement", 1m),
        [DevilBodyChangeKind.Hunger] = ("metabolism", 1m),
        [DevilBodyChangeKind.Thirst] = ("metabolism", 1m),
        [DevilBodyChangeKind.Bleeding] = ("blood", 1.5m),
        [DevilBodyChangeKind.Clotting] = ("blood", 1.5m),
        [DevilBodyChangeKind.HeatExchange] = ("temperature", 1m),
        [DevilBodyChangeKind.BluntDamage] = ("resistance", 2m),
        [DevilBodyChangeKind.SlashDamage] = ("resistance", 2m),
        [DevilBodyChangeKind.PiercingDamage] = ("resistance", 2m),
        [DevilBodyChangeKind.HeatDamage] = ("resistance", 2m),
        [DevilBodyChangeKind.ShockDamage] = ("resistance", 2m),
        [DevilBodyChangeKind.RadiationDamage] = ("resistance", 2m),
        [DevilBodyChangeKind.PoisonDamage] = ("resistance", 2m),
    };

    public static bool IsModifier(DevilBodyChangeKind kind)
    {
        return Modifiers.ContainsKey(kind);
    }

    public static bool IsVision(DevilBodyChangeKind kind)
    {
        return kind is DevilBodyChangeKind.NightVision or DevilBodyChangeKind.ThermalVision or DevilBodyChangeKind.XrayVision;
    }

    public static bool HasAmount(DevilBodyChangeKind kind)
    {
        return IsModifier(kind) || kind is DevilBodyChangeKind.Walk or DevilBodyChangeKind.Sprint;
    }

    public static string Group(DevilBodyChangeKind kind)
    {
        if (Modifiers.TryGetValue(kind, out var modifier))
            return modifier.Group;

        if (kind == DevilBodyChangeKind.RestoreOrgan)
            return "organs";

        return IsVision(kind) ? "senses" : "movement";
    }

    public static bool IsValid(DevilBodyChange change)
    {
        if (!Enum.IsDefined(change.Kind))
            return false;

        if (change.Kind == DevilBodyChangeKind.RestoreOrgan)
        {
            return change.Amount == 0
                && change.Minutes == 0
                && change.Organ != null
                && Organs.Any(organ => organ.Id == change.Organ);
        }

        if (change.Organ != null || !Durations.Contains(change.Minutes))
            return false;

        return HasAmount(change.Kind) ? Steps.Contains(change.Amount) : change.Amount == 0;
    }

    public static decimal Price(DevilBodyChange change)
    {
        if (change.Kind == DevilBodyChangeKind.RestoreOrgan)
        {
            return change.Organ switch
            {
                "Heart" or "Lungs" => 3m,
                "Tongue" or "Ears" or "Eyes" => 1.5m,
                _ => 2m,
            };
        }

        var factor = Modifiers.TryGetValue(change.Kind, out var modifier) ? modifier.Factor : 1m;
        var value = change.Kind switch
        {
            DevilBodyChangeKind.NightVision => 1m,
            DevilBodyChangeKind.ThermalVision => 2m,
            DevilBodyChangeKind.XrayVision => 3m,
            _ => Math.Abs(change.Amount) / 20m * factor,
        };

        var duration = change.Minutes switch
        {
            0 => 3m,
            <= 10 => 0.4m + change.Minutes * 0.04m,
            <= 20 => 0.6m + change.Minutes * 0.02m,
            _ => 0.5m + change.Minutes * 0.025m,
        };

        return Math.Ceiling(value * duration * 10) / 10;
    }

    public static string CardName(DevilBodyChangeKind kind)
    {
        return Loc.GetString($"adt-devil-body-card-{kind.ToString().ToLowerInvariant()}");
    }

    public static string OrganName(string id)
    {
        return Loc.GetString($"adt-devil-body-organ-{id.ToLowerInvariant()}");
    }

    public static string FormatAmount(int amount)
    {
        return $"{amount:+0;-0;0}%";
    }

    public static string FormatDuration(int minutes)
    {
        return minutes == 0
            ? Loc.GetString("adt-devil-body-permanent")
            : Loc.GetString("adt-devil-body-duration", ("minutes", minutes));
    }

    public static string Describe(DevilBodyChange change)
    {
        if (change.Kind == DevilBodyChangeKind.RestoreOrgan)
            return Loc.GetString("adt-devil-body-restore", ("organ", OrganName(change.Organ!)));

        return Loc.GetString($"adt-devil-body-description-{(IsModifier(change.Kind) ? "modifier" : change.Kind.ToString().ToLowerInvariant())}",
            ("name", CardName(change.Kind)),
            ("amount", FormatAmount(change.Amount)),
            ("duration", FormatDuration(change.Minutes)));
    }
}

[Serializable, NetSerializable]
public readonly record struct DevilContractTarget(
    NetEntity Entity,
    string Name,
    bool CanOffer = false,
    string? PreviewPrototype = null,
    int PriceMultiplier = 1,
    string PriceReason = "");

[Serializable, NetSerializable]
public readonly record struct DevilContractChoice(
    DevilContractEffect Effect,
    NetEntity Target,
    DevilContractTrigger Trigger = DevilContractTrigger.Signing,
    int Threshold = 0,
    string? RoleplayText = null,
    string? ItemId = null,
    DevilBodyChange? BodyChange = null,
    string? RoleplayTitle = null,
    NetEntity? RelationshipTarget = null);

[Serializable, NetSerializable]
public readonly record struct DevilContractLine(string Description, string Cost);

[Serializable, NetSerializable]
public sealed class DevilContractState(
    string seller,
    string capacity,
    string total,
    string warning,
    DevilContractLine[] lines,
    DevilContractTarget[] targets,
    DevilContractTarget selectedSeller) : EuiStateBase
{
    public readonly string Seller = seller;
    public readonly string Capacity = capacity;
    public readonly string Total = total;
    public readonly string Warning = warning;
    public readonly DevilContractLine[] Lines = lines;
    public readonly DevilContractTarget[] Targets = targets;
    public readonly DevilContractTarget SelectedSeller = selectedSeller;
}

[Serializable, NetSerializable]
public sealed class DevilContractAdd(DevilContractChoice choice) : EuiMessageBase
{
    public readonly DevilContractChoice Choice = choice;
}

[Serializable, NetSerializable]
public sealed class DevilContractRemove(int index) : EuiMessageBase
{
    public readonly int Index = index;
}

[Serializable, NetSerializable]
public sealed class DevilContractOffer : EuiMessageBase;

[Serializable, NetSerializable]
public sealed class DevilContractRefresh : EuiMessageBase;

[Serializable, NetSerializable]
public sealed class DevilContractCatalogRequest : EuiMessageBase;

[Serializable, NetSerializable]
public sealed class DevilContractCatalogMessage(List<ConjurerCatalogEntry> entries) : EuiMessageBase
{
    public readonly List<ConjurerCatalogEntry> Entries = entries;
}

[Serializable, NetSerializable]
public sealed class DevilDisguiseState(DevilContractTarget[] targets) : EuiStateBase
{
    public readonly DevilContractTarget[] Targets = targets;
}

[Serializable, NetSerializable]
public sealed class DevilDisguiseChoose(NetEntity target) : EuiMessageBase
{
    public readonly NetEntity Target = target;
}
