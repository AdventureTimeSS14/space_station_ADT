using Content.Shared.Alert;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class MawedCrucibleComponent : Component
{
    [DataField, AutoNetworkedField]
    public int MaxMass = 3;

    [DataField, AutoNetworkedField]
    public int CurrentMass = 3;

    [DataField]
    public FixedPoint2 EldritchEssencePerMass = 30f;

    [DataField]
    public ProtoId<ReagentPrototype> EldritchEssence = "EssenceEldritch";

    [DataField]
    public SoundSpecifier MassGainSound = new SoundPathSpecifier("/Audio/Effects/Chemistry/bubbles.ogg");

    [DataField]
    public SoundSpecifier BrewSound = new SoundPathSpecifier("/Audio/Effects/Chemistry/bubbles.ogg");

    [DataField]
    public TimeSpan MassGainTime = TimeSpan.FromSeconds(60);

    [DataField]
    public int BrewMassCost = 3;

    [DataField]
    public TimeSpan BrewCooldown = TimeSpan.FromSeconds(60);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextBrewTime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextMassGain;

    [ViewVariables]
    public bool AlertReady;

    [DataField]
    public ProtoId<TagPrototype> EldritchFlaskTag = "EldritchFlask";

    [DataField]
    public ProtoId<TagPrototype> AnchorTag = "AnchorHereticStructure";

    [DataField]
    public string FlaskSolution = "drink";

    [DataField]
    public ProtoId<AlertPrototype> ReadyAlert = "CrucibleActive";

    [DataField]
    public float AlertRange = 16f;

    [DataField]
    public List<EntProtoId> Potions = new();
}

[Serializable, NetSerializable]
public enum CrucibleVisuals : byte
{
    Empty,
}
