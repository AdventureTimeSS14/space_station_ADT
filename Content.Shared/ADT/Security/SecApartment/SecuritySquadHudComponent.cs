using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Security.SecApartment;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SecuritySquadHudComponent : Component
{
    [AutoNetworkedField]
    public SecuritySquadIcon Icon;
}
