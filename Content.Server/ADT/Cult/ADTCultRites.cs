using Content.Server.ADT.Hallucinations;
using Content.Shared.ADT.Cult;
using Content.Shared.Damage;
using Content.Shared.Polymorph;
using Content.Shared.Roles;
using Content.Shared.Silicons.Laws;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Cult;

public abstract partial class ADTCultSystemRite : ADTCultRiteEffect
{
    protected static ADTCultSystem Cult(IEntityManager entMan)
    {
        return entMan.System<ADTCultSystem>();
    }
}

public sealed partial class ADTCultSacrificeRite : ADTCultSystemRite
{
    [DataField]
    public bool Voluntary;

    [DataField]
    public float MonkeyFavor = 150;

    [DataField]
    public float PlayerFavor = 350;

    [DataField]
    public float BodyFavor = 200;

    [DataField]
    public float AnimalFavor = 100;

    [DataField]
    public float TargetFavor = 300;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/disintegrate.ogg");

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        return Cult(entMan).CanSacrifice(args, Voluntary, out reason);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteSacrifice(args, this);
    }
}

public sealed partial class ADTCultConvertRite : ADTCultSystemRite
{
    [DataField]
    public float Favor = 300;

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-target";
        return args.Target is { } target && Cult(entMan).CanConvert(target, out reason);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteConvert(args, Favor);
    }
}

public sealed partial class ADTCultEmpRite : ADTCultSystemRite
{
    [DataField]
    public float Range = 5;

    [DataField]
    public float MaxRange = 12;

    [DataField]
    public float Energy = 50000;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(30);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Items/welder2.ogg", AudioParams.Default.WithVolume(-12f));

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteEmp(args, this);
    }
}

public sealed partial class ADTCultDrainRite : ADTCultSystemRite
{
    [DataField]
    public int MinDrain = 10;

    [DataField]
    public int MaxDrain = 25;

    [DataField]
    public TimeSpan Paralyze = TimeSpan.FromSeconds(5);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/transfer_blood.ogg");

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-victim";
        return Cult(entMan).HasTortureVictims();
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteDrain(args, this);
    }
}

public sealed partial class ADTCultRaiseRite : ADTCultSystemRite
{
    [DataField]
    public float TargetFavor = 300;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/cult_revive.ogg");

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        return Cult(entMan).CanRaise(args, out reason);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteRaise(args, this);
    }
}

public sealed partial class ADTCultHomunculusRite : ADTCultSystemRite
{
    [DataField]
    public EntProtoId Prototype = "ADTCultHomunculusRift";

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteHomunculus(args, this);
    }
}

public sealed partial class ADTCultSummonAcolyteRite : ADTCultSystemRite
{
    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-no-acolytes";
        return Cult(entMan).GetSummonable(args.User).Count > 0;
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteSummonAcolyte(args);
    }
}

public sealed partial class ADTCultBrainswapRite : ADTCultSystemRite
{
    [DataField]
    public int MinDamage = 2;

    [DataField]
    public int MaxDamage = 10;

    [DataField]
    public EntProtoId Effect = "ADTStatusEffectBlurryVision";

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        return Cult(entMan).CanBrainswap(args, out reason);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteBrainswap(args, this);
    }
}

public sealed partial class ADTCultAuraRite : ADTCultSystemRite
{
    [DataField]
    public float Health = 30;

    [DataField]
    public TimeSpan Reactivation = TimeSpan.FromMinutes(1);

    [DataField]
    public TimeSpan Recharge = TimeSpan.FromMinutes(2.5);

    [DataField]
    public ProtoId<ADTCultAspectPrototype> HealthAspect = "Chaos";

    [DataField]
    public ProtoId<ADTCultAspectPrototype> TimeAspect = "Salutis";

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        return Cult(entMan).CanGiveAura(args, out reason);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteAura(args, this);
    }
}

public sealed partial class ADTCultSwapItemsRite : ADTCultSystemRite
{
    [DataField(required: true)]
    public Dictionary<EntProtoId, EntProtoId> Items = new();

    [DataField]
    public float Range = 1.5f;

    [DataField]
    public bool MultiplyByPower;

    [DataField]
    public bool Money;

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-items";
        return Cult(entMan).HasSwappable(args, this);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteSwap(args, this);
    }
}

public sealed partial class ADTCultSpawnRite : ADTCultSystemRite
{
    [DataField(required: true)]
    public List<EntProtoId> Prototypes = new();

    [DataField]
    public EntityWhitelist? Sacrifice;

    [DataField]
    public float FavorPerItem = 75;

    [DataField]
    public float DoubleChance;

    [DataField]
    public EntProtoId? Rare;

    [DataField]
    public float RareChance;

    [DataField]
    public int Amount = 1;

    [DataField]
    public int MinExtra;

    [DataField]
    public int MaxExtra;

    [DataField]
    public float StepChance;

    [DataField]
    public bool Flash;

    [DataField]
    public LocId? GhostRoleName;

    [DataField]
    public LocId? GhostRoleDescription;

    [DataField]
    public SoundSpecifier? Sound;

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-items";
        return Sacrifice == null || Cult(entMan).GetAltarItems(args, Sacrifice).Count > 0;
    }

    public override float GetCostMultiplier(IEntityManager entMan, ADTCultRiteArgs args)
    {
        if (Sacrifice == null || args.Rite.Favor <= 0)
            return 1f;

        return 1f + FavorPerItem * Cult(entMan).GetAltarItems(args, Sacrifice).Count / args.Rite.Favor;
    }

    public override void Step(IEntityManager entMan, ADTCultRiteArgs args, int step)
    {
        Cult(entMan).RiteSpawnStep(args, this);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteSpawn(args, this);
    }
}

public enum ADTCultAfflictionKind : byte
{
    Blind,
    Deaf,
    Stun,
}

public sealed partial class ADTCultAfflictionRite : ADTCultSystemRite
{
    [DataField(required: true)]
    public ADTCultAfflictionKind Kind;

    [DataField]
    public float Range = 7;

    [DataField]
    public float TotalSeconds = 90;

    [DataField]
    public float MinSeconds = 5;

    [DataField]
    public float MaxSeconds = 30;

    [DataField]
    public Dictionary<EntProtoId, float> Effects = new();

    [DataField]
    public float PermanentChance;

    [DataField]
    public ComponentRegistry Permanent = new();

    [DataField]
    public SoundSpecifier? VictimSound;

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rune-boil-nobody";
        return Cult(entMan).GetHeretics(args.Source, Range).Count > 0;
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteAffliction(args, this);
    }
}

public sealed partial class ADTCultPrayerRite : ADTCultSystemRite
{
    [DataField]
    public float Favor = 15;

    [DataField(required: true)]
    public DamageSpecifier Healing = new();

    [DataField]
    public float Range = 2;

    public override void Step(IEntityManager entMan, ADTCultRiteArgs args, int step)
    {
        Cult(entMan).RitePrayerStep(Favor);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RitePrayer(args, this);
    }
}

public sealed partial class ADTCultHonkRite : ADTCultSystemRite
{
    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Cult/airhorn.ogg");

    [DataField]
    public SoundSpecifier StepSound = new SoundPathSpecifier("/Audio/Items/bikehorn.ogg");

    public override void Step(IEntityManager entMan, ADTCultRiteArgs args, int step)
    {
        Cult(entMan).RitePlaySound(args, StepSound, false, SharedAudioSystem.GainToVolume(Math.Min(1f, step / (float) args.Rite.Steps)));
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RitePlaySound(args, Sound, true);
    }
}

public sealed partial class ADTCultAnimationRite : ADTCultSystemRite
{
    [DataField(required: true)]
    public ComponentRegistry Components = new();

    public override float GetCostMultiplier(IEntityManager entMan, ADTCultRiteArgs args)
    {
        var cult = Cult(entMan);
        return Math.Max(1f, cult.GetMembers().Count * cult.GetAltarItems(args, null).Count / (float) args.Power);
    }

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-items";
        return Cult(entMan).GetAltarItems(args, null).Count > 0;
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteAnimation(args, Components);
    }
}

public sealed partial class ADTCultSpookRite : ADTCultSystemRite
{
    [DataField]
    public float Range = 4;

    [DataField]
    public EntProtoId Effect = "StatusEffectWoozy";

    [DataField]
    public ProtoId<HallucinationsPackPrototype> Hallucinations = "ADTCultHeavenPack";

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Shadowling/screech.ogg");

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteSpook(args, this);
    }
}

public sealed partial class ADTCultIlluminateRite : ADTCultSystemRite
{
    [DataField]
    public EntProtoId Prototype = "ADTEffectCultIllumination";

    [DataField]
    public float Range = 3;

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteIlluminate(args, this);
    }
}

public sealed partial class ADTCultReviveAnimalRite : ADTCultSystemRite
{
    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-animal";
        return Cult(entMan).IsDeadAnimal(args.Target);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteRejuvenate(args);
    }
}

public sealed partial class ADTCultSynthRite : ADTCultSystemRite
{
    [DataField]
    public EntProtoId Prototype = "PlayerBorgBattery";

    [DataField]
    public ProtoId<SiliconLawsetPrototype> Lawset = "ADTCultLawset";

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-human";
        return Cult(entMan).IsLivingHuman(args.Target);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteSynth(args, this);
    }
}

public sealed partial class ADTCultClownRite : ADTCultSystemRite
{
    [DataField]
    public ProtoId<StartingGearPrototype> Gear = "ClownGear";

    [DataField]
    public EntProtoId Effect = "StatusEffectClumsyClown";

    [DataField]
    public List<string> Slots = new()
    {
        "mask",
        "jumpsuit",
        "head",
        "outerClothing",
        "back",
        "shoes",
    };

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-human";
        return Cult(entMan).IsLivingHuman(args.Target);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteClown(args, this);
    }
}

public sealed partial class ADTCultChargeRite : ADTCultSystemRite
{
    [DataField]
    public float Range = 3;

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteCharge(args, Range);
    }
}

public sealed partial class ADTCultSongRite : ADTCultSystemRite
{
    [DataField(required: true)]
    public ADTCultSongKind Kind;

    [DataField]
    public float Range = 3;

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteSong(args, this);
    }
}

public sealed partial class ADTCultPortalRite : ADTCultSystemRite
{
    [DataField]
    public EntProtoId Portal = "ADTCultPortal";

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-beacon";
        return Cult(entMan).FindBeacon() != null;
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RitePortal(Portal);
    }
}

public sealed partial class ADTCultSkeletonRite : ADTCultSystemRite
{
    [DataField]
    public ProtoId<PolymorphPrototype> Polymorph = "ADTCultSkeleton";

    [DataField]
    public EntProtoId Smoke = "Smoke";

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        reason = "adt-cult-rite-need-human";
        return Cult(entMan).IsHuman(args.Target);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteSkeleton(args, this);
    }
}

public sealed partial class ADTCultNarsieRite : ADTCultSystemRite
{
    [DataField]
    public int Members = 4;

    [DataField]
    public TimeSpan SummonDelay = TimeSpan.FromSeconds(30);

    [DataField]
    public EntProtoId Omen = "ADTCultNarsieOmen";

    public override bool CanStart(IEntityManager entMan, ADTCultRiteArgs args, out LocId? reason)
    {
        return Cult(entMan).CanSummonNarsie(args, Members, out reason);
    }

    public override bool Invoke(IEntityManager entMan, ADTCultRiteArgs args)
    {
        return Cult(entMan).RiteNarsie(args, this);
    }
}
