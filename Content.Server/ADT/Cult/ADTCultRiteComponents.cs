using Content.Shared.ADT.Cult;
using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Cult;

[RegisterComponent]
public sealed partial class ADTCultAltarComponent : Component
{
    [DataField]
    public TimeSpan OfferingTime = TimeSpan.FromSeconds(2);

    [DataField]
    public float OfferingRange = 0.6f;

    [DataField]
    public float MinOffering = 20;

    [DataField]
    public TimeSpan TalismanTime = TimeSpan.FromSeconds(5);

    [DataField]
    public float PedestalRange = 3.5f;

    [DataField]
    public TimeSpan PedestalWaiting = TimeSpan.FromMinutes(3);

    [DataField]
    public TimeSpan NarsieAnnouncementDelay = TimeSpan.FromSeconds(15);

    [DataField]
    public EntProtoId PedestalBeam = "ADTCultBeam";
}

[RegisterComponent]
public sealed partial class ADTCultRiteSourceComponent : Component
{
    [DataField]
    public TimeSpan StandingPreparation = TimeSpan.FromSeconds(10);

    [ViewVariables]
    public bool Busy;

    [ViewVariables]
    public ProtoId<ADTCultRitePrototype>? Rite;

    [ViewVariables]
    public EntityUid User;

    [ViewVariables]
    public int Power = 1;

    [ViewVariables]
    public List<EntityUid> Pedestals = new();

    [ViewVariables]
    public int PedestalIndex;

    [ViewVariables]
    public TimeSpan NextPedestalStep;

    [ViewVariables]
    public TimeSpan PedestalTimeout;

    [ViewVariables]
    public TimeSpan PedestalDelay;

    [ViewVariables]
    public TimeSpan? AnnounceAt;
}

[RegisterComponent]
public sealed partial class ADTCultTalismanComponent : Component
{
    [DataField]
    public ProtoId<ADTCultRitePrototype>? Rite;

    [DataField]
    public int Power = 1;

    [DataField]
    public float MaxUseDamage = 5;
}

[RegisterComponent]
public sealed partial class ADTCultPedestalComponent : Component
{
    [ViewVariables]
    public EntityUid? Altar;

    [ViewVariables]
    public ADTCultPedestalRule? Rule;

    [ViewVariables]
    public int Remaining;

    [ViewVariables]
    public MapCoordinates Position;
}

[RegisterComponent]
public sealed partial class ADTCultHolyTileComponent : Component;

[RegisterComponent]
public sealed partial class ADTCultHomunculusComponent : Component;

[RegisterComponent]
public sealed partial class ADTCultShadeComponent : Component;

[RegisterComponent]
public sealed partial class ADTCultHomunculusRiftComponent : Component
{
    [DataField]
    public TimeSpan Lifetime = TimeSpan.FromSeconds(15);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/manifest.ogg");

    [ViewVariables]
    public TimeSpan ExpireTime;

    [ViewVariables]
    public float Refund;
}

public enum ADTCultSongKind : byte
{
    Hymn,
    Life,
    Pain,
    Lullaby,
}

[RegisterComponent]
public sealed partial class ADTCultSongComponent : Component
{
    [ViewVariables]
    public ADTCultSongKind Kind;

    [ViewVariables]
    public bool Playing;

    [ViewVariables]
    public TimeSpan StartedAt;

    [ViewVariables]
    public TimeSpan NextEffect;

    [DataField]
    public float Range = 7f;

    [DataField]
    public TimeSpan MinDuration = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(2);

    [DataField]
    public EntProtoId SleepyEffect = "StatusEffectDrowsiness";

    [DataField]
    public EntProtoId SleepEffect = "StatusEffectForcedSleeping";

    [ViewVariables]
    public Dictionary<EntityUid, int> Listeners = new();
}
