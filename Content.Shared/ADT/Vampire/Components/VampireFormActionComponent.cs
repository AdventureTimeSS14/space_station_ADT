using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent]
public sealed partial class VampireFormActionComponent : Component
{
    [DataField]
    public LocId RevertName = "vampire-form-revert-name";

    [DataField]
    public LocId RevertDescription = "vampire-form-revert-desc";

    [DataField]
    public TimeSpan RevertDelay = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public string? OriginalName;

    [ViewVariables]
    public string? OriginalDescription;
}
