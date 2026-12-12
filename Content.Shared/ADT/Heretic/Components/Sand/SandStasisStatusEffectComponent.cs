using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class SandStasisStatusEffectComponent : Component
{
    [DataField]
    public EntityUid Heretic;

    [DataField]
    public bool GrantedGodmode;

    [DataField]
    public bool GrantedStun;

    [DataField]
    public EntityUid? StunEffect;

    [DataField]
    public TimeSpan? PreviousStunEnd;

    [DataField]
    public TimeSpan ParalyzeUntil;

    [DataField]
    public TimeSpan StartedAt;
}