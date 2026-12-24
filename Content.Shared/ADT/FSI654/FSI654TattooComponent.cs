using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Content.Shared.DoAfter;

namespace Content.Shared.ADT.FSI654;

/// <summary>
/// Marks a character as belonging to an FSI-654 prison gang via a visible tattoo.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FSI654GangMemberComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public string GangId = string.Empty;

    [DataField(required: true), AutoNetworkedField]
    public string GangName = string.Empty;

    [DataField, AutoNetworkedField]
    public string TattooDescription = "На предплечье видна свежая тюремная татуировка.";

    [DataField, AutoNetworkedField]
    public bool IsLeader;
}

/// <summary>
/// Prison tattoo gun inspired by RUMC4's CLF tattoo system.
/// Marks a consenting/reached target humanoid with a gang tattoo and sends them a briefing.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class FSI654TattooGunComponent : Component
{
    [DataField(required: true)]
    public string GangId = string.Empty;

    [DataField(required: true)]
    public string GangName = string.Empty;

    [DataField]
    public string TattooDescription = "На предплечье видна свежая тюремная татуировка.";

    [DataField]
    public string Briefing = "Вы теперь состоите в тюремной группировке. Держитесь своих.";

    [DataField]
    public string ColorHex = "#CC4444";

    [DataField]
    public int Charges = 3;

    [DataField]
    public float DoAfterDuration = 5f;

    [DataField]
    public bool RequireSameGang = true;

    [DataField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/Ambience/Antag/headrev_start.ogg");
}

[Serializable, NetSerializable]
public sealed partial class FSI654TattooDoAfterEvent : SimpleDoAfterEvent
{
}
