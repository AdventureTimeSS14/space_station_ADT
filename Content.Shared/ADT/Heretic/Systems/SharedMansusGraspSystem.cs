//

using Content.Shared.ADT.Heretic.Components.Moon;
using Content.Shared.ADT.Chaplain.Components;
using Content.Shared.Damage.Components;
using Content.Server.Heretic.Components.PathSpecific;
using Content.Shared.ADT.Silicon.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.ADT.Heretic.Systems.Moon;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.BackStab;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Heretic;
using Content.Shared.Heretic.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StatusEffect;
using Content.Shared.Stunnable;
using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Content.Shared.Wall;

namespace Content.Shared.ADT.Heretic.Systems;

public abstract class SharedMansusGraspSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IComponentFactory _compFactory = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedMapSystem _mapMan = default!;

    [Dependency] private SharedDoorSystem _door = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private StatusEffectsSystem _statusEffect = default!;
    [Dependency] private StatusEffectNew.StatusEffectsSystem _statusNew = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BackStabSystem _backstab = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedVoidCurseSystem _voidCurse = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedStarMarkSystem _starMark = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private Content.Shared.Access.Systems.AccessReaderSystem _access = default!;
    [Dependency] private Content.Shared.Vehicle.Systems.VehicleSystem _vehicle = default!;
    [Dependency] private Content.Shared.Mech.EntitySystems.SharedMechSystem _mech = default!;
    [Dependency] private Content.Shared.Power.EntitySystems.SharedBatterySystem _battery = default!;
    [Dependency] private Content.Shared.Lock.LockSystem _lock = default!;
    [Dependency] private SharedHereticSystem _heretic = default!;
    [Dependency] private SharedSandSystem _sand = default!;
    public bool TryApplyGraspEffectAndMark(EntityUid user,
        HereticComponent hereticComp,
        EntityUid target,
        EntityUid? grasp,
        out bool triggerGrasp)
    {
        triggerGrasp = true;

        if (hereticComp.CurrentPath == null)
            return true;

        if (hereticComp.PathStage >= 2)
        {
            if (!ApplyGraspEffect(user, hereticComp, target, grasp, out var applyMark, out triggerGrasp))
                return false;

            if (!applyMark)
                return true;
        }

        if (hereticComp.PathStage >= 4 && HasComp<StatusEffectsComponent>(target))
        {
            var markComp = EnsureComp<HereticCombatMarkComponent>(target);
            markComp.DisappearTime = markComp.MaxDisappearTime;
            markComp.Path = hereticComp.CurrentPath;
            markComp.Repetitions = hereticComp.CurrentPath == "Ash" ? 5 : 1;
            Dirty(target, markComp);

            if (hereticComp.CurrentPath == "Cosmos")
            {
                var cosmosMark = EnsureComp<HereticCosmicMarkComponent>(target);
                cosmosMark.CosmicDiamondUid = Spawn(cosmosMark.CosmicDiamond, Transform(target).Coordinates);
                _transform.AttachToGridOrMap(cosmosMark.CosmicDiamondUid.Value);
            }
        }

        return true;
    }

    public bool ApplyGraspEffect(EntityUid performer,
        HereticComponent heretic,
        EntityUid target,
        EntityUid? grasp,
        out bool applyMark,
        out bool triggerGrasp)
    {
        applyMark = true;
        triggerGrasp = true;

        switch (heretic.CurrentPath)
        {
            case "Ash":
            {
                var timeSpan = TimeSpan.FromSeconds(5f);
                _statusNew.TryAddStatusEffectDuration(target,
                    BlindnessSystem.BlindingStatusEffect,
                    timeSpan);
                break;
            }

            case "Blade":
            {
                if (grasp != null && heretic.PathStage >= 7 && _tag.HasTag(target, "HereticBladeBlade"))
                {
                    // empowering blades and shit
                    var infusion = EnsureComp<MansusInfusedComponent>(target);
                    infusion.AvailableCharges = infusion.MaxCharges;
                    break;
                }

                // small stun if the person is looking away or laying down
                if (!HasComp<ChaplainComponent>(target) && _backstab.TryBackstab(target, performer, Angle.FromDegrees(45d)))
                {
                    _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(1.5f));
                    _damage.TryChangeDamage(target,
                        new DamageSpecifier(_proto.Index<DamageTypePrototype>("Slash"), 10),
                        ignoreResistances: true,
                        origin: performer);
                }

                break;
            }

            case "Lock":
            {
                var knock = new SoundPathSpecifier("/Audio/ADT/Heretic/hereticknock.ogg");
                if (TryComp<DoorComponent>(target, out var door))
                {
                    if (TryComp<DoorBoltComponent>(target, out var doorBolt))
                        _door.SetBoltsDown((target, doorBolt), false);

                    _door.StartOpening(target, door);
                    _audio.PlayPredicted(knock, target, performer);
                    _popup.PopupEntity(Loc.GetString("heretic-lock-unlocked"), performer, performer);
                    break;
                }

                if (HasComp<Content.Shared.Mech.Components.MechComponent>(target))
                {
                    _vehicle.TryExit(target);
                    _audio.PlayPredicted(knock, target, performer);
                    _popup.PopupEntity(Loc.GetString("heretic-lock-unlocked"), performer, performer);
                    break;
                }

                if (TryComp<Content.Shared.Lock.LockComponent>(target, out var lockComp) && lockComp.Locked)
                {
                    _lock.Unlock(target, performer, lockComp);
                    _audio.PlayPredicted(knock, target, performer);
                    _popup.PopupEntity(Loc.GetString("heretic-lock-unlocked"), performer, performer);
                    break;
                }

                if (HasComp<Content.Shared.Access.Components.AccessReaderComponent>(target) && !HasComp<Content.Shared.Mobs.Components.MobStateComponent>(target))
                {
                    if (TryComp<Content.Shared.Access.Components.AccessReaderComponent>(target, out var reader))
                        _access.TryClearAccesses((target, reader));
                    _audio.PlayPredicted(knock, target, performer);
                    _popup.PopupEntity(Loc.GetString("heretic-lock-unlocked"), performer, performer);
                    break;
                }
                break;
            }

            case "Flesh":
            {
                if (TryComp<MobStateComponent>(target, out var mobState) && mobState.CurrentState != MobState.Alive &&
                    !HasComp<BorgChassisComponent>(target))
                {
                    if (HasComp<ChaplainComponent>(target))
                    {
                        if (_net.IsServer)
                            _popup.PopupEntity(Loc.GetString("heretic-ability-fail-target-chaplain"), performer, performer);
                        break;
                    }

                    if (HasComp<GhoulComponent>(target))
                    {
                        if (_net.IsServer)
                            _popup.PopupEntity(Loc.GetString("heretic-ability-fail-target-ghoul"), performer, performer);
                        break;
                    }

                    if (!_mind.TryGetMind(target, out _, out _))
                    {
                        if (_net.IsServer)
                            _popup.PopupEntity(Loc.GetString("heretic-ability-fail-target-no-mind"), performer, performer);
                        break;
                    }

                    if (CountBoundGhouls(performer) >= GetGhoulLimit(performer))
                    {
                        if (_net.IsServer)
                            _popup.PopupEntity(Loc.GetString("heretic-ability-fail-ghoul-limit"), performer, performer);
                        break;
                    }

                    EnsureComp<HereticMinionComponent>(target).BoundHeretic = performer;

                    var ghoul = _compFactory.GetComponent<GhoulComponent>();
                    ghoul.TotalHealth = 85;
                    ghoul.GiveBlade = true;

                    AddComp(target, ghoul);
                    applyMark = false;
                    triggerGrasp = false;
                }

                break;
            }

            case "Void":
            {
                _voidCurse.DoCurse(target, 2);
                break;
            }

            case "Rust":
            {
                if (TryComp(target, out StationAiHolderComponent? aiHolder)) // Kill AI
                    QueueDel(aiHolder.Slot.ContainerSlot?.ContainedEntity);
                else if (HasComp<RustGraspComponent>(grasp) && (HasComp<WallComponent>(target) || _tag.HasTag(target, "Catwalk")) ||
                         HasComp<HereticRitualRuneComponent>(
                             target)) // If we have rust grasp and targeting a wall (or a catwalk) - do nothing, let other methods handle that. Also don't damage transmutation rune.
                    return false;
                else if (TryComp(target, out DamageableComponent? mechDamageable) && HasComp<Content.Shared.Mech.Components.MechComponent>(target))
                {
                    _damage.TryChangeDamage((target, mechDamageable),
                        new DamageSpecifier(_proto.Index<DamageTypePrototype>("Shock"), 1000),
                        ignoreResistances: true,
                        origin: performer);

                    _battery.SetChargeCooldown((target, null), TimeSpan.FromSeconds(22));
                }
                else if (TryComp(target, out DamageableComponent? damageable) && // Is it even damageable?
                         !_tag.HasTag(target, "Meat") && // Is it not organic body part or organ?
                         !HasComp<ShadowCloakEntityComponent>(target) && // No instakilling shadow cloak heretics
                         (!HasComp<MobStateComponent>(target) || HasComp<SiliconComponent>(target) ||
                          HasComp<BorgChassisComponent>(target) ||
                          _tag.HasTag(target, "Bot"))) // Check for ingorganic target
                {
                    _damage.TryChangeDamage((target, damageable),
                        new DamageSpecifier(_proto.Index<DamageGroupPrototype>("Brute"), 500),
                        ignoreResistances: true,
                        origin: performer);
                }

                break;
            }

            case "Cosmos":
            {
                if (_starMark.TryApplyStarMark(target))
                    _starMark.SpawnCosmicField(Transform(performer).Coordinates, heretic.PathStage);
                break;
            }
            case "Moon":
            {
                _statusNew.TryAddStatusEffectDuration(performer, "MoonGraspHideStatusEffect", TimeSpan.FromSeconds(15));
                if (target == performer)
                    break;
                if (HasComp<MoonLunaticComponent>(target))
                    break;
                if (_heretic.IsHereticOrGhoul(target))
                    break;
                if (HasComp<StatusEffectsComponent>(target))
                {
                    var sanity = EnsureComp<HereticSanityComponent>(target);
                    sanity.Current = Math.Max(0f, sanity.Current - 30f);
                    Dirty(target, sanity);
                    if (heretic.PathStage >= 3)
                        _statusNew.TryAddStatusEffectDuration(target, "MoonMarkStatusEffect", TimeSpan.FromSeconds(30));
                    _statusNew.TryAddStatusEffectDuration(target, "MoonConfusedStatusEffect", TimeSpan.FromSeconds(30));
                    EntityManager.System<SharedMoonHallucinationSystem>().CauseHallucinations(target, 2, 15f, false);
                }
                break;
            }
            case "Sand":
            {
                _sand.ApplyDrought(target, TimeSpan.FromSeconds(8));
                _sand.GraspHarvest(performer);
                break;
            }
            default:
                return true;
        }

        return true;
    }

    public int GetGhoulLimit(EntityUid heretic)
    {
        if (TryComp(heretic, out FleshGhoulLimitComponent? limit))
            return limit.Limit;

        return 3;
    }

    public int CountBoundGhouls(EntityUid heretic)
    {
        var count = 0;
        var query = EntityQueryEnumerator<HereticMinionComponent, GhoulComponent>();
        while (query.MoveNext(out _, out var minion, out _))
        {
            if (minion.BoundHeretic == heretic && !TerminatingOrDeleted(minion.Owner))
                count++;
        }

        return count;
    }

    public float GetAreaGraspRange(Entity<AreaMansusGraspComponent> ent, float time)
    {
        var blend = MathF.Pow(time / (float) ent.Comp.ChannelTime.TotalSeconds, ent.Comp.Slope);
        return MathHelper.Lerp(ent.Comp.MinRange, ent.Comp.MaxRange, blend);
    }

    public TimeSpan CalculateAreaGraspCooldown(float baseCooldown, int hitCount, float range, float multiplier = 2f)
    {
        var cd = baseCooldown *
            MathF.Pow(multiplier, -hitCount) *
            MathF.Pow(range / 5f, 2f);
        return TimeSpan.FromSeconds(MathF.Max(cd, 2f));
    }
}
