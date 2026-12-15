using Content.Shared.Chemistry.Reagent;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class SandStasisStatusEffectComponent : Component
{
    [DataField]
    public bool GrantedGodmode;

    [DataField]
    public bool GrantedStun;

    [DataField]
    public EntityUid? StunEffect;

    [DataField]
    public TimeSpan? PreviousStunEnd;

    [DataField]
    public TimeSpan StartedAt;

    [DataField]
    public EntProtoId ImmunityStatus = "StatusEffectSandStasisImmunity";

    [DataField]
    public float ImmunityPerSecond = 6f;

    [DataField]
    public TimeSpan MinImmunity = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan MaxImmunity = TimeSpan.FromSeconds(60);

    [DataField]
    public ProtoId<ReagentPrototype> DispelReagent = "Holywater";
}
