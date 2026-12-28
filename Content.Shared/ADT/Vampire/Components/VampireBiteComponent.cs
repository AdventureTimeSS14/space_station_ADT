using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VampireBiteComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);

    [DataField]
    public FixedPoint2 Volume = 15;

    [DataField]
    public float StomachRatio = 0.33f;

    [DataField]
    public FixedPoint2 Blood = 20;

    [DataField]
    public FixedPoint2 Vitae = 20;

    [DataField]
    public FixedPoint2 VitaeCritical = 10;

    [DataField]
    public FixedPoint2 VitaePerVictim = 100;

    [DataField]
    public float DrainedVictimBloodMultiplier = 0.5f;

    [DataField]
    public float BloodPackMultiplier = 0.5f;

    [DataField]
    public DamageSpecifier Heal = new()
    {
        DamageDict =
        {
            { "Blunt", -1 },
            { "Slash", -1 },
            { "Piercing", -1 },
            { "Heat", -1 },
        },
    };

    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, DamageSpecifier> ToxicBlood = new();

    [DataField]
    public LocId ToxicBloodPopup = "vampire-blooddrink-toxic";

    [DataField]
    public TimeSpan MarkDuration = TimeSpan.FromMinutes(10);

    [DataField]
    public List<string> MouthSlots = new()
    {
        "mask",
        "head",
    };

    [DataField, AutoNetworkedField]
    public SoundSpecifier? BiteSound;

    [DataField, AutoNetworkedField]
    public SoundSpecifier DrainSound = new SoundPathSpecifier("/Audio/Items/drink.ogg",
        new AudioParams
        {
            Volume = -3f,
            MaxDistance = 3f,
        });

    [ViewVariables]
    public Dictionary<EntityUid, FixedPoint2> VitaeByMind = new();
}
