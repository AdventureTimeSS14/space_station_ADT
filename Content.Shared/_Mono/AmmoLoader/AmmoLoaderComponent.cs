using Robust.Shared.Containers;
using Robust.Shared.GameStates;

namespace Content.Shared._Mono.AmmoLoader;

/// <summary>
/// Loading system that can transfer ammunition to every ship gun on its grid.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class AmmoLoaderComponent : Component
{
    public const string ContainerId = "ammo_loader";

    /// <summary>
    /// Container holding the ammo to be loaded.
    /// </summary>
    [ViewVariables]
    public Container Container = default!;

    /// <summary>
    /// Maximum number of items that can be stored in the loader's container.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int MaxCapacity = 1;
}
