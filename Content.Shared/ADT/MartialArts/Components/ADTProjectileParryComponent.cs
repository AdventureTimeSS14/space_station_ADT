using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.MartialArts;

[RegisterComponent]
public sealed partial class ADTProjectileParryComponent : Component
{
    [DataField(required: true)]
    public ADTProjectileParryData Parry = new();
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTProjectileParryStanceComponent : Component;

[DataDefinition]
public sealed partial class ADTProjectileParryData
{
    [DataField]
    public float CatchChance;

    [DataField]
    public float DeflectChance;

    [DataField]
    public float DeflectSpeed = 4f;

    [DataField]
    public EntityWhitelist Whitelist = new()
    {
        Components = new[]
        {
            "Ensnaring",
            "CreamPie",
            "EmbeddableProjectile",
        },
        Tags = new()
        {
            "Knife",
        },
    };

    [DataField]
    public SoundSpecifier? CatchSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");

    [DataField]
    public SoundSpecifier? DeflectSound = new SoundPathSpecifier("/Audio/Weapons/punchmiss.ogg");
}

[Serializable, NetSerializable]
public sealed class ADTProjectileParryStanceEvent(bool active) : EntityEventArgs
{
    public bool Active = active;
}
