namespace Content.Shared.ADT.Surgery.Components;

[RegisterComponent]
public sealed partial class SurgeryCavityComponent : Component
{
    [DataField]
    public HashSet<string> Cavities = new();
}
