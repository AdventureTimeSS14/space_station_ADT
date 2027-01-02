using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.StatusIcon;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Cult;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTCultistComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Leader;

    [DataField, AutoNetworkedField]
    public ProtoId<FactionIconPrototype> MemberIcon = "ADTCultMemberFaction";

    [DataField, AutoNetworkedField]
    public ProtoId<FactionIconPrototype> LeaderIcon = "ADTCultLeaderFaction";

    public override bool SessionSpecific => true;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTCultPlacementComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<ADTCultProductPrototype> Product;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTCultHaloComponent : Component
{
    [DataField, AutoNetworkedField]
    public string State = "halo1";
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTCultAuraComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Active = true;

    [DataField, AutoNetworkedField]
    public bool Visible = true;

    [DataField]
    public FixedPoint2 Health = 20;

    [DataField]
    public FixedPoint2 MaxHealth = 20;

    [DataField]
    public TimeSpan ReactivationTime = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan RechargeTime = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan NextChange;

    [DataField]
    public SoundSpecifier BreakSound = new SoundPathSpecifier("/Audio/ADT/Cult/forcefield_destroy.ogg");

    [DataField]
    public SoundSpecifier ReactivateSound = new SoundPathSpecifier("/Audio/ADT/Cult/forcefield_reactivate.ogg");

    [DataField]
    public SoundSpecifier HitSound = new SoundCollectionSpecifier("ADTCultForcefieldHit");
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTCultPedestalDisplayComponent : Component
{
    [DataField, AutoNetworkedField]
    public SpriteSpecifier? Icon;
}

[Serializable, NetSerializable]
public sealed class ADTCultFutureEvent : EntityEventArgs
{
    public List<NetCoordinates> Walls;
    public List<NetCoordinates> Floors;

    public ADTCultFutureEvent(List<NetCoordinates> walls, List<NetCoordinates> floors)
    {
        Walls = walls;
        Floors = floors;
    }
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTCultDoorComponent : Component;

[RegisterComponent]
public sealed partial class ADTCultRuneDisguiseComponent : Component
{
    [DataField]
    public SpriteSpecifier.Rsi Blood = new(new ResPath("/Textures/Fluids/splatter.rsi"), "splatter-0");

    [DataField]
    public Color Color = Color.FromHex("#a10808");
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTCultWeaponComponent : Component
{
    [DataField]
    public TimeSpan Paralyze = TimeSpan.FromSeconds(5);
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTCultWallPassComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTCultBarrierComponent : Component;

[Serializable, NetSerializable]
public enum ADTCultStructureVisuals : byte
{
    Active,
}

[Serializable, NetSerializable]
public enum ADTCultStructureLayers : byte
{
    Base,
}

[Serializable, NetSerializable]
public sealed partial class ADTCultScribeDoAfterEvent : DoAfterEvent
{
    [DataField(required: true)]
    public string Rune = string.Empty;

    public ADTCultScribeDoAfterEvent(string rune)
    {
        Rune = rune;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}

[Serializable, NetSerializable]
public sealed partial class ADTCultHeavenDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ADTCultOfferingDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ADTCultRiteDoAfterEvent : DoAfterEvent
{
    [DataField(required: true)]
    public string Rite = string.Empty;

    [DataField]
    public int Step;

    [DataField]
    public bool Consented;

    public ADTCultRiteDoAfterEvent(string rite, int step, bool consented)
    {
        Rite = rite;
        Step = step;
        Consented = consented;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}

[Serializable, NetSerializable]
public sealed partial class ADTCultTalismanDoAfterEvent : DoAfterEvent
{
    [DataField(required: true)]
    public string Rite = string.Empty;

    public ADTCultTalismanDoAfterEvent(string rite)
    {
        Rite = rite;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}

[Serializable, NetSerializable]
public sealed partial class ADTCultDismantleDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ADTCultPurgeDoAfterEvent : SimpleDoAfterEvent;

public sealed partial class ADTCultMemorizeRuneEvent : InstantActionEvent;

public sealed partial class ADTCultScribeMemorizedEvent : InstantActionEvent;

public sealed partial class ADTCultSummonShieldEvent : InstantActionEvent;

public sealed partial class ADTCultConstructSpawnEvent : InstantActionEvent
{
    [DataField(required: true)]
    public EntProtoId Prototype;

    [DataField]
    public string? Tile;

    [DataField]
    public bool InFront;

    [DataField]
    public int Line;

    [DataField]
    public SoundSpecifier? Sound;
}

public sealed partial class ADTCultConvertAreaEvent : InstantActionEvent
{
    [DataField]
    public int Range = 2;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Items/welder.ogg");
}

public sealed partial class ADTCultSmokeEvent : InstantActionEvent
{
    [DataField]
    public float Duration = 6f;

    [DataField]
    public int Spread = 12;
}

public sealed partial class ADTCultEminenceHelpEvent : InstantActionEvent;

public sealed partial class ADTCultEminenceAltarEvent : InstantActionEvent;

public sealed partial class ADTCultEminenceStationEvent : InstantActionEvent;

public sealed partial class ADTCultEminenceTomeEvent : InstantActionEvent;

public sealed partial class ADTCultEminenceResearchEvent : InstantActionEvent;

public sealed partial class ADTCultEminenceEraseEvent : InstantActionEvent;

public sealed partial class ADTCultEminenceFollowEvent : InstantActionEvent;

public sealed partial class ADTCultEminenceCommandEvent : WorldTargetActionEvent;
