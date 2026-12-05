//

using Content.Shared.Body;
using System.Linq;
using Content.Shared.Bed.Sleep;
using Content.Shared.Overlays;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Chat.Systems;
using Content.Server.Flash;
using Content.Server.Hands.Systems;
using Content.Server.Polymorph.Systems;
using Content.Server.Store.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Heretic;
using Content.Shared.Inventory;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Store.Components;
using Robust.Shared.Audio.Systems;
using Content.Shared.Popups;
using Robust.Shared.Random;
using Content.Shared.Body.Systems;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Content.Shared.Stunnable;
using Robust.Shared.Map;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.StatusEffect;
using Content.Shared.Throwing;
using Content.Server.Station.Systems;
using Content.Shared.Localizations;
using Robust.Shared.Audio;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;
using Content.Server.Heretic.EntitySystems;
using Content.Server.ADT.Heretic.EntitySystems;
using Content.Server.Actions;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.Temperature.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Server.Heretic.Components;
using Content.Shared.Temperature.Components;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.ADT.Heretic;
using Content.Shared.ADT.Heretic.Common;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Systems.Abilities;
using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Content.Shared.ADT.MartialArts;
using Content.Server.Cloning;
using Content.Shared.Chat;
using Content.Shared.Heretic.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Standing;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Body.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Heretic.Prototypes;
using Content.Shared.Tag;
using Robust.Server.Containers;

namespace Content.Server.Heretic.Abilities;

public sealed partial class HereticAbilitySystem : SharedHereticAbilitySystem
{
    // keeping track of all systems in a single file
    [Dependency] private StoreSystem _store = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private PolymorphSystem _poly = default!;
    [Dependency] private MobStateSystem _mobstate = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private DamageableSystem _dmg = default!;
    [Dependency] private SharedStaminaSystem _stam = default!;
    [Dependency] private SharedAudioSystem _aud = default!;
    [Dependency] private FlashSystem _flash = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private PhysicsSystem _phys = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ThrowingSystem _throw = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private ITileDefinitionManager _tileDefinitionManager = default!;
    [Dependency] private IComponentFactory _compFactory = default!;
    [Dependency] private ProtectiveBladeSystem _pblade = default!;
    [Dependency] private StatusEffectsSystem _statusEffect = default!;
    [Dependency] private Content.Shared.StatusEffectNew.StatusEffectsSystem _statusNew = default!;
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private TemperatureSystem _temperature = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private GunSystem _gun = default!;
    [Dependency] private RespiratorSystem _respirator = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private MansusGraspSystem _mansusGrasp = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private CloningSystem _cloning = default!;
    [Dependency] private MovementSpeedModifierSystem _modifier = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SleepingSystem _sleep = default!;
    [Dependency] private HereticTrackTargetSystem _trackTarget = default!;

    private static readonly ProtoId<HereticRitualPrototype> BladeBladeRitual = "BladeBlade";
    private static readonly SoundPathSpecifier LivingHeartBeatSound = new("/Audio/ADT/Heretic/heartbeat.ogg");
    private static readonly TimeSpan LivingHeartArrowDuration = TimeSpan.FromSeconds(2);

    private const float LivingHeartMaxSoundDistance = 50f;
    private const float LivingHeartSoundDropoff = 0.5f;
    private const float LivingHeartCasterVolume = -3f;
    private const float LeechingWalkUpdateInterval = 1f;
    private const float AscendedRustHealMultiplier = 10f;
    private float _accumulator;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EventHereticOpenStore>(OnStore);
        SubscribeLocalEvent<EventHereticMansusGrasp>(OnMansusGrasp);

        SubscribeLocalEvent<EventHereticLivingHeart>(OnLivingHeart);
        SubscribeLocalEvent<EventHereticLivingHeartActivate>(OnLivingHeartActivate);

        SubscribeLocalEvent<EventHereticMansusLink>(OnMansusLink);
        SubscribeLocalEvent<HereticMansusLinkDoAfter>(OnMansusLinkDoafter);
    }

    public override void InvokeTouchSpell<T>(Entity<T> ent, EntityUid user)
    {
        base.InvokeTouchSpell(ent, user);

        _chat.TrySendInGameICMessage(user, Loc.GetString(ent.Comp.Speech), InGameICChatType.Speak, false);

        if (Exists(ent.Comp.Action))
            _actions.SetCooldown(ent.Comp.Action.Value, ent.Comp.Cooldown);

        QueueDel(ent);
    }

    protected override void SpeakAbility(EntityUid ent, HereticActionComponent actionComp)
    {
        // shout the spell out
        if (!string.IsNullOrWhiteSpace(actionComp.MessageLoc))
            _chat.TrySendInGameICMessage(ent, Loc.GetString(actionComp.MessageLoc!), InGameICChatType.Speak, false);
    }

    private void OnStore(EventHereticOpenStore args)
    {
        if (!TryUseAbility(args))
            return;

        if (!Heretic.TryGetHereticComponent(args.Performer, out _, out var ent))
            return;

        if (!TryComp<StoreComponent>(ent, out var store))
            return;

        _store.ToggleUi(args.Performer, ent, store);
    }

    private void OnMansusGrasp(EventHereticMansusGrasp args)
    {
        if (!TryUseAbility(args, false))
            return;

        if (!Heretic.TryGetHereticComponent(args.Performer, out var heretic, out var ent))
            return;

        var uid = args.Performer;

        if (!TryComp<HandsComponent>(uid, out var handsComp))
            return;

        if (heretic.MansusGraspAction != EntityUid.Invalid)
        {
            foreach (var item in _hands.EnumerateHeld((uid, handsComp)))
            {
                if (HasComp<MansusGraspComponent>(item))
                    QueueDel(item);
            }
            heretic.MansusGraspAction = EntityUid.Invalid;
            return;
        }

        if (!_hands.TryGetEmptyHand((uid, handsComp), out var emptyHand))
        {
            // Empowered blades - infuse all of our blades that are currently in our inventory
            if (heretic is not { CurrentPath: "Blade", PathStage: >= 7 })
                return;

            if (!InfuseOurBlades())
                return;

            _actions.SetCooldown(args.Action.Owner, MansusGraspSystem.DefaultCooldown);
            _mansusGrasp.InvokeGrasp(uid, null);

            return;
        }

        var st = Spawn(GetMansusGraspProto((ent, heretic)), Transform(uid).Coordinates);

        if (!_hands.TryPickup(uid, st, emptyHand, animate: false, handsComp: handsComp))
        {
            Popup.PopupEntity(Loc.GetString("heretic-ability-fail"), uid, uid);
            QueueDel(st);
            return;
        }

        heretic.MansusGraspAction = args.Action.Owner;
        args.Handled = true;

        return;

        bool InfuseOurBlades()
        {
            if (!heretic.LimitedTransmutations.TryGetValue(BladeBladeRitual, out var blades))
                return false;

            var xformQuery = GetEntityQuery<TransformComponent>();
            var containerEnt = uid;
            if (_container.TryGetOuterContainer(uid, xformQuery.Comp(uid), out var container, xformQuery))
                containerEnt = container.Owner;

            var success = false;
            foreach (var blade in blades)
            {
                if (!EntityManager.EntityExists(blade))
                    continue;

                if (!_tag.HasTag(blade, "HereticBladeBlade"))
                    continue;

                if (TryComp(blade, out MansusInfusedComponent? infused) &&
                    infused.AvailableCharges >= infused.MaxCharges)
                    continue;

                if (!_container.TryGetOuterContainer(blade, xformQuery.Comp(blade), out var bladeContainer, xformQuery))
                    continue;

                if (bladeContainer.Owner != containerEnt)
                    continue;

                var newInfused = EnsureComp<MansusInfusedComponent>(blade);
                newInfused.AvailableCharges = newInfused.MaxCharges;
                success = true;
            }

            return success;
        }
    }

    private string GetMansusGraspProto(Entity<HereticComponent> ent)
    {
        if (ent.Comp is { CurrentPath: "Rust", PathStage: >= 2 })
            return "TouchSpellMansusRust";

        if (ent.Comp is { CurrentPath: "Sand", PathStage: >= 2 })
            return "TouchSpellMansusSand";

        return "TouchSpellMansus";
    }

    private void OnLivingHeart(EventHereticLivingHeart args)
    {
        if (!TryUseAbility(args))
            return;

        if (!Heretic.TryGetHereticComponent(args.Performer, out var heretic, out var mind))
            return;

        if (!TryComp<UserInterfaceComponent>(mind, out var uic))
            return;

        var uid = args.Performer;

        if (heretic.SacrificeTargets.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("heretic-livingheart-notargets"), uid, uid);
            return;
        }

        _ui.OpenUi((mind, uic), HereticLivingHeartKey.Key, uid);
    }

    private void OnLivingHeartActivate(EventHereticLivingHeartActivate args)
    {
        string loc;

        var target = GetEntity(args.Target);
        if (target == null)
            return;

        if (!TryComp<MobStateComponent>(target, out var mobstate))
            return;

        var uid = args.Actor;

        var state = mobstate.CurrentState;
        var locstate = state.ToString().ToLower();

        var ourMapCoords = _transform.GetMapCoordinates(uid);
        var targetMapCoords = _transform.GetMapCoordinates(target.Value);

        if (_map.IsPaused(targetMapCoords.MapId))
            loc = Loc.GetString("heretic-livingheart-unknown");
        else if (targetMapCoords.MapId != ourMapCoords.MapId)
            loc = Loc.GetString("heretic-livingheart-faraway", ("state", locstate));
        else
        {
            var targetStation = _station.GetOwningStation(target);
            var ownStation = _station.GetOwningStation(uid);

            var isOnStation = targetStation != null && targetStation == ownStation;

            var ang = Angle.Zero;
            if (_map.TryFindGridAt(_transform.GetMapCoordinates(Transform(uid)), out var grid, out var _))
                ang = Transform(grid).LocalRotation;

            var vector = targetMapCoords.Position - ourMapCoords.Position;
            var direction = (vector.ToWorldAngle() - ang).GetDir();

            var locdir = ContentLocalizationManager.FormatDirection(direction).ToLower();

            loc = Loc.GetString(isOnStation ? "heretic-livingheart-onstation" : "heretic-livingheart-offstation",
                ("state", locstate),
                ("direction", locdir));

            var distance = vector.Length();

            if (isOnStation && distance <= LivingHeartMaxSoundDistance)
                _aud.PlayGlobal(LivingHeartBeatSound, target.Value, AudioParams.Default.WithVolume(-distance * LivingHeartSoundDropoff)); // steep dropoff so it's more impactful when they're close

            RaiseNetworkEvent(new LivingHeartArrowEvent(targetMapCoords, LivingHeartArrowDuration), uid);
            _trackTarget.ShowBeam(uid, target.Value);
        }

        Popup.PopupEntity(loc, uid, uid, PopupType.Medium);
        _aud.PlayGlobal(LivingHeartBeatSound, uid, AudioParams.Default.WithVolume(LivingHeartCasterVolume));
    }

    // ADT: radio channel instead of CollectiveMind
    public static readonly ProtoId<RadioChannelPrototype> MansusLinkChannel = "Mansus";

    public void AddMansusLink(EntityUid target)
    {
        EnsureComp<ActiveRadioComponent>(target).Channels.Add(MansusLinkChannel);
        EnsureComp<IntrinsicRadioReceiverComponent>(target);
        EnsureComp<IntrinsicRadioTransmitterComponent>(target).Channels.Add(MansusLinkChannel);
    }

    public bool HasMansusLink(EntityUid target)
    {
        return TryComp<IntrinsicRadioTransmitterComponent>(target, out var transmitter) &&
               transmitter.Channels.Contains(MansusLinkChannel);
    }

    private void OnMansusLink(EventHereticMansusLink args)
    {
        if (!TryUseAbility(args))
            return;

        var ent = args.Performer;

        var denial = new BeforeCastTouchSpellEvent(args.Target);
        RaiseLocalEvent(args.Target, denial, true);

        if (denial.Cancelled)
            return;

        if (!HasComp<MindContainerComponent>(args.Target))
        {
            Popup.PopupEntity(Loc.GetString("heretic-manselink-fail-nomind"), ent, ent);
            return;
        }

        if (HasMansusLink(args.Target))
        {
            Popup.PopupEntity(Loc.GetString("heretic-manselink-fail-exists"), ent, ent);
            return;
        }

        var dargs = new DoAfterArgs(EntityManager, ent, 5f, new HereticMansusLinkDoAfter(args.Target), ent, args.Target)
        {
            Broadcast = true,
            BreakOnDamage = true,
            BreakOnMove = true,
            BreakOnWeightlessMove = true,
            MultiplyDelay = false
        };
        Popup.PopupEntity(Loc.GetString("heretic-manselink-start"), ent, ent);
        Popup.PopupEntity(Loc.GetString("heretic-manselink-start-target"), args.Target, args.Target, PopupType.MediumCaution);
        DoAfter.TryStartDoAfter(dargs);
    }

    private void OnMansusLinkDoafter(HereticMansusLinkDoAfter args)
    {
        if (args.Cancelled)
            return;

        AddMansusLink(args.Target);

        // this "* 1000f" (divided by 1000 in FlashSystem) is gonna age like fine wine :clueless:
        // updated: get upstream'ed you clanker
        _flash.Flash(args.Target, null, null, TimeSpan.FromSeconds(2f), 0f, false, true, stunDuration: TimeSpan.FromSeconds(1f));
    }

    private float GetFleshHealMultiplier(Entity<MartialArtModifiersComponent> ent)
    {
        var mult = 1f;
        const MartialArtModifierType type = MartialArtModifierType.Healing;
        foreach (var data in ent.Comp.Data.Where(x => (x.Type & type) != 0))
        {
            mult *= data.Multiplier;
        }

        foreach (var (_, limit) in ent.Comp.MinMaxModifiersMultipliers.Where(x => (x.Key & type) != 0))
        {
            mult = Math.Clamp(mult, limit.X, limit.Y);
        }

        return mult;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var bloodQuery = GetEntityQuery<BloodstreamComponent>();

        var fleshQuery = EntityQueryEnumerator<FleshPassiveComponent, MartialArtModifiersComponent, DamageableComponent>();
        while (fleshQuery.MoveNext(out var uid, out var flesh, out var modifiers, out var dmg))
        {
            flesh.Accumulator += frameTime;

            if (flesh.Accumulator < flesh.HealInterval)
                continue;

            flesh.Accumulator = 0f;

            var mult = GetFleshHealMultiplier((uid, modifiers));

            var realMult = mult - 1;

            if (realMult <= 0f)
                continue;

            var toHeal = -realMult * AllDamage;
            var boneHeal = -realMult * flesh.BoneHealMultiplier;
            var painHeal = -realMult * flesh.PainHealMultiplier;
            var woundHeal = -realMult * flesh.WoundHealMultiplier;
            var bloodHeal = realMult * flesh.BloodHealMultiplier;
            var bleedHeal = -realMult * flesh.BleedReductionMultiplier;

            IHateWoundMed((uid, dmg, null), toHeal, boneHeal, painHeal, woundHeal, bloodHeal, bleedHeal);
        }

        var rustChargeQuery = EntityQueryEnumerator<RustObjectsInRadiusComponent, TransformComponent>();
        while (rustChargeQuery.MoveNext(out var uid, out var rust, out var xform))
        {
            if (rust.NextRustTime > Timing.CurTime)
                continue;

            rust.NextRustTime = Timing.CurTime + rust.RustPeriod;
            RustObjectsInRadius(_transform.GetMapCoordinates(uid, xform),
                rust.RustRadius,
                rust.TileRune,
                rust.LookupRange,
                rust.RustStrength);
        }

        var rustBringerQuery = EntityQueryEnumerator<RustbringerComponent, TransformComponent>();
        while (rustBringerQuery.MoveNext(out var rustBringerUid, out var rustBringer, out var xform))
        {
            rustBringer.Accumulator += frameTime;

            if (rustBringer.Accumulator < rustBringer.Delay)
                continue;

            rustBringer.Accumulator = 0f;

            if (!IsTileRust(xform.Coordinates, out _))
                continue;

            Spawn(rustBringer.Effect, xform.Coordinates);
            CleanseRustStatusEffects(rustBringerUid);
        }

        _accumulator += frameTime;

        if (_accumulator < LeechingWalkUpdateInterval)
            return;

        _accumulator = 0f;

        var damageableQuery = GetEntityQuery<DamageableComponent>();
        var temperatureQuery = GetEntityQuery<TemperatureComponent>();
        var staminaQuery = GetEntityQuery<StaminaComponent>();
        var statusQuery = GetEntityQuery<StatusEffectsComponent>();
        var resiratorQuery = GetEntityQuery<RespiratorComponent>();
        var hereticQuery = GetEntityQuery<HereticComponent>();
        var ghoulQuery = GetEntityQuery<GhoulComponent>();

        var leechQuery = EntityQueryEnumerator<LeechingWalkComponent, MindContainerComponent, TransformComponent>();
        while (leechQuery.MoveNext(out var uid, out var leech, out var mindContainer, out var xform))
        {
            if (!IsTileRust(xform.Coordinates, out _))
                continue;

            damageableQuery.TryComp(uid, out var damageable);

            var multiplier = 2f;
            var boneHeal = FixedPoint2.Zero;
            var shouldHeal = true;
            if (hereticQuery.TryComp(mindContainer.Mind, out var heretic))
            {
                if (heretic.PathStage >= 7)
                {
                    if (heretic.Ascended)
                    {
                        multiplier = AscendedRustHealMultiplier;
                        if (resiratorQuery.TryComp(uid, out var respirator))
                        {
                            _respirator.UpdateSaturation(uid,
                                respirator.MaxSaturation - respirator.MinSaturation,
                                respirator);
                        }

                        if (damageable != null && damageable.TotalDamage < FixedPoint2.Epsilon)
                        {
                            // ADT: no RestoreBody/shitmed, stop healing
                            shouldHeal = false;
                        }
                    }
                    else
                        multiplier = 3f;

                    boneHeal = leech.BoneHeal * multiplier;
                }
            }
            else if (ghoulQuery.HasComp(uid))
                multiplier = 3f;

            var otherHeal = boneHeal;

            var toHeal = leech.ToHeal * multiplier;

            if (shouldHeal && damageable != null)
            {
                IHateWoundMed((uid, damageable, null),
                    toHeal,
                    boneHeal,
                    otherHeal,
                    otherHeal,
                    leech.BloodHeal * multiplier,
                    null);
            }

            if (bloodQuery.TryComp(uid, out var blood))
                _blood.FlushChemicals((uid, blood), leech.ChemPurgeRate * multiplier, leech.ExcludedReagent);

            if (temperatureQuery.TryComp(uid, out var temperature))
                _temperature.ForceChangeTemperature(uid, leech.TargetTemperature, temperature);

            if (staminaQuery.TryComp(uid, out var stamina) && stamina.StaminaDamage > 0)
            {
                _stam.TakeStaminaDamage(uid,
                    -float.Min(leech.StaminaHeal * multiplier, stamina.StaminaDamage),
                    stamina,
                    visual: false);
            }

            if (statusQuery.TryComp(uid, out var status))
            {
                var reduction = leech.StunReduction * multiplier;
                _statusEffect.TryRemoveTime(uid, "Stun", reduction, status);
                _statusEffect.TryRemoveTime(uid, "KnockedDown", reduction, status);

                _statusEffect.TryRemoveStatusEffect(uid, "Pacified", status);
                _statusEffect.TryRemoveStatusEffect(uid, "ForcedSleep", status);
                _statusEffect.TryRemoveStatusEffect(uid, "SlowedDown", status);
                _statusEffect.TryRemoveStatusEffect(uid, "BlurryVision", status);
                _statusNew.TryRemoveStatusEffect(uid, BlindnessSystem.BlindingStatusEffect); // ADT: new blindness system
                _statusEffect.TryRemoveStatusEffect(uid, "SeeingRainbows", status);
            }
        }
    }
}
