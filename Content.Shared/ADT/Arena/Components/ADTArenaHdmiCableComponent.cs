using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTArenaHdmiCableComponent : Component
{
    [DataField]
    public float Length = 3f;

    [DataField]
    public SpriteSpecifier Rope = new SpriteSpecifier.Texture(new ResPath("/Textures/ADT/Objects/Fun/ArenaConsole/hdmi_rope.png"));

    [DataField, AutoNetworkedField]
    public EntityUid? Console;

    [DataField, AutoNetworkedField]
    public EntityUid? Tv;
}

[RegisterComponent]
public sealed partial class ADTArenaCableHolderComponent : Component
{
    [ViewVariables]
    public EntityUid? Cable;
}

[RegisterComponent]
public sealed partial class ADTArenaDiscComponent : Component
{
    [DataField(required: true)]
    public ProtoId<ADTArenaGamePrototype> Game;
}
