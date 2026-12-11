using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Devil;

/// <summary>Owner-only HUD values. The Devil's economy remains on the server-side mind.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTDevilResourcesComponent : Component
{
    public static readonly ProtoId<AlertPrototype> SoulsAlert = "ADTDevilSouls";

    public override bool SendOnlyToOwner => true;

    [AutoNetworkedField] public int Souls;
}
