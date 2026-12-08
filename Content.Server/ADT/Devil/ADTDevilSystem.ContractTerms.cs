using Content.Server.Polymorph.Components;
using System.Linq;
using Content.Shared.ADT.Devil;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Speech.Components;
using Content.Shared.Flash;
using Content.Shared.Stunnable;
using Robust.Shared.Prototypes;
using Timer = Robust.Shared.Timing.Timer;
using Content.Shared.Ghost.Components;
using Content.Shared.Mobs.Components;
using Robust.Shared.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    [Dependency] private SharedCreamPieSystem _contractCreamPie = default!;
    [Dependency] private SharedAudioSystem _contractAudio = default!;

    private void OnSoldBodyDamage(Entity<ADTDevilSoulSoldComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased && TryComp<ADTDevilSoulComponent>(ent.Comp.Contract, out var sale) && sale.Body == ent.Owner)
            TrackContractDamage(sale, args);
    }

    private void TrackContractDamage(ADTDevilSoulComponent sale, DamageChangedEvent args)
    {
        // The applied delta includes armor and other reductions and excludes damage that never reached the body.
        if (args.DamageDelta == null ||
            !sale.PendingTerms.Any(term => term.Choice.Trigger == DevilContractTrigger.Damage && term.ReadyAt == null))
            return;

        foreach (var amount in args.DamageDelta.DamageDict.Values)
        {
            if (amount > 0)
                sale.ContractDamage += FixedPoint2.Min(amount, DevilContractRules.MaxDamage - sale.ContractDamage);
        }

        foreach (var term in sale.PendingTerms)
        {
            if (term.Choice.Trigger == DevilContractTrigger.Damage && sale.ContractDamage >= term.Choice.Threshold)
                term.ReadyAt ??= _timing.CurTime;
        }
    }

    private void OnSoldBodyDeath(Entity<ADTDevilSoulSoldComponent> ent, ref MobStateChangedEvent args)
    {
        if (!TryComp<ADTDevilSoulComponent>(ent.Comp.Contract, out var sale) || sale.Body != ent.Owner || sale.Claimed)
            return;

        if (args.NewMobState == MobState.Dead)
        {
            sale.ClaimAt = _timing.CurTime + SoulClaimDelay;
            MarkContractDeath(sale);
        }
        else
        {
            sale.ClaimAt = null;
        }
    }

    private void MarkContractDeath(ADTDevilSoulComponent sale)
    {
        foreach (var term in sale.PendingTerms)
        {
            if (term.Choice.Trigger == DevilContractTrigger.Death)
                term.ReadyAt ??= _timing.CurTime;
        }
    }

    private void ExecuteReadyTerms(ADTDevilSoulComponent sale, TimeSpan now)
    {
        var sellerMind = sale.SellerMind;
        var index = 0;
        var cues = new HashSet<EntityUid>();
        while (index < sale.PendingTerms.Count)
        {
            var term = sale.PendingTerms[index];
            if (term.ReadyAt is not { } ready || ready > now)
            {
                index++;
                continue;
            }

            // Remove first: applying damage may itself satisfy another condition.
            sale.PendingTerms.RemoveAt(index);
            var target = term.Target;
            if (term.Choice.Target == NetEntity.Invalid)
            {
                var seller = CompOrNull<MindComponent>(sellerMind);
                var ghost = seller?.VisitingEntity ?? seller?.OwnedEntity;
                target = sale.SignedAsGhost && ghost is { } observer && HasComp<GhostComponent>(observer)
                    ? observer
                    : sale.SignedAsGhost ? sale.SellerEntity : sale.Body;
            }

            if (TryComp<ADTDevilContractPolymorphComponent>(target, out var temporary) &&
                !TerminatingOrDeleted(temporary.Form) &&
                TryComp<PolymorphedEntityComponent>(temporary.Form, out var morph) &&
                morph.Parent == target && !morph.Reverted)
                target = temporary.Form;

            var cue = !TerminatingOrDeleted(target) ? _transform.GetMoverCoordinates(target) : default;
            string failureKey;
            if (TerminatingOrDeleted(target) || !TryComp<TransformComponent>(target, out var xform) || xform.GridUid != term.Grid)
                failureKey = "adt-devil-contract-term-target-moved";
            else if (!CanApplyEffect(term.Choice, target, previewRoleplay: sale.IsTestContract))
                failureKey = "adt-devil-contract-term-incompatible";
            else if (!ExecuteContractEffect(sellerMind, sale, term.Choice, target))
                failureKey = "adt-devil-contract-term-blocked";
            else
            {
                if (term.Choice.Effect == DevilContractEffect.CancelContracts)
                    index = 0;
                if (cues.Add(target))
                    PlayContractExecution(cue);
                var receipt = Loc.GetString("adt-devil-contract-term-completed", ("term", term.Description));
                NotifyContractMind(sale.Creditor, receipt);
                if (!sale.IsTestContract)
                    NotifyContractMind(sellerMind, receipt);
                continue;
            }

            var failure = Loc.GetString(failureKey, ("term", term.Description));
            if (!sale.IsTestContract)
                NotifyContractMind(sellerMind, failure);
            NotifyContractMind(sale.Creditor, failure);
        }
    }

    private bool ExecuteContractEffect(EntityUid? sellerMind, ADTDevilSoulComponent sale, DevilContractChoice choice, EntityUid target)
    {
        var effect = choice.Effect;
        if (DevilContractRules.IsRelationship(effect))
            return CanResolveRelationship(choice, target) && ApplyRelationship(choice, target);

        if (effect == DevilContractEffect.CancelContracts)
        {
            CancelContractEffects(target);
            return true;
        }

        if (effect == DevilContractEffect.Roleplay)
        {
            var text = Loc.GetString("adt-devil-contract-roleplay-message", ("text", choice.RoleplayText!));
            if (sale.IsTestContract)
            {
                if (TryComp<ActorComponent>(target, out var recipient))
                    _devilChat.DispatchServerMessage(recipient.PlayerSession, text);

                NotifyContractMind(sale.Creditor, Loc.GetString("adt-devil-contract-test-roleplay",
                    ("target", Name(target)), ("text", choice.RoleplayText!)), log: true);
                return true;
            }

            if (choice.Target == NetEntity.Invalid)
            {
                _popup.PopupEntity(choice.RoleplayText!, target, target, Content.Shared.Popups.PopupType.LargeCaution);
                return NotifyContractMind(sellerMind, text, log: true);
            }

            if (!TryComp<ActorComponent>(target, out var actor))
                return false;

            _devilChat.DispatchServerMessage(actor.PlayerSession, text);
            _popup.PopupEntity(choice.RoleplayText!, target, target, Content.Shared.Popups.PopupType.LargeCaution);
            if (!_minds.TryGetMind(target, out var targetMind, out _) || targetMind != sellerMind)
                NotifyContractMind(sellerMind, text);
            return true;
        }

        if (choice.BodyChange is { } change)
            return ApplyBodyChange(target, change);

        if (effect == DevilContractEffect.SummonItem)
        {
            if (!TryGetContractItem(choice.ItemId, out var item))
                return false;

            var summoned = SpawnAtPosition(item.ID, _transform.GetMoverCoordinates(target));
            RecordContractGrant(target, summoned);
            return true;
        }

        if (DevilContractCards.Entries.TryGetValue(effect, out var card) &&
            DevilContractRules.GetEffectType(effect) == DevilContractEffectType.Effect)
        {
            if (effect == DevilContractEffect.WhiteFlash)
                return ApplyTrackedDebuff(target, SharedFlashSystem.FlashedKey,
                    () => TryApplyActiveContractEffect(effect, target) == true);
            if (TryApplyActiveContractEffect(effect, target) is { } success)
                return success;

            var coordinates = _transform.GetMoverCoordinates(target);
            if (card.Visual is { } visual)
                RecordContractGrant(target, Spawn(visual, coordinates));
            if (card.Sound is { } sound)
                _contractAudio.PlayPvs(sound, coordinates, AudioParams.Default.WithVolume(-10f));
            return true;
        }

        return effect switch
        {
            DevilContractEffect.Stun => ApplyTrackedDebuff(target, SharedStunSystem.StunId,
                () => _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(4)), trackKnockdown: true),
            DevilContractEffect.Knockdown => ApplyTrackedDebuff(target, SharedStunSystem.StunId,
                () => _stun.TryKnockdown(target, TimeSpan.FromSeconds(3), drop: false), trackKnockdown: true),
            DevilContractEffect.SuperSlip => ApplyTrackedDebuff(target, SharedStunSystem.StunId,
                () => _stun.TryKnockdown(target, TimeSpan.FromSeconds(5), drop: true), trackKnockdown: true),
            DevilContractEffect.Electrocute => ApplyTrackedDebuff(target, SharedStunSystem.StunId,
                () => TryElectrocuteContractTarget(target), trackKnockdown: true),
            DevilContractEffect.CreamPie => TryPieContractTarget(target),
            DevilContractEffect.BackwardsSpeech => TryReverseContractSpeech(target),
            DevilContractEffect.Burn => TryBurnContractTarget(target),
            DevilContractEffect.RestoreLeftHand => RestoreContractOrgan(target, LeftHand),
            DevilContractEffect.RestoreRightHand => RestoreContractOrgan(target, RightHand),
            _ => false,
        };
    }

    private bool TryPieContractTarget(EntityUid target)
    {
        if (!TryComp<CreamPiedComponent>(target, out var cream) || cream.CreamPied)
            return false;

        _contractCreamPie.SetCreamPied((target, cream), true);
        var grants = EnsureComp<ADTDevilContractGrantsComponent>(target);
        grants.ContractPie = cream;
        Timer.Spawn(TimeSpan.FromSeconds(8), () =>
        {
            if (TerminatingOrDeleted(target) || !TryComp<ADTDevilContractGrantsComponent>(target, out var active) ||
                active != grants || active.ContractPie != cream)
                return;

            active.ContractPie = null;
            if (TryComp<CreamPiedComponent>(target, out var current) && current == cream)
                _contractCreamPie.SetCreamPied((target, current), false);
        });
        return true;
    }

    private bool TryReverseContractSpeech(EntityUid target)
    {
        if (HasComp<BackwardsAccentComponent>(target))
            return false;

        var accent = AddComp<BackwardsAccentComponent>(target);
        EnsureComp<ADTDevilContractGrantsComponent>(target).ContractAccent = accent;
        Timer.Spawn(TimeSpan.FromSeconds(10), () =>
        {
            if (!TerminatingOrDeleted(target) && TryComp<BackwardsAccentComponent>(target, out var current) && current == accent)
                RemComp<BackwardsAccentComponent>(target);
        });
        return true;
    }

    private bool TryElectrocuteContractTarget(EntityUid target)
    {
        if (!_stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(3)))
            return false;

        RecordContractGrant(target, Spawn("EffectTeslaSparks", _transform.GetMoverCoordinates(target)));
        return true;
    }

    private bool TryBurnContractTarget(EntityUid target)
    {
        if (!TryComp<DamageableComponent>(target, out var health))
            return false;

        var before = health.TotalDamage;
        _damage.TryChangeDamage((target, health), new DamageSpecifier(_devilPrototypes.Index(Heat), 10));
        return health.TotalDamage > before;
    }

    private bool NotifyContractMind(EntityUid? mind, string message, bool log = false)
    {
        if (!TryComp<MindComponent>(mind, out var state) || !_players.TryGetSessionById(state.UserId, out var session))
            return false;

        _devilChat.DispatchServerMessage(session, message, suppressLog: !log);
        return true;
    }
}
