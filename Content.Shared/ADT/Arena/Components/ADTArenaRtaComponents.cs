using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent]
public sealed partial class ADTArenaRtaRuleComponent : Component
{
    [DataField]
    public TimeSpan IntroTime = TimeSpan.FromSeconds(13.5);

    [DataField]
    public TimeSpan ErrorTime = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier? IntroSound = new SoundPathSpecifier("/Audio/ADT/Arena/round_start.ogg");

    [DataField]
    public SoundSpecifier? GlitchSound = new SoundPathSpecifier("/Audio/Machines/buzz_loop.ogg");

    [DataField]
    public SoundSpecifier? CrashSound = new SoundPathSpecifier("/Audio/Machines/buzz-two.ogg");

    [DataField]
    public SoundSpecifier? ShutdownSound = new SoundPathSpecifier("/Audio/Machines/buzz-sigh.ogg");

    [ViewVariables]
    public bool GlitchPlayed;

    [ViewVariables]
    public bool CrashPlayed;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTArenaRtaComponent : Component
{
    [AutoNetworkedField]
    public TimeSpan Started;

    [AutoNetworkedField]
    public TimeSpan IntroTime;

    [AutoNetworkedField]
    public TimeSpan ErrorTime;

    [AutoNetworkedField]
    public List<EntityUid> Players = new();
}
