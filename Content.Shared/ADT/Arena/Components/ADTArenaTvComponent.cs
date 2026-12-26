using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTArenaTvComponent : Component
{
    [DataField]
    public string CableSlot = "arena_hdmi";

    [DataField, AutoNetworkedField]
    public bool Enabled;

    [DataField, AutoNetworkedField]
    public EntityUid? Console;

    [DataField, AutoNetworkedField]
    public ADTArenaTvScreen Screen = ADTArenaTvScreen.Off;

    [DataField, AutoNetworkedField]
    public EntityUid? Camera;

    [DataField, AutoNetworkedField]
    public Vector2i CameraView = new(21, 13);

    [DataField]
    public Box2 ScreenBox = new(-0.78125f, -0.375f, 0.78125f, 0.46875f);

    [DataField]
    public Vector2i RenderSize = new(200, 108);

    [DataField]
    public float RenderRate = 20f;

    [DataField]
    public float CableLength = 3f;

    [DataField]
    public Vector2 CableOffset = new(0f, -0.4f);

    [DataField]
    public float ViewerRange = 12f;

    [DataField]
    public TimeSpan PowerDelay = TimeSpan.FromSeconds(2);

    [ViewVariables]
    public TimeSpan NextPower;

    [DataField]
    public SoundSpecifier ToggleSound = new SoundPathSpecifier("/Audio/Machines/button.ogg");

    [DataField]
    public SoundSpecifier PlugSound = new SoundPathSpecifier("/Audio/Machines/id_insert.ogg");

    [DataField]
    public SoundSpecifier UnplugSound = new SoundPathSpecifier("/Audio/Items/pen_click.ogg");
}
