using System.Linq;
using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Server.Polymorph.Components;
using Content.Shared.ADT.Devil;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.ThermalVision;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Camera;
using Content.Shared.Chat;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Flash;
using Content.Shared.Ghost.Components;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Speech.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Temperature.Components;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private InitialBodySystem _initialBody = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private MovementModStatusSystem _movementStatus = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private OrganRelationSystem _organRelation = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedCameraRecoilSystem _recoil = default!;
    [Dependency] private SharedCreamPieSystem _creamPie = default!;
    [Dependency] private SharedEyeSystem _eyes = default!;
    [Dependency] private SharedFlashSystem _flash = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private SharedNightVisionSystem _nightVision = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedThermalVisionSystem _thermalVision = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private static readonly TimeSpan BodyCheckDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RelationshipCheckDelay = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan RelationshipReactionDelay = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan LoveGrace = TimeSpan.FromSeconds(30);
    private static readonly ProtoId<DamageTypePrototype> BurnDamage = "Heat";
    private static readonly ProtoId<DamageTypePrototype> WithdrawalDamage = "Blunt";
    private static readonly ProtoId<OrganCategoryPrototype> LeftHand = "HandLeft";
    private static readonly ProtoId<OrganCategoryPrototype> RightHand = "HandRight";

    private TimeSpan _nextBodyCheck;
    private TimeSpan _nextRelationshipCheck;

    private void UpdateTerms(TimeSpan now)
    {
        if (now >= _nextBodyCheck)
        {
            _nextBodyCheck = now + BodyCheckDelay;
            UpdateBodyChanges(now);
            UpdateVision(now);
            UpdateGrants(now);
        }

        if (now >= _nextRelationshipCheck)
        {
            _nextRelationshipCheck = now + RelationshipCheckDelay;
            UpdateRelationships(now);
        }
    }

    private ADTDevilRoleComponent? GetCreditorRole(ADTDevilSoulComponent sale)
    {
        return _roles.MindHasRole<ADTDevilRoleComponent>(sale.Creditor, out var role) ? role.Value.Comp2 : null;
    }

    private void ExecuteReadyTerms(ADTDevilSoulComponent sale, TimeSpan now)
    {
        var role = GetCreditorRole(sale);
        var cues = new HashSet<EntityUid>();
        var index = 0;

        while (index < sale.PendingTerms.Count)
        {
            var term = sale.PendingTerms[index];
            if (term.ReadyAt is not { } ready || ready > now)
            {
                index++;
                continue;
            }

            sale.PendingTerms.RemoveAt(index);
            var target = ResolveTermTarget(sale, term);

            string failure;
            if (TerminatingOrDeleted(target) || Transform(target).GridUid != term.Grid)
            {
                failure = "adt-devil-contract-term-target-moved";
            }
            else if (role == null || !CanApplyEffect(term.Choice, target, role, sale.IsTestContract))
            {
                failure = "adt-devil-contract-term-incompatible";
            }
            else if (!ExecuteEffect(sale, term.Choice, target, role))
            {
                failure = "adt-devil-contract-term-blocked";
            }
            else
            {
                if (term.Choice.Effect == DevilContractEffect.CancelContracts)
                    index = 0;

                if (cues.Add(target) && !TerminatingOrDeleted(target))
                    PlayExecutionCue(target, role);

                var receipt = Loc.GetString("adt-devil-contract-term-completed", ("term", term.Description));
                NotifyMind(sale.Creditor, receipt);

                if (!sale.IsTestContract)
                    NotifyMind(sale.SellerMind, receipt);

                continue;
            }

            var message = Loc.GetString(failure, ("term", term.Description));
            NotifyMind(sale.Creditor, message);

            if (!sale.IsTestContract)
                NotifyMind(sale.SellerMind, message);
        }
    }

    private EntityUid ResolveTermTarget(ADTDevilSoulComponent sale, DevilContractTerm term)
    {
        var target = term.Target;
        if (term.Choice.Target == NetEntity.Invalid)
        {
            var seller = CompOrNull<MindComponent>(sale.SellerMind);
            var ghost = seller?.VisitingEntity ?? seller?.OwnedEntity;

            if (sale.SignedAsGhost)
                target = ghost is { } observer && HasComp<GhostComponent>(observer) ? observer : sale.SellerEntity;
            else
                target = sale.Body;
        }

        if (TryComp<ADTDevilContractPolymorphComponent>(target, out var temporary)
            && !TerminatingOrDeleted(temporary.Form)
            && TryComp<PolymorphedEntityComponent>(temporary.Form, out var morph)
            && morph.Parent == target
            && !morph.Reverted)
        {
            target = temporary.Form;
        }

        return target;
    }

    private void PlayExecutionCue(EntityUid target, ADTDevilRoleComponent role)
    {
        var coordinates = _transform.GetMoverCoordinates(target);
        SpawnAtPosition(role.ContractPuff, coordinates);
        _audio.PlayPvs(role.ContractSuddenSound, coordinates);
    }

    private bool NotifyMind(EntityUid? mind, string message, bool log = false)
    {
        if (!TryComp<MindComponent>(mind, out var state) || !_players.TryGetSessionById(state.UserId, out var session))
            return false;

        _chatManager.DispatchServerMessage(session, message, suppressLog: !log);
        return true;
    }

    private bool CanApplyEffect(DevilContractChoice choice, EntityUid target, ADTDevilRoleComponent role, bool preview = false)
    {
        var alive = HasComp<MobStateComponent>(target) && !_mobState.IsDead(target);

        return choice.Effect switch
        {
            DevilContractEffect.Stun
                or DevilContractEffect.Knockdown
                or DevilContractEffect.SuperSlip
                or DevilContractEffect.Electrocute
                or DevilContractEffect.BackwardsSpeech
                or DevilContractEffect.WhiteFlash => alive,
            DevilContractEffect.CreamPie => alive && HasComp<CreamPiedComponent>(target),
            DevilContractEffect.Burn => alive && HasComp<DamageableComponent>(target),
            DevilContractEffect.RestoreLeftHand => alive && HasInitialOrgan(target, LeftHand),
            DevilContractEffect.RestoreRightHand => alive && HasInitialOrgan(target, RightHand),
            DevilContractEffect.Silence => alive && _statusEffects.CanAddStatusEffect(target, role.MuteStatus),
            DevilContractEffect.BloodHaste => alive && _statusEffects.CanAddStatusEffect(target, role.HasteStatus),
            DevilContractEffect.ChronoSlow => alive && _statusEffects.CanAddStatusEffect(target, role.SlowStatus),
            DevilContractEffect.MouseForm or DevilContractEffect.LizardForm => CanPolymorph(target),
            DevilContractEffect.BodyChange => choice.BodyChange is { } change && CanChangeBody(target, change),
            DevilContractEffect.Roleplay => preview || HasComp<ActorComponent>(target),
            DevilContractEffect.Love or DevilContractEffect.Separation or DevilContractEffect.Hatred => _mobState.IsAlive(target),
            _ => true,
        };
    }

    private bool CanPolymorph(EntityUid target)
    {
        return HasComp<MobStateComponent>(target)
            && _mobState.IsAlive(target)
            && !HasComp<PolymorphedEntityComponent>(target)
            && !HasComp<ADTDevilStatusComponent>(target);
    }

    private bool ExecuteEffect(ADTDevilSoulComponent sale, DevilContractChoice choice, EntityUid target, ADTDevilRoleComponent role)
    {
        if (DevilContractRules.IsRelationship(choice.Effect))
            return CanResolveRelationship(choice, target) && ApplyRelationship(choice, target);

        if (choice.BodyChange is { } change)
            return ApplyBodyChange(target, change, role);

        switch (choice.Effect)
        {
            case DevilContractEffect.CancelContracts:
                CancelContractEffects(target);
                return true;
            case DevilContractEffect.Roleplay:
                return ExecuteRoleplay(sale, choice, target);
            case DevilContractEffect.SummonItem:
                if (choice.ItemId == null || !_prototypes.HasIndex<EntityPrototype>(choice.ItemId))
                    return false;

                RecordGrant(target, SpawnAtPosition(choice.ItemId, _transform.GetMoverCoordinates(target)));
                return true;
            case DevilContractEffect.Stun:
                return ApplyTrackedStatus(target, SharedStunSystem.StunId, () => _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(4)), true);
            case DevilContractEffect.Knockdown:
                return ApplyTrackedStatus(target, SharedStunSystem.StunId, () => _stun.TryKnockdown(target, TimeSpan.FromSeconds(3), drop: false), true);
            case DevilContractEffect.SuperSlip:
                return ApplyTrackedStatus(target, SharedStunSystem.StunId, () => _stun.TryKnockdown(target, TimeSpan.FromSeconds(5), drop: true), true);
            case DevilContractEffect.Electrocute:
                return ApplyTrackedStatus(target, SharedStunSystem.StunId, () => TryElectrocute(target), true);
            case DevilContractEffect.WhiteFlash:
                return ApplyTrackedStatus(target, SharedFlashSystem.FlashedKey, () => TryFlash(target));
            case DevilContractEffect.CreamPie:
                return TryPie(target);
            case DevilContractEffect.BackwardsSpeech:
                return TryReverseSpeech(target);
            case DevilContractEffect.Burn:
                return TryBurn(target);
            case DevilContractEffect.RestoreLeftHand:
                return RestoreOrgan(target, LeftHand);
            case DevilContractEffect.RestoreRightHand:
                return RestoreOrgan(target, RightHand);
            case DevilContractEffect.MouseForm:
                return TryPolymorph(target, role.MouseForm);
            case DevilContractEffect.LizardForm:
                return TryPolymorph(target, role.LizardForm);
            case DevilContractEffect.Silence:
                return ApplyTrackedStatus(target, role.MuteStatus, () => _statusEffects.TryAddStatusEffectDuration(target, role.MuteStatus, TimeSpan.FromSeconds(8)));
            case DevilContractEffect.BloodHaste:
                return ApplyTrackedStatus(target, role.HasteStatus, () => _movementStatus.TryUpdateMovementSpeedModDuration(target, role.HasteStatus, TimeSpan.FromSeconds(8), 1.25f));
            case DevilContractEffect.ChronoSlow:
                return ApplyTrackedStatus(target, role.SlowStatus, () => _movementStatus.TryUpdateMovementSpeedModDuration(target, role.SlowStatus, TimeSpan.FromSeconds(5), 0.7f))
                    && PlayCardVisual(target, choice.Effect);
        }

        return PlayCardVisual(target, choice.Effect);
    }

    private bool PlayCardVisual(EntityUid target, DevilContractEffect effect)
    {
        if (!DevilContractRules.TryGetCard(_prototypes, effect, out var card))
            return false;

        var coordinates = _transform.GetMoverCoordinates(target);
        if (card.Visual is { } visual)
            RecordGrant(target, SpawnAtPosition(visual, coordinates));

        if (card.Sound is { } sound)
            _audio.PlayPvs(sound, coordinates);

        return true;
    }

    private bool ExecuteRoleplay(ADTDevilSoulComponent sale, DevilContractChoice choice, EntityUid target)
    {
        var text = Loc.GetString("adt-devil-contract-roleplay-message", ("text", choice.RoleplayText!));

        if (sale.IsTestContract)
        {
            if (TryComp<ActorComponent>(target, out var recipient))
                _chatManager.DispatchServerMessage(recipient.PlayerSession, text);

            NotifyMind(sale.Creditor, Loc.GetString("adt-devil-contract-test-roleplay", ("target", Name(target)), ("text", choice.RoleplayText!)), true);
            return true;
        }

        if (choice.Target == NetEntity.Invalid)
        {
            _popup.PopupEntity(choice.RoleplayText!, target, target, PopupType.LargeCaution);
            return NotifyMind(sale.SellerMind, text, true);
        }

        if (!TryComp<ActorComponent>(target, out var actor))
            return false;

        _chatManager.DispatchServerMessage(actor.PlayerSession, text);
        _popup.PopupEntity(choice.RoleplayText!, target, target, PopupType.LargeCaution);

        if (!_minds.TryGetMind(target, out var targetMind, out _) || targetMind != sale.SellerMind)
            NotifyMind(sale.SellerMind, text);

        return true;
    }

    private bool TryFlash(EntityUid target)
    {
        _flash.Flash(target, null, null, TimeSpan.FromSeconds(2), 1f, displayPopup: false);
        return _statusEffects.TryGetStatusEffect(target, SharedFlashSystem.FlashedKey, out _);
    }

    private bool TryElectrocute(EntityUid target)
    {
        if (!_stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(3)))
            return false;

        return PlayCardVisual(target, DevilContractEffect.TeslaSparks);
    }

    private bool TryBurn(EntityUid target)
    {
        if (!TryComp<DamageableComponent>(target, out var health))
            return false;

        var before = health.TotalDamage;
        _damage.TryChangeDamage((target, health), new DamageSpecifier(_prototypes.Index(BurnDamage), 10));
        return health.TotalDamage > before;
    }

    private bool TryPie(EntityUid target)
    {
        if (!TryComp<CreamPiedComponent>(target, out var cream) || cream.CreamPied)
            return false;

        _creamPie.SetCreamPied((target, cream), true);
        var grants = EnsureComp<ADTDevilContractGrantsComponent>(target);
        grants.Pie = cream;
        grants.PieUntil = _timing.CurTime + TimeSpan.FromSeconds(8);
        return true;
    }

    private bool TryReverseSpeech(EntityUid target)
    {
        if (HasComp<BackwardsAccentComponent>(target))
            return false;

        var grants = EnsureComp<ADTDevilContractGrantsComponent>(target);
        grants.Accent = AddComp<BackwardsAccentComponent>(target);
        grants.AccentUntil = _timing.CurTime + TimeSpan.FromSeconds(10);
        return true;
    }

    private void UpdateGrants(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ADTDevilContractGrantsComponent>();
        while (query.MoveNext(out var uid, out var grants))
        {
            if (grants.PieUntil is { } pieUntil && pieUntil <= now)
            {
                if (grants.Pie is { } pie && TryComp<CreamPiedComponent>(uid, out var cream) && cream == pie)
                    _creamPie.SetCreamPied((uid, cream), false);

                grants.Pie = null;
                grants.PieUntil = null;
            }

            if (grants.AccentUntil is { } accentUntil && accentUntil <= now)
            {
                if (grants.Accent is { } accent && TryComp<BackwardsAccentComponent>(uid, out var current) && current == accent)
                    RemComp<BackwardsAccentComponent>(uid);

                grants.Accent = null;
                grants.AccentUntil = null;
            }
        }
    }

    private bool TryPolymorph(EntityUid target, EntProtoId form)
    {
        var configuration = new PolymorphConfiguration
        {
            Entity = form,
            Duration = 8,
            Inventory = PolymorphInventoryChange.None,
            TransferDamage = false,
            TransferName = true,
            Forced = true,
            RevertOnCrit = true,
            RevertOnDeath = true,
        };

        if (_polymorph.PolymorphEntity(target, configuration) is not { } child)
            return false;

        EnsureComp<ADTDevilContractPolymorphComponent>(target).Form = child;
        return true;
    }

    private void RecordGrant(EntityUid target, EntityUid grant)
    {
        var grants = EnsureComp<ADTDevilContractGrantsComponent>(target);
        grants.Items.RemoveAll(item => TerminatingOrDeleted(item));
        grants.Items.Add(grant);
    }

    private bool ApplyTrackedStatus(EntityUid target, EntProtoId status, Func<bool> apply, bool trackKnockdown = false)
    {
        var hadStatus = _statusEffects.TryGetStatusEffect(target, status, out _);
        var hadKnockdown = HasComp<KnockedDownComponent>(target);

        if (!apply())
            return false;

        if (!hadStatus && _statusEffects.TryGetStatusEffect(target, status, out var granted))
            EnsureComp<ADTDevilContractGrantsComponent>(target).Statuses[status] = granted.Value;

        if (trackKnockdown && !hadKnockdown && TryComp<KnockedDownComponent>(target, out var knockedDown))
            EnsureComp<ADTDevilContractGrantsComponent>(target).Knockdown = knockedDown;

        return true;
    }

    private bool HasInitialOrgan(EntityUid target, ProtoId<OrganCategoryPrototype> category)
    {
        if (!HasComp<BodyComponent>(target) || !TryComp<InitialBodyComponent>(target, out var initial))
            return false;

        var organs = initial.Organs;
        return organs.ContainsKey(category);
    }

    private bool RestoreOrgan(EntityUid target, ProtoId<OrganCategoryPrototype> category)
    {
        if (!TryComp<BodyComponent>(target, out var body)
            || !TryComp<InitialBodyComponent>(target, out var initial)
            || !_containers.TryGetContainer(target, BodyComponent.ContainerID, out var container))
        {
            return false;
        }

        var initialOrgans = initial.Organs;
        if (!initialOrgans.TryGetValue(category, out var prototype))
            return false;

        var organs = _body.EnumerateOrgans<OrganComponent>((target, body)).ToArray();
        if (organs.Any(organ => organ.Comp1.Category == category))
            return false;

        EntityUid? parent = null;
        if (initial.Relationships is { } relationships)
        {
            foreach (var (parentCategory, children) in relationships)
            {
                if (!children.Contains(category))
                    continue;

                var attachment = organs.FirstOrDefault(organ => organ.Comp1.Category == parentCategory);
                if (attachment.Comp1 == null || !HasComp<ParentOrganComponent>(attachment.Owner))
                    return false;

                parent = attachment.Owner;
                break;
            }
        }

        var organ = SpawnAttachedTo(prototype, new EntityCoordinates(target, Vector2.Zero));
        if (parent != null && !HasComp<ChildOrganComponent>(organ) || !_containers.Insert(organ, container))
        {
            Del(organ);
            return false;
        }

        if (parent is { } parentUid)
            _organRelation.Relate(parentUid, organ);

        RecordGrant(target, organ);
        return true;
    }

    private bool CanChangeBody(EntityUid target, DevilBodyChange change)
    {
        if (!HasComp<MobStateComponent>(target) || _mobState.IsDead(target))
            return false;

        return change.Kind switch
        {
            DevilBodyChangeKind.Walk
                or DevilBodyChangeKind.Sprint
                or DevilBodyChangeKind.Acceleration
                or DevilBodyChangeKind.Braking
                or DevilBodyChangeKind.WeightlessAcceleration => HasComp<MovementSpeedModifierComponent>(target),
            DevilBodyChangeKind.Hunger => TryComp<SatiationComponent>(target, out var hungry)
                && _satiation.GetValueOrNull((target, hungry), SatiationSystem.Hunger) != null,
            DevilBodyChangeKind.Thirst => TryComp<SatiationComponent>(target, out var thirsty)
                && _satiation.GetValueOrNull((target, thirsty), SatiationSystem.Thirst) != null,
            DevilBodyChangeKind.Bleeding or DevilBodyChangeKind.Clotting => HasComp<BloodstreamComponent>(target),
            DevilBodyChangeKind.HeatExchange => HasComp<TemperatureComponent>(target),
            DevilBodyChangeKind.NightVision
                or DevilBodyChangeKind.ThermalVision
                or DevilBodyChangeKind.XrayVision => CanApplyVision(target, change.Kind),
            DevilBodyChangeKind.RestoreOrgan => change.Organ != null && HasInitialOrgan(target, change.Organ),
            _ => HasComp<DamageableComponent>(target),
        };
    }

    private bool ApplyBodyChange(EntityUid target, DevilBodyChange change, ADTDevilRoleComponent role)
    {
        if (change.Kind == DevilBodyChangeKind.RestoreOrgan)
            return RestoreOrgan(target, change.Organ!);

        TimeSpan? duration = change.Minutes == 0 ? null : TimeSpan.FromMinutes(change.Minutes);

        if (DevilBodyChanges.IsVision(change.Kind))
            return ApplyVision(target, change.Kind, duration);

        if (change.Kind is DevilBodyChangeKind.Walk or DevilBodyChangeKind.Sprint)
        {
            var walk = change.Kind == DevilBodyChangeKind.Walk;
            var status = walk ? role.WalkStatus : role.SprintStatus;
            var multiplier = 1f + change.Amount / 100f;

            if (!_statusEffects.TrySetStatusEffectDuration(target, status, out var effect, duration))
                return false;

            EnsureComp<ADTDevilContractGrantsComponent>(target).Statuses[status] = effect!.Value;
            return _movementStatus.TryUpdateMovementStatus(target, effect.Value, walk ? multiplier : 1f, walk ? 1f : multiplier);
        }

        var adaptation = EnsureComp<ADTDevilBodyAdaptationComponent>(target);
        adaptation.Multipliers[change.Kind] = 1f + change.Amount / 100f;

        if (duration is { } time)
            adaptation.Expiry[change.Kind] = _timing.CurTime + time;
        else
            adaptation.Expiry.Remove(change.Kind);

        Dirty(target, adaptation);
        RefreshBodyModifier(target, change.Kind);
        return true;
    }

    private void UpdateBodyChanges(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ADTDevilBodyAdaptationComponent>();
        while (query.MoveNext(out var uid, out var adaptation))
        {
            if (adaptation.Expiry.Count == 0)
                continue;

            foreach (var (kind, expiry) in adaptation.Expiry.ToArray())
            {
                if (expiry > now)
                    continue;

                adaptation.Expiry.Remove(kind);
                adaptation.Multipliers.Remove(kind);
                RefreshBodyModifier(uid, kind);
                Dirty(uid, adaptation);
            }
        }
    }

    private void RefreshBodyModifier(EntityUid uid, DevilBodyChangeKind kind)
    {
        switch (kind)
        {
            case DevilBodyChangeKind.Acceleration:
            case DevilBodyChangeKind.Braking:
                _movement.RefreshFrictionModifiers(uid);
                break;
            case DevilBodyChangeKind.WeightlessAcceleration:
                _movement.RefreshWeightlessModifiers(uid);
                break;
            case DevilBodyChangeKind.Hunger:
                if (TryComp<SatiationComponent>(uid, out var hungry))
                    _satiation.ModifyValue((uid, hungry), SatiationSystem.Hunger, 0);
                break;
            case DevilBodyChangeKind.Thirst:
                if (TryComp<SatiationComponent>(uid, out var thirsty))
                    _satiation.ModifyValue((uid, thirsty), SatiationSystem.Thirst, 0);
                break;
        }
    }

    private bool CanApplyVision(EntityUid target, DevilBodyChangeKind kind)
    {
        if (!TryComp<EyeComponent>(target, out var eye))
            return false;

        if (TryComp<ADTDevilContractVisionComponent>(target, out var vision) && vision.Kind == kind)
            return true;

        return kind switch
        {
            DevilBodyChangeKind.NightVision => !HasComp<NightVisionComponent>(target),
            DevilBodyChangeKind.ThermalVision => !HasComp<ThermalVisionComponent>(target),
            DevilBodyChangeKind.XrayVision => eye.DrawFov,
            _ => false,
        };
    }

    private bool ApplyVision(EntityUid target, DevilBodyChangeKind kind, TimeSpan? duration)
    {
        if (!CanApplyVision(target, kind))
            return false;

        var vision = EnsureComp<ADTDevilContractVisionComponent>(target);
        vision.Until = _timing.CurTime + duration;

        if (vision.Kind == kind)
            return true;

        ClearVision(target, vision);
        vision.Kind = kind;

        switch (kind)
        {
            case DevilBodyChangeKind.NightVision:
                var night = EnsureComp<NightVisionComponent>(target);
                _nightVision.SetVision((target, night), night.Shader, night.EffectPrototype, night.Tint, true, true);
                _nightVision.SetActive((target, night), true);
                break;
            case DevilBodyChangeKind.ThermalVision:
                _thermalVision.SetInnate((target, EnsureComp<ThermalVisionComponent>(target)), true);
                break;
            case DevilBodyChangeKind.XrayVision:
                _eyes.SetDrawFov(target, false);
                break;
        }

        return true;
    }

    private void ClearVision(EntityUid target, ADTDevilContractVisionComponent vision)
    {
        switch (vision.Kind)
        {
            case DevilBodyChangeKind.NightVision when TryComp<NightVisionComponent>(target, out var night):
                if (_inventory.TryGetSlotEntity(target, "eyes", out var nightGoggles)
                    && TryComp<NightVisionItemComponent>(nightGoggles, out var nightGear)
                    && nightGear.User == target)
                {
                    _nightVision.SetVision((target, night), nightGear.Shader, nightGear.EffectPrototype, night.Tint, false, false);
                }
                else
                {
                    RemComp<NightVisionComponent>(target);
                }

                break;
            case DevilBodyChangeKind.ThermalVision when TryComp<ThermalVisionComponent>(target, out var thermal):
                if (_inventory.TryGetSlotEntity(target, "eyes", out var thermalGoggles)
                    && TryComp<ThermalVisionItemComponent>(thermalGoggles, out var thermalGear)
                    && thermalGear.User == target)
                {
                    _thermalVision.SetInnate((target, thermal), false);
                }
                else
                {
                    RemComp<ThermalVisionComponent>(target);
                }

                break;
            case DevilBodyChangeKind.XrayVision:
                _eyes.SetDrawFov(target, true);
                break;
        }
    }

    private void UpdateVision(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ADTDevilContractVisionComponent>();
        while (query.MoveNext(out var uid, out var vision))
        {
            if (vision.Until is not { } until || until > now)
                continue;

            ClearVision(uid, vision);
            RemCompDeferred<ADTDevilContractVisionComponent>(uid);
        }
    }

    private bool TryResolveRelationshipTarget(DevilContractChoice choice, out EntityUid partner)
    {
        partner = default;

        if (choice.RelationshipTarget is not { } net || !TryGetEntity(net, out var entity) || TerminatingOrDeleted(entity))
            return false;

        partner = entity.Value;
        return true;
    }

    private bool CanResolveRelationship(DevilContractChoice choice, EntityUid target)
    {
        if (!DevilContractRules.IsRelationship(choice.Effect))
            return true;

        return TryResolveRelationshipTarget(choice, out var partner)
            && partner != target
            && _mobState.IsAlive(partner)
            && OnSameGrid(target, partner);
    }

    private bool ApplyRelationship(DevilContractChoice choice, EntityUid target)
    {
        if (!TryResolveRelationshipTarget(choice, out var partner) || !_mobState.IsAlive(partner))
            return false;

        var relationship = EnsureComp<ADTDevilRelationshipComponent>(target);
        ReleasePacifism(target, relationship);
        relationship.Partner = partner;
        relationship.Effect = choice.Effect;
        relationship.Safe = null;
        relationship.WithdrawalTicks = 0;
        relationship.GraceUntil = _timing.CurTime + LoveGrace;
        relationship.NextReaction = _timing.CurTime;
        return true;
    }

    private void ReleasePacifism(EntityUid subject, ADTDevilRelationshipComponent relationship)
    {
        if (relationship.Pacification is { } pacified && TryComp<PacifiedComponent>(subject, out var current) && current == pacified)
            RemComp<PacifiedComponent>(subject);

        relationship.Pacification = null;
    }

    private void UpdateRelationships(TimeSpan now)
    {
        var query = EntityQueryEnumerator<ADTDevilRelationshipComponent>();
        while (query.MoveNext(out var subject, out var relation))
        {
            if (TerminatingOrDeleted(relation.Partner))
            {
                ReleasePacifism(subject, relation);
                RemCompDeferred<ADTDevilRelationshipComponent>(subject);
                continue;
            }

            if (!_mobState.IsAlive(subject))
            {
                ReleasePacifism(subject, relation);
                continue;
            }

            var partner = relation.Partner;
            var name = Name(partner);

            if (relation.Effect == DevilContractEffect.Hatred)
            {
                if (now < relation.NextReaction)
                    continue;

                relation.NextReaction = now + RelationshipReactionDelay;
                RelationshipMessage(subject, name, "hatred");
                ShakeCamera(subject, 0.18f);

                if (_mobState.IsAlive(partner)
                    && _melee.TryGetWeapon(subject, out var weapon, out var melee)
                    && _interaction.InRangeUnobstructed(subject, partner, melee.Range))
                {
                    _melee.AttemptLightAttack(subject, weapon, melee, partner);
                    _chat.TrySendInGameICMessage(subject,
                        Loc.GetString($"adt-devil-rp-hatred-shout-{_random.Next(1, 4)}"),
                        InGameICChatType.Speak,
                        hideChat: false);
                }

                continue;
            }

            var love = relation.Effect == DevilContractEffect.Love;
            var distance = Transform(subject).Coordinates.TryDistance(EntityManager, Transform(partner).Coordinates, out var measured)
                ? measured
                : float.PositiveInfinity;
            var safe = love ? distance <= 2f : distance > 10f;

            if (love && safe && !HasComp<PacifiedComponent>(subject))
                relation.Pacification = EnsureComp<PacifiedComponent>(subject);
            else if (!safe)
                ReleasePacifism(subject, relation);

            if (relation.Safe != safe)
            {
                if (safe)
                {
                    relation.WithdrawalTicks = 0;
                }
                else
                {
                    relation.GraceUntil = now + (love ? LoveGrace : TimeSpan.Zero);
                    RelationshipMessage(subject, name, love ? "love" : "separation");
                }

                relation.Safe = safe;
                relation.NextReaction = safe ? now + RelationshipReactionDelay : relation.GraceUntil;
            }

            if (now < relation.NextReaction)
                continue;

            relation.NextReaction = now + RelationshipReactionDelay;
            if (safe || now < relation.GraceUntil)
                continue;

            RelationshipMessage(subject, name, love ? "love" : "separation");
            relation.WithdrawalTicks = Math.Min(8, relation.WithdrawalTicks + 1);
            ShakeCamera(subject, 0.18f + relation.WithdrawalTicks * 0.035f);
            _damage.TryChangeDamage(subject, new DamageSpecifier(_prototypes.Index(WithdrawalDamage), relation.WithdrawalTicks));
        }
    }

    private void ShakeCamera(EntityUid subject, float intensity)
    {
        var angle = _random.NextFloat(0f, MathF.Tau);
        _recoil.KickCamera(subject, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * intensity);
    }

    private void RelationshipMessage(EntityUid subject, string name, string kind)
    {
        var text = Loc.GetString($"adt-devil-rp-{kind}-{_random.Next(1, 4)}", ("target", name));
        _popup.PopupEntity(text, subject, subject, PopupType.LargeCaution);
    }

    private void CancelContractEffects(EntityUid target)
    {
        if (TryComp<ADTDevilContractPolymorphComponent>(target, out var polymorph) && !TerminatingOrDeleted(polymorph.Form))
        {
            ClearContractEffects(polymorph.Form);
            _polymorph.Revert(polymorph.Form);
        }
        else
        {
            var forms = EntityQueryEnumerator<ADTDevilContractPolymorphComponent>();
            while (forms.MoveNext(out var original, out var form))
            {
                if (form.Form != target)
                    continue;

                ClearContractEffects(target);
                _polymorph.Revert(target);
                target = original;
                break;
            }
        }

        var contracts = EntityQueryEnumerator<ADTDevilSoulComponent>();
        while (contracts.MoveNext(out _, out var sale))
        {
            sale.PendingTerms.RemoveAll(term => term.Target == target
                || TryResolveRelationshipTarget(term.Choice, out var partner) && partner == target);
        }

        ClearContractEffects(target);

        var relationships = EntityQueryEnumerator<ADTDevilRelationshipComponent>();
        while (relationships.MoveNext(out var subject, out var relationship))
        {
            if (relationship.Partner != target)
                continue;

            ReleasePacifism(subject, relationship);
            RemCompDeferred<ADTDevilRelationshipComponent>(subject);
        }
    }

    private void ClearContractEffects(EntityUid target)
    {
        if (TerminatingOrDeleted(target))
            return;

        if (TryComp<ADTDevilContractGrantsComponent>(target, out var grants))
        {
            foreach (var item in grants.Items)
            {
                QueueDel(item);
            }

            foreach (var (status, entity) in grants.Statuses)
            {
                if (_statusEffects.TryGetStatusEffect(target, status, out var current) && current == entity)
                    _statusEffects.TryRemoveStatusEffect(target, status);
            }

            if (grants.Knockdown is { } knockdown && TryComp<KnockedDownComponent>(target, out var currentKnockdown) && currentKnockdown == knockdown)
                RemComp<KnockedDownComponent>(target);

            if (grants.Accent is { } accent && TryComp<BackwardsAccentComponent>(target, out var currentAccent) && currentAccent == accent)
                RemComp<BackwardsAccentComponent>(target);

            if (grants.Pie is { } pie && TryComp<CreamPiedComponent>(target, out var currentPie) && currentPie == pie)
                _creamPie.SetCreamPied((target, currentPie), false);

            RemComp<ADTDevilContractGrantsComponent>(target);
        }

        if (TryComp<ADTDevilBodyAdaptationComponent>(target, out var adaptation))
        {
            var kinds = adaptation.Multipliers.Keys.ToArray();
            RemComp<ADTDevilBodyAdaptationComponent>(target);

            foreach (var kind in kinds)
            {
                RefreshBodyModifier(target, kind);
            }
        }

        if (TryComp<ADTDevilContractVisionComponent>(target, out var vision))
        {
            ClearVision(target, vision);
            RemComp<ADTDevilContractVisionComponent>(target);
        }

        if (TryComp<ADTDevilRelationshipComponent>(target, out var relationship))
        {
            ReleasePacifism(target, relationship);
            RemComp<ADTDevilRelationshipComponent>(target);
        }
    }
}
