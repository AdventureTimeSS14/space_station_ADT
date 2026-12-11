using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Devil;

/// <summary>
/// Marks the body currently owned by a mind with the Devil role.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ADTDevilStatusComponent : Component
{
    public List<EntityUid> Actions = new();
    public bool AddedUnholyReaction;
    public bool AddedUniversalLanguage;
    public bool AddedAntagVision;
}
