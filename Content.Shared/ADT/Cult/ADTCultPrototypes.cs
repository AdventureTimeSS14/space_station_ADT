using Content.Shared.Body;
using Content.Shared.Maps;
using Content.Shared.Stacks;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Cult;

[Serializable, NetSerializable]
public enum ADTCultLightGain : byte
{
    None,
    Dark,
    Light,
}

[Prototype("adtCultAspect")]
public sealed partial class ADTCultAspectPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField]
    public Color Color = Color.White;

    [DataField]
    public ADTCultLightGain LightGain;

    [DataField(serverOnly: true)]
    public List<ADTCultOffering> Offerings = new();
}

[ImplicitDataDefinitionForInheritors]
public abstract partial class ADTCultOffering
{
    public abstract float GetValue(IEntityManager entMan, EntityUid item);
}

[Prototype("adtCultSect")]
public sealed partial class ADTCultSectPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public LocId Greeting;

    [DataField]
    public Dictionary<ProtoId<ADTCultAspectPrototype>, int> Aspects = new();

    [DataField]
    public int CustomAspects;

    [DataField]
    public int Order;
}

[DataDefinition]
public sealed partial class ADTCultPedestalRule
{
    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public ProtoId<OrganCategoryPrototype>? Organ;

    [DataField]
    public ProtoId<StackPrototype>? Stack;

    [DataField]
    public List<EntProtoId> Prototypes = new();

    [DataField]
    public int Amount = 1;
}

[Prototype("adtCultRite")]
public sealed partial class ADTCultRitePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField]
    public LocId? Invocation;

    [DataField]
    public int Favor;

    [DataField]
    public int Piety;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(10);

    [DataField]
    public Dictionary<ProtoId<ADTCultAspectPrototype>, int> Aspects = new();

    [DataField]
    public bool CanTalisman = true;

    [DataField]
    public bool NeedsNarsieObjective;

    [DataField]
    public LocId? Consent;

    [DataField]
    public LocId? Confirmation;

    [DataField]
    public List<ADTCultPedestalRule> Pedestals = new();

    [DataField]
    public int Steps = 1;

    [DataField(serverOnly: true)]
    public List<ADTCultRiteEffect> Effects = new();

    [DataField]
    public int Order;
}

public readonly record struct ADTCultRiteArgs(
    EntityUid Source,
    EntityUid User,
    EntityUid? Target,
    ADTCultRitePrototype Rite,
    int Power);

[ImplicitDataDefinitionForInheritors]
public abstract partial class ADTCultRiteEffect
{
    public virtual bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = null;
        return true;
    }

    public virtual float GetCostMultiplier(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return 1f;
    }

    public virtual void Step(IEntityManager entMan, ADTCultRiteArgs args, int step)
    {
    }

    public abstract bool Invoke(IEntityManager entMan, ADTCultRiteArgs args);
}

[Serializable, NetSerializable]
public enum ADTCultProductCategory : byte
{
    Rune,
    Building,
    Forge,
    Tech,
}

[Prototype("adtCultProduct")]
public sealed partial class ADTCultProductPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public ADTCultProductCategory Category;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField]
    public EntProtoId? Entity;

    [DataField]
    public ProtoId<ContentTileDefinition>? Tile;

    [DataField]
    public ADTCultTech? Tech;

    [DataField]
    public int Favor;

    [DataField]
    public int Piety;

    [DataField]
    public int RefundFavor;

    [DataField]
    public int RefundPiety;

    [DataField]
    public int Order;
}

[Serializable, NetSerializable]
public enum ADTCultTech : byte
{
    MemorizeRune,
    CooldownReduction,
    ReusableRunes,
    BuildEverywhere,
    MoreRunes,
    MirrorShield,
    ImprovedPylons,
}

[Prototype("adtCultReaction")]
public sealed partial class ADTCultReactionPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField]
    public ProtoId<Content.Shared.Chemistry.Reagent.ReagentPrototype> From = "Water";

    [DataField(required: true)]
    public ProtoId<Content.Shared.Chemistry.Reagent.ReagentPrototype> To;

    [DataField]
    public Dictionary<ProtoId<ADTCultAspectPrototype>, int> Aspects = new();

    [DataField]
    public float FavorPerUnit;
}
