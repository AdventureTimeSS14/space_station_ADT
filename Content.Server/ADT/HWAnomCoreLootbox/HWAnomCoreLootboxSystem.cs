using System.Linq;
using Content.Server.Popups;
using Content.Shared.ADT.HWAnomCoreLootbox;
using Content.Shared.Body;
using Content.Shared.DoAfter;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Content.Shared.StatusEffectNew;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;

namespace Content.Server.ADT.HWAnomCoreLootbox;

public sealed class HWAnomCoreLootboxSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private OrganRelationSystem _organRelation = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HWAnomCoreLootboxComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<HWAnomCoreLootboxComponent, HWAnomCoreLootboxDoAfterEvent>(OnDoAfter);
    }

    private void OnUseInHand(Entity<HWAnomCoreLootboxComponent> ent, ref UseInHandEvent args)
    {
        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.ReadTime, new HWAnomCoreLootboxDoAfterEvent(), ent, used: ent)
        {
            BreakOnDamage = true,
            BreakOnHandChange = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
        args.Handled = true;
    }

    private void OnDoAfter(Entity<HWAnomCoreLootboxComponent> ent, ref HWAnomCoreLootboxDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || ent.Comp.Outcomes.Count == 0)
            return;

        args.Handled = true;
        _audio.PlayPvs(ent.Comp.ReadSound, args.User);

        var outcome = _random.Pick(ent.Comp.Outcomes.ToDictionary(entry => entry, entry => entry.Weight));
        if (TryApply(args.User, outcome))
            ShowPopup(args.User, outcome);
        else
            _popup.PopupEntity(Loc.GetString(ent.Comp.NothingPopup), args.User, args.User);

        QueueDel(ent);
    }

    private bool TryApply(EntityUid user, HWAnomCoreLootboxOutcome outcome)
    {
        if (!_whitelist.CheckBoth(user, outcome.Blacklist))
            return false;

        var applied = TryAddComponents(user, outcome);
        applied |= TryAddStatusEffect(user, outcome);
        applied |= TryRemoveOrgans(user, outcome);
        return applied;
    }

    private bool TryAddComponents(EntityUid user, HWAnomCoreLootboxOutcome outcome)
    {
        if (outcome.Components.Keys.All(name => HasComp(user, Factory.GetRegistration(name).Type)))
            return false;

        EntityManager.AddComponents(user, outcome.Components, false);
        return true;
    }

    private bool TryAddStatusEffect(EntityUid user, HWAnomCoreLootboxOutcome outcome)
    {
        return outcome.StatusEffect is { } effect
            && !_statusEffects.HasStatusEffect(user, effect)
            && _statusEffects.TrySetStatusEffectDuration(user, effect, outcome.Duration);
    }

    private bool TryRemoveOrgans(EntityUid user, HWAnomCoreLootboxOutcome outcome)
    {
        if (outcome.LostOrgans.Count == 0 || !_body.TryGetOrgansWithComponent<OrganComponent>(user, out var organs))
            return false;

        var removed = false;
        foreach (var organ in organs)
        {
            if (organ.Comp.Category is not { } category || !outcome.LostOrgans.Contains(category))
                continue;

            if (HasComp<ChildOrganComponent>(organ))
                _organRelation.Orphan(organ.Owner);

            _transform.AttachToGridOrMap(organ);
            removed = true;
        }

        return removed;
    }

    private void ShowPopup(EntityUid user, HWAnomCoreLootboxOutcome outcome)
    {
        var others = outcome.OthersPopup is { } key ? Loc.GetString(key, ("player", user)) : null;
        _popup.PopupEntity(Loc.GetString(outcome.Popup), others, user, user, PopupType.MediumCaution);
    }
}
