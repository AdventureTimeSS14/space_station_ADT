using Content.Shared.Roles.Components;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Devil;

/// <summary>
/// Marks the Devil antagonist role on a player's mind.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ADTDevilRoleComponent : BaseMindRoleComponent;
