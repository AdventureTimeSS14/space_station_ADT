using Content.Shared.Eui;
using Robust.Shared.Serialization;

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

public enum DevilContractEffectType : byte
{
    Spawn,
    Effect,
    Punishment,
    Change,
    Roleplay,
    Cancellation,
}

public static class DevilContractRules
{
    public const int MaxTerms = 8;
    public const int MaxDelaySeconds = 3600;
    public const int MaxDamage = 1000;
    public const int MaxRoleplayLength = 240;
    public const int MaxRoleplayTitle = 64;

    public static bool IsRelationship(DevilContractEffect effect) =>
        effect is DevilContractEffect.Love or DevilContractEffect.Separation or DevilContractEffect.Hatred;

    public static DevilContractEffectType GetEffectType(DevilContractEffect effect) => effect switch
    {
        DevilContractEffect.SummonItem => DevilContractEffectType.Spawn,
        DevilContractEffect.Flash or DevilContractEffect.Sparks or DevilContractEffect.TeslaSparks or
        DevilContractEffect.Exclamation or DevilContractEffect.Hearts or DevilContractEffect.GravityPulse or
        DevilContractEffect.EmpVisual or DevilContractEffect.VoidBlink or DevilContractEffect.Bell or
        DevilContractEffect.EtherealSound or
        DevilContractEffect.WhiteFlash or DevilContractEffect.SmokeCloud or DevilContractEffect.MouseForm or DevilContractEffect.LizardForm or
        DevilContractEffect.Silence or DevilContractEffect.BloodHaste or DevilContractEffect.ChronoSlow or DevilContractEffect.ChronoEcho or
        DevilContractEffect.Sparkle or DevilContractEffect.MagicRumble => DevilContractEffectType.Effect,
        DevilContractEffect.Stun or DevilContractEffect.Burn or DevilContractEffect.Knockdown or
        DevilContractEffect.SuperSlip or DevilContractEffect.Electrocute or DevilContractEffect.CreamPie or
        DevilContractEffect.BackwardsSpeech => DevilContractEffectType.Punishment,
        DevilContractEffect.RestoreLeftHand or DevilContractEffect.RestoreRightHand or DevilContractEffect.BodyChange => DevilContractEffectType.Change,
        DevilContractEffect.Roleplay or DevilContractEffect.Love or DevilContractEffect.Separation or
            DevilContractEffect.Hatred => DevilContractEffectType.Roleplay,
        DevilContractEffect.CancelContracts => DevilContractEffectType.Cancellation,
        _ => throw new ArgumentOutOfRangeException(nameof(effect)),
    };
}

[Serializable, NetSerializable]
public readonly record struct DevilContractTarget(
    NetEntity Entity, string Name, bool CanOffer = false, bool CanTest = false, bool TestInProgress = false,
    bool CanCancelTest = false, string? PreviewPrototype = null, int PriceMultiplier = 1, string PriceReason = "");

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
    bool draft, string seller, string capacity, string total, string warning,
    DevilContractLine[] lines, DevilContractTarget[] targets,
    DevilContractTarget selectedSeller) : EuiStateBase
{
    public readonly bool Draft = draft;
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
public sealed class DevilContractSign : EuiMessageBase;

[Serializable, NetSerializable]
public sealed class DevilContractRefresh : EuiMessageBase;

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
