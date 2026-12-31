using Content.Shared.Damage;
using Robust.Shared.Audio;

namespace Content.Server.ADT.Novakid;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ADTUnstableShellComponent : Component
{
    [DataField]
    public TimeSpan BurstDelay = TimeSpan.FromSeconds(2);

    [DataField(required: true)]
    public DamageSpecifier BurstDamage = default!;

    [DataField]
    public SoundSpecifier? LeakSound;

    [DataField]
    public LocId LeakPopup = "adt-unstable-shell-leak";

    [DataField]
    public LocId SealedPopup = "adt-unstable-shell-sealed";

    [DataField]
    public LocId BurstPopup = "adt-unstable-shell-burst";

    [ViewVariables]
    public bool Leaking;

    [ViewVariables, AutoPausedField]
    public TimeSpan? BurstAt;

    [ViewVariables]
    public EntityUid? Cause;
}
