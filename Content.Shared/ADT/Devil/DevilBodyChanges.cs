using System.Linq;
using Content.Shared.Body;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Devil;

[Serializable, NetSerializable]
public enum DevilBodyChangeKind : byte
{
    Walk, Sprint, Cold, Heat, Oxygen, Nitrogen, DualBreathing, RestoreOrgan,
    Acceleration, Braking, WeightlessAcceleration, StaminaRecovery, StaminaDelay, Hunger, Thirst, Bleeding, Clotting, BloodRecovery, AirReserve, AirUse, LowPressure, HighPressure, HeatExchange, FlashDuration, BluntDamage, SlashDamage, PiercingDamage, HeatDamage, ShockDamage, RadiationDamage, PoisonDamage, NightVision, ThermalVision, XrayVision,
}

[Serializable, NetSerializable]
public readonly record struct DevilBodyChange(DevilBodyChangeKind Kind, int Amount, int Minutes, string? Organ = null);

public static class DevilBodyChanges
{
    public static readonly int[] Durations = [5, 10, 15, 20, 25, 30, 35, 40, 0];
    public static readonly int[] SpeedSteps = [.. System.Linq.Enumerable.Range(-10, 21).Where(step => step != 0).Select(step => step * 5)];
    public static readonly int[] TemperatureSteps = [.. System.Linq.Enumerable.Range(-20, 41).Where(step => step != 0).Select(step => step * 5)];

    public static readonly ProtoId<OrganCategoryPrototype>[] Organs =
    [
        "ArmLeft", "ArmRight", "HandLeft", "HandRight", "LegLeft", "LegRight", "FootLeft", "FootRight",
        "Eyes", "Ears", "Tongue", "Lungs", "Heart", "Stomach", "Liver", "Kidneys",
    ];

    private static readonly IReadOnlyDictionary<DevilBodyChangeKind, (string Group, decimal Factor)> Modifiers =
        new Dictionary<DevilBodyChangeKind, (string, decimal)>
        {
            [DevilBodyChangeKind.Acceleration] = ("movement", 1m),
            [DevilBodyChangeKind.Braking] = ("movement", 1m),
            [DevilBodyChangeKind.WeightlessAcceleration] = ("movement", 1m),
            [DevilBodyChangeKind.StaminaRecovery] = ("stamina", 1.5m),
            [DevilBodyChangeKind.StaminaDelay] = ("stamina", 1.5m),
            [DevilBodyChangeKind.Hunger] = ("metabolism", 1m),
            [DevilBodyChangeKind.Thirst] = ("metabolism", 1m),
            [DevilBodyChangeKind.Bleeding] = ("blood", 1.5m),
            [DevilBodyChangeKind.Clotting] = ("blood", 1.5m),
            [DevilBodyChangeKind.BloodRecovery] = ("blood", 1.5m),
            [DevilBodyChangeKind.AirReserve] = ("breathing", 1m),
            [DevilBodyChangeKind.AirUse] = ("breathing", 1m),
            [DevilBodyChangeKind.LowPressure] = ("environment", 1.5m),
            [DevilBodyChangeKind.HighPressure] = ("environment", 1.5m),
            [DevilBodyChangeKind.HeatExchange] = ("temperature", 1m),
            [DevilBodyChangeKind.FlashDuration] = ("senses", 1m),
            [DevilBodyChangeKind.BluntDamage] = ("resistance", 2m),
            [DevilBodyChangeKind.SlashDamage] = ("resistance", 2m),
            [DevilBodyChangeKind.PiercingDamage] = ("resistance", 2m),
            [DevilBodyChangeKind.HeatDamage] = ("resistance", 2m),
            [DevilBodyChangeKind.ShockDamage] = ("resistance", 2m),
            [DevilBodyChangeKind.RadiationDamage] = ("resistance", 2m),
            [DevilBodyChangeKind.PoisonDamage] = ("resistance", 2m),
        };

    public static bool IsModifier(DevilBodyChangeKind kind) => Modifiers.ContainsKey(kind);

    public static string Group(DevilBodyChangeKind kind) =>
        Modifiers.TryGetValue(kind, out var modifier) ? modifier.Group : kind switch
    {
        DevilBodyChangeKind.Walk or DevilBodyChangeKind.Sprint => "movement",
        DevilBodyChangeKind.Cold or DevilBodyChangeKind.Heat => "temperature",
        DevilBodyChangeKind.RestoreOrgan => "organs",
        DevilBodyChangeKind.NightVision or DevilBodyChangeKind.ThermalVision or DevilBodyChangeKind.XrayVision => "senses",
        _ => "breathing",
    };

    public static int[] Steps(DevilBodyChangeKind kind) => IsModifier(kind) ? SpeedSteps : kind switch
    {
        DevilBodyChangeKind.Walk or DevilBodyChangeKind.Sprint => SpeedSteps,
        DevilBodyChangeKind.Cold or DevilBodyChangeKind.Heat => TemperatureSteps,
        _ => [],
    };

    public static bool IsValid(DevilBodyChange change)
    {
        if (!Enum.IsDefined(change.Kind))
            return false;

        if (change.Kind == DevilBodyChangeKind.RestoreOrgan)
            return change is { Amount: 0, Minutes: 0, Organ: not null } &&
                Array.Exists(Organs, organ => organ.Id == change.Organ);

        if (change.Organ != null || !Array.Exists(Durations, minutes => minutes == change.Minutes))
            return false;

        var steps = Steps(change.Kind);
        return steps.Length == 0 ? change.Amount == 0 : Array.Exists(steps, amount => amount == change.Amount);
    }

    public static decimal Price(DevilBodyChange change)
    {
        if (change.Kind == DevilBodyChangeKind.RestoreOrgan)
            return change.Organ switch
            {
                "Heart" or "Lungs" => 3m,
                "Tongue" or "Ears" or "Eyes" => 1.5m,
                _ => 2m,
            };

        var value = Modifiers.TryGetValue(change.Kind, out var modifier)
            ? Math.Abs(change.Amount) / 20m * modifier.Factor
            : change.Kind switch
        {
            DevilBodyChangeKind.Walk or DevilBodyChangeKind.Sprint => Math.Abs(change.Amount) / 20m,
            DevilBodyChangeKind.Cold or DevilBodyChangeKind.Heat => Math.Abs(change.Amount) / 20m,
            DevilBodyChangeKind.DualBreathing => 2m,
            DevilBodyChangeKind.NightVision => 1m,
            DevilBodyChangeKind.ThermalVision => 2m,
            DevilBodyChangeKind.XrayVision => 3m,
            _ => 1m,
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

    public static string CardName(DevilBodyChangeKind kind) =>
        Loc.GetString($"adt-devil-body-card-{kind.ToString().ToLowerInvariant()}");

    public static string FormatAmount(DevilBodyChangeKind kind, int amount)
    {
        var unit = kind is DevilBodyChangeKind.Cold or DevilBodyChangeKind.Heat ? " K" : "%";
        return $"{amount:+0;−0;0}{unit}";
    }

    public static string Describe(DevilBodyChange change)
    {
        if (change.Kind == DevilBodyChangeKind.RestoreOrgan)
            return Loc.GetString("adt-devil-body-restore", ("organ", OrganName(change.Organ!)));

        var duration = change.Minutes == 0
            ? Loc.GetString("adt-devil-body-permanent")
            : Loc.GetString("adt-devil-body-duration", ("minutes", change.Minutes));
        var amount = FormatAmount(change.Kind, change.Amount);
        if (IsModifier(change.Kind))
            return Loc.GetString("adt-devil-body-description-modifier", ("name", CardName(change.Kind)),
                ("amount", amount), ("duration", duration));

        return Loc.GetString($"adt-devil-body-description-{change.Kind.ToString().ToLowerInvariant()}",
            ("amount", amount), ("duration", duration));
    }

    public static string OrganName(string id) => Loc.GetString($"adt-devil-body-organ-{id.ToLowerInvariant()}");
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTDevilBodyAdaptationComponent : Component
{
    [AutoNetworkedField] public Dictionary<DevilBodyChangeKind, float> Multipliers = new();
    public readonly Dictionary<DevilBodyChangeKind, TimeSpan> ModifierExpiry = new();
    public DevilBodyChangeKind? Breathing;
    public TimeSpan? BreathingUntil;
    public int Cold;
    public TimeSpan? ColdUntil;
    public int Heat;
    public TimeSpan? HeatUntil;
}
