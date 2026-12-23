using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Movement.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTBorgJetpackComponent : Component
{
    [DataField]
    public ProtoId<AlertPrototype>? Alert;

    [DataField]
    public float EnergyCost = 1f;

    [ViewVariables]
    public bool PendingToggleActionCleanup;
}

public sealed partial class ADTBorgJetpackToggleAlertEvent : BaseAlertEvent;
