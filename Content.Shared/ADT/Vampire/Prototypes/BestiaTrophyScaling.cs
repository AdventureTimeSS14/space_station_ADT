using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Prototypes;

[DataDefinition]
public sealed partial class BestiaTrophyScaling
{
    [DataField(required: true)]
    public BestiaOrganType Organ;

    [DataField]
    public float Base;

    [DataField]
    public float PerTrophy;

    [DataField]
    public float Max = float.MaxValue;

    [DataField]
    public LocId? Description;

    public BestiaTrophyScaling()
    {
    }

    public BestiaTrophyScaling(BestiaOrganType organ, float baseValue, float perTrophy, float max, LocId? description)
    {
        Organ = organ;
        Base = baseValue;
        PerTrophy = perTrophy;
        Max = max;
        Description = description;
    }

    public float Get(int trophies)
    {
        return Math.Min(Max, Base + trophies * PerTrophy);
    }
}

public interface IBestiaScaledAction
{
    IEnumerable<BestiaTrophyScaling> Scalings { get; }
}

[DataDefinition]
public sealed partial class BestiaDamageProtection
{
    [DataField(required: true)]
    public BestiaTrophyScaling Percent = new();

    [DataField(required: true)]
    public List<ProtoId<DamageTypePrototype>> Types = new();
}

[DataDefinition]
public sealed partial class BestiaTrophyUnlock
{
    [DataField(required: true)]
    public BestiaOrganType Organ;

    [DataField(required: true)]
    public int Required;

    [DataField(required: true)]
    public LocId Description;

    [DataField]
    public ComponentRegistry Components = new();

    [DataField]
    public bool Xray;
}
