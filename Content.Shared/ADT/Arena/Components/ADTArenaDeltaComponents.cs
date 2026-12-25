using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Arena.Components;

[RegisterComponent]
public sealed partial class ADTArenaDeltaRuleComponent : Component
{
    [DataField(required: true)]
    public ResPath Wad;

    [DataField(required: true)]
    public List<string> Maps = new();

    [DataField]
    public int Skill = 2;

    [DataField]
    public ResPath Sounds = new("/Audio/ADT/Arena/Delta");

    [DataField]
    public int SlackTics = 105;

    [DataField]
    public int MaxTicsPerMessage = 70;

    [DataField]
    public float SyncRange = 16f;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class ADTArenaDeltaComponent : Component
{
    [AutoNetworkedField]
    public string Wad = string.Empty;

    [AutoNetworkedField]
    public List<string> Maps = new();

    [AutoNetworkedField]
    public int Skill;

    [AutoNetworkedField]
    public string Sounds = string.Empty;

    [AutoNetworkedField]
    public int Seed;

    [AutoNetworkedField]
    public int Run;

    [AutoNetworkedField]
    public List<EntityUid> Players = new();

    [AutoNetworkedField]
    public EntityUid? Pilot;
}
