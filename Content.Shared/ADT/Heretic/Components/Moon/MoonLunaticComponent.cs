using Content.Shared.NPC.Prototypes;
using Content.Shared.Roles.Components;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MoonLunaticComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Master;

    [DataField]
    public EntProtoId ConvertStatus = "MoonConvertedStatusEffect";

    [DataField]
    public TimeSpan ConvertTime = TimeSpan.FromHours(1);

    [DataField]
    public EntProtoId<MindRoleComponent> Role = "MindRoleMoonLunatic";

    [DataField]
    public ProtoId<NpcFactionPrototype> Faction = "Heretic";

    [DataField]
    public SoundSpecifier BriefingSound = new SoundPathSpecifier("/Audio/ADT/Heretic/Ambience/Antag/Heretic/heretic_gain.ogg");

    [DataField]
    public List<EntProtoId> Actions = new()
    {
        "ActionHereticMoonlightEcho",
        "ActionHereticTouchOfMadness",
    };

    [DataField]
    public EntProtoId? Gift = "HereticMoonAmulet";

    [DataField]
    public int Hallucinations = 3;

    [DataField]
    public float HallucinationTime = 20f;

    [ViewVariables]
    public List<EntityUid> AddedActions = new();

    [ViewVariables]
    public HashSet<ProtoId<NpcFactionPrototype>> OriginalFactions = new();

    [ViewVariables]
    public bool HadFaction;

    [ViewVariables]
    public bool AddedMinion;

    [ViewVariables]
    public bool AddedRole;
}
