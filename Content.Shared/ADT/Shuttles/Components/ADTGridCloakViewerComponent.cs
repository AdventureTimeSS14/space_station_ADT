using Content.Shared.ADT.Shuttles.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Shuttles.Components;

[RegisterComponent, NetworkedComponent, UnsavedComponent]
[AutoGenerateComponentState]
[Access(typeof(SharedADTGridCloakSystem))]
public sealed partial class ADTGridCloakViewerComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Grid;

    [ViewVariables, AutoNetworkedField]
    public bool Aboard;

    [ViewVariables, AutoNetworkedField]
    public TimeSpan StateStart;

    [ViewVariables]
    public bool CanSee;

    [ViewVariables]
    public List<EntityUid>? Stream;

    [ViewVariables]
    public EntityUid? StreamGrid;

    [ViewVariables]
    public int StreamCount;

    [ViewVariables]
    public int StreamStep;

    public override bool SendOnlyToOwner => true;
}
