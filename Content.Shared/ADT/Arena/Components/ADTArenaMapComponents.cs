using Robust.Shared.Audio;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent]
public sealed partial class ADTArenaSpawnPointComponent : Component
{
    [DataField(required: true)]
    public ADTArenaTeam Team;
}

[RegisterComponent]
public sealed partial class ADTArenaCameraComponent : Component;

[RegisterComponent]
public sealed partial class ADTArenaCheckpointComponent : Component
{
    [DataField(required: true)]
    public int Index;
}

[RegisterComponent]
public sealed partial class ADTArenaGoalComponent : Component
{
    [DataField(required: true)]
    public ADTArenaTeam Team;
}

[RegisterComponent]
public sealed partial class ADTArenaBallComponent : Component
{
    [DataField]
    public string KickFixture = "kick";

    [DataField]
    public float KickDistance = 5f;

    [DataField]
    public float KickSpeed = 9f;

    [DataField]
    public TimeSpan KickCooldown = TimeSpan.FromSeconds(0.25);

    [DataField]
    public SoundSpecifier KickSound = new SoundPathSpecifier("/Audio/ADT/Arena/kick.ogg");

    [ViewVariables]
    public TimeSpan NextKick;
}
