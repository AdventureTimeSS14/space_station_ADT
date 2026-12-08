using Content.Shared.ADT.Devil;
using Content.Shared.Body;
using Robust.Shared.Prototypes;
using Content.Shared.Speech.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Stunnable;

namespace Content.Server.ADT.Devil;

public sealed partial class ADTDevilSystem
{
    private bool RestoreContractOrgan(EntityUid target, ProtoId<OrganCategoryPrototype> category)
    {
        if (!_initialBody.TryRestoreOrgan(target, category, out var organ))
            return false;

        RecordContractGrant(target, organ);
        return true;
    }

    private void RecordContractGrant(EntityUid target, EntityUid grant)
    {
        var grants = EnsureComp<ADTDevilContractGrantsComponent>(target);
        grants.Items.RemoveAll(item => TerminatingOrDeleted(item));
        grants.Items.Add(grant);
    }

    private bool ApplyTrackedDebuff(EntityUid target, EntProtoId status, Func<bool> apply, bool trackKnockdown = false)
    {
        var hadStatus = _contractBodyStatuses.TryGetStatusEffect(target, status, out _);
        var hadKnockdown = HasComp<KnockedDownComponent>(target);
        if (!apply())
            return false;

        if (!hadStatus && _contractBodyStatuses.TryGetStatusEffect(target, status, out var grantedStatus))
            EnsureComp<ADTDevilContractGrantsComponent>(target).Debuffs[status] = grantedStatus.Value;
        if (trackKnockdown && !hadKnockdown && TryComp<KnockedDownComponent>(target, out var knockedDown))
            EnsureComp<ADTDevilContractGrantsComponent>(target).Knockdown = knockedDown;
        return true;
    }

    private void CancelContractEffects(EntityUid target)
    {
        if (TryComp<ADTDevilContractPolymorphComponent>(target, out var polymorph) &&
            !TerminatingOrDeleted(polymorph.Form))
        {
            ClearAppliedContractEffects(polymorph.Form);
            _polymorph.Revert(polymorph.Form);
        }
        else
        {
            var forms = EntityQueryEnumerator<ADTDevilContractPolymorphComponent>();
            while (forms.MoveNext(out var original, out var form))
            {
                if (form.Form != target)
                    continue;

                ClearAppliedContractEffects(target);
                _polymorph.Revert(target);
                target = original;
                break;
            }
        }

        var contracts = EntityQueryEnumerator<ADTDevilSoulComponent>();
        while (contracts.MoveNext(out _, out var sale))
        {
            sale.PendingTerms.RemoveAll(term => term.Target == target ||
                (TryResolveRelationshipTarget(term.Choice, out var partner) && partner == target));
        }

        ClearAppliedContractEffects(target);
        var relationships = EntityQueryEnumerator<ADTDevilRelationshipComponent>();
        while (relationships.MoveNext(out var subject, out var relationship))
        {
            if (relationship.Partner != target)
                continue;

            ReleaseRelationshipPacifism(subject, relationship);
            RemCompDeferred<ADTDevilRelationshipComponent>(subject);
        }
    }

    private void ClearAppliedContractEffects(EntityUid target)
    {
        if (TerminatingOrDeleted(target))
            return;

        if (TryComp<ADTDevilContractGrantsComponent>(target, out var grants))
        {
            foreach (var item in grants.Items)
                QueueDel(item);
            foreach (var (status, entity) in grants.Debuffs)
            {
                if (_contractBodyStatuses.TryGetStatusEffect(target, status, out var currentStatus) && currentStatus == entity)
                    _contractBodyStatuses.TryRemoveStatusEffect(target, status);
            }
            if (grants.Knockdown is { } knockdown && TryComp<KnockedDownComponent>(target, out var currentKnockdown) &&
                currentKnockdown == knockdown)
                RemComp<KnockedDownComponent>(target);
            if (grants.ContractAccent is { } accent &&
                TryComp<BackwardsAccentComponent>(target, out var current) && current == accent)
                RemComp<BackwardsAccentComponent>(target);
            if (grants.ContractPie is { } pie && TryComp<CreamPiedComponent>(target, out var currentPie) && currentPie == pie)
                _contractCreamPie.SetCreamPied((target, currentPie), false);
            RemComp<ADTDevilContractGrantsComponent>(target);
        }

        _contractBodyStatuses.TryRemoveStatusEffect(target, ContractWalk);
        _contractBodyStatuses.TryRemoveStatusEffect(target, ContractSprint);
        _contractBodyStatuses.TryRemoveStatusEffect(target, ContractMute);
        _contractBodyStatuses.TryRemoveStatusEffect(target, ContractHaste);
        _contractBodyStatuses.TryRemoveStatusEffect(target, ContractSlow);

        if (TryComp<ADTDevilBodyAdaptationComponent>(target, out var adaptation))
        {
            var kinds = new List<DevilBodyChangeKind>(adaptation.Multipliers.Keys);
            RemComp<ADTDevilBodyAdaptationComponent>(target);
            foreach (var kind in kinds)
                RefreshBodyModifier(target, kind);
        }

        if (TryComp<ADTDevilContractVisionComponent>(target, out var vision))
        {
            ClearContractVision(target, vision);
            RemComp<ADTDevilContractVisionComponent>(target);
        }

        if (TryComp<ADTDevilRelationshipComponent>(target, out var relationship))
        {
            ReleaseRelationshipPacifism(target, relationship);
            RemComp<ADTDevilRelationshipComponent>(target);
        }
    }
}

[RegisterComponent]
public sealed partial class ADTDevilContractGrantsComponent : Component
{
    public readonly List<EntityUid> Items = new();
    public BackwardsAccentComponent? ContractAccent;
    public CreamPiedComponent? ContractPie;
    public KnockedDownComponent? Knockdown;
    public readonly Dictionary<EntProtoId, EntityUid> Debuffs = new();
}
