//

using Content.Shared.Medical;
using Content.Server.Body.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Heretic;
using Content.Shared.StatusEffect;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using System.Linq;
using Content.Shared.Humanoid;
using Content.Server.ADT.Heretic.EntitySystems.PathSpecific;
using Content.Server.ADT.Heretic.EntitySystems.PathSpecific;
using Content.Server.Heretic.Abilities;
using Content.Server.Medical;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems;
using Content.Shared.Damage;
using Content.Shared.Heretic.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Stunnable;

namespace Content.Server.Heretic.EntitySystems;

public sealed class HereticCombatMarkSystem : SharedHereticCombatMarkSystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedDoorSystem _door = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly BloodstreamSystem _blood = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedStaminaSystem _stamina = default!;
    [Dependency] private readonly ProtectiveBladeSystem _pbs = default!;
    [Dependency] private readonly VoidCurseSystem _voidcurse = default!;
    [Dependency] private readonly VomitSystem _vomit = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly PullingSystem _pulling = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly StarMarkSystem _starMark = default!;
    [Dependency] private readonly HereticAbilitySystem _ability = default!;
    [Dependency] private readonly HereticSystem _heretic = default!;
    [Dependency] private readonly Content.Shared.StatusEffectNew.StatusEffectsSystem _statusNew = default!;
    [Dependency] private readonly Content.Shared.StatusEffect.StatusEffectsSystem _statusEffect = default!;
    [Dependency] private readonly Content.Server.ADT.Heretic.Systems.SandSystem _sand = default!;
    [Dependency] private readonly SharedSandSystem _sandShared = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HereticCombatMarkComponent, ComponentStartup>(OnStart);
        SubscribeLocalEvent<HereticCombatMarkComponent, ComponentRemove>(OnRemove);

        SubscribeLocalEvent<HereticCosmicMarkComponent, ComponentRemove>(OnCosmicRemove);
    }

    public override bool ApplyMarkEffect(EntityUid target,
        HereticCombatMarkComponent mark,
        string? path,
        EntityUid user,
        HereticComponent heretic)
    {
        if (!base.ApplyMarkEffect(target, mark, path, user, heretic))
            return false;

        switch (path)
        {
            case "Ash":
                _stamina.TakeStaminaDamage(target, 6f * mark.Repetitions);

                var dmg = new DamageSpecifier
                {
                    DamageDict =
                    {
                        { "Heat", 3f * mark.Repetitions },
                    },
                };

                _damageable.TryChangeDamage(target, dmg, origin: user);
                break;

            case "Blade":
                _pbs.AddProtectiveBlade(user);
                break;

            case "Flesh":
                {
                    _ability.CreateFleshMimic(target, user, false, true, 50, null);
                }
                break;

            case "Lock":
                // bolts nearby doors + denies access
                var lookup = _lookup.GetEntitiesInRange(target, 5f);
                foreach (var door in lookup)
                {
                    if (!TryComp<DoorBoltComponent>(door, out var doorComp))
                        continue;
                    _door.SetBoltsDown((door, doorComp), true);
                }
                _statusNew.TryAddStatusEffectDuration(target, "LockMarkedStatusEffect", TimeSpan.FromSeconds(20));
                _audio.PlayPvs(new SoundPathSpecifier("/Audio/ADT/Heretic/hereticknock.ogg"), target);
                break;

            case "Rust":
                _vomit.Vomit(target);
                _stun.TryKnockdown(target, TimeSpan.FromSeconds(20), true);
                break;

            case "Void":
                _voidcurse.DoCurse(target, 3);
                break;

            case "Cosmos":
                if (!TryComp(target, out HereticCosmicMarkComponent? cosmicMark))
                    break;

                var targetCoords = Transform(target).Coordinates;
                _starMark.SpawnCosmicField(targetCoords, heretic.PathStage);

                if (Exists(cosmicMark.CosmicDiamondUid))
                {
                    Spawn(cosmicMark.CosmicCloud, targetCoords);
                    var newCoords = Transform(cosmicMark.CosmicDiamondUid.Value).Coordinates;
                    _pulling.StopAllPulls(target);
                    _transform.SetCoordinates(target, newCoords);
                    Spawn(cosmicMark.CosmicCloud, newCoords);
                    Del(cosmicMark.CosmicDiamondUid.Value);
                }

                _stun.TryUpdateParalyzeDuration(target, cosmicMark.ParalyzeTime);
                break;

            case "Moon":
                if (TryComp<StatusEffectsComponent>(target, out var moonStatus))
                {
                    _statusEffect.TryAddStatusEffect(target, "Jitter", TimeSpan.FromSeconds(30), true, moonStatus);
                    _statusEffect.TryAddStatusEffect(target, "SlurredSpeech", TimeSpan.FromSeconds(10), true, moonStatus);
                }
                _damageable.TryChangeDamage(target,
                    new DamageSpecifier
                    {
                        DamageDict =
                        {
                            { "Cellular", 25f },
                        },
                    },
                    origin: user);
                break;

            case "Sand":
                _stamina.TakeStaminaDamage(target, 20f);
                var glass = _sand.SpawnHourglass(Transform(target).Coordinates, user, 32f, "SandHourglass");
                if (TryComp(glass, out SandHourglassComponent? glassComp))
                    _sand.RecordTarget((glass, glassComp), target);
                if (TryComp(user, out SandComponent? sandMark))
                    _sandShared.GainSand((user, sandMark), 1);
                break;

            default:
                return false;
        }

        var repetitions = mark.Repetitions - 1;
        if (repetitions <= 0)
            return true;

        // transfers the mark to the next nearby person
        var look = _lookup.GetEntitiesInRange(target, 5f, flags: LookupFlags.Dynamic)
            .Where(x => x != target && HasComp<HumanoidProfileComponent>(x) && !_heretic.IsHereticOrGhoul(x))
            .ToList();
        if (look.Count == 0)
            return true;

        _random.Shuffle(look);
        var lookent = look.First();

        var markComp = EnsureComp<HereticCombatMarkComponent>(lookent);
        markComp.DisappearTime = markComp.MaxDisappearTime;
        markComp.Path = path;
        markComp.Repetitions = repetitions;
        Dirty(lookent, markComp);
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted)
            return;

        foreach (var comp in EntityQuery<HereticCombatMarkComponent>())
        {
            if (_timing.CurTime > comp.Timer)
                RemComp(comp.Owner, comp);
        }
    }

    private void OnStart(Entity<HereticCombatMarkComponent> ent, ref ComponentStartup args)
    {
        if (ent.Comp.Timer == TimeSpan.Zero)
            ent.Comp.Timer = _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.DisappearTime);
    }

    private void OnRemove(Entity<HereticCombatMarkComponent> ent, ref ComponentRemove args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        RemComp<HereticCosmicMarkComponent>(ent.Owner);
    }

    private void OnCosmicRemove(Entity<HereticCosmicMarkComponent> ent, ref ComponentRemove args)
    {
        if (TerminatingOrDeleted(ent.Comp.CosmicDiamondUid))
            return;

        Del(ent.Comp.CosmicDiamondUid);
    }
}
