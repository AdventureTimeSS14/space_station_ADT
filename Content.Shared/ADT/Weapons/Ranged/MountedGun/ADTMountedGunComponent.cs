using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Weapons.Ranged.MountedGun;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class ADTMountedGunComponent : Component
{
    [DataField]
    public float DeadZone = 1.2f;

    [DataField]
    public TimeSpan ReloadTime;

    [DataField]
    public LocId ReloadMessage = "adt-mounted-gun-reloading";

    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan NextShot;
}
