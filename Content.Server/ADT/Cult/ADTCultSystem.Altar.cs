using System.Linq;
using Content.Server.EUI;
using Content.Shared.ADT.Cult;
using Content.Shared.Body;
using Content.Shared.Buckle.Components;
using Content.Shared.Chat;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private DetachableOrganSystem _detachable = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private const string ReactionPrefix = "react:";

    private void InitializeAltar()
    {
        SubscribeLocalEvent<ADTCultAltarComponent, MapInitEvent>(OnAltarInit);
        SubscribeLocalEvent<ADTCultAltarComponent, PreventCollideEvent>(OnAltarCollide);
        SubscribeLocalEvent<ADTCultAltarComponent, InteractHandEvent>(OnAltarInteract);
        SubscribeLocalEvent<ADTCultAltarComponent, ExaminedEvent>(OnAltarExamined);
        SubscribeLocalEvent<ADTCultAltarComponent, ADTCultOfferingDoAfterEvent>(OnOffering);
        SubscribeLocalEvent<ADTCultAltarComponent, ADTCultAltarSectMessage>(OnSectSelected);
        SubscribeLocalEvent<ADTCultAltarComponent, ADTCultAltarRiteMessage>(OnRiteSelected);
        SubscribeLocalEvent<ADTCultAltarComponent, ADTCultTalismanDoAfterEvent>(OnTalismanCharged);
        SubscribeLocalEvent<ADTCultRiteSourceComponent, ADTCultRiteDoAfterEvent>(OnRiteDoAfter);
        SubscribeLocalEvent<ADTCultRiteSourceComponent, ComponentShutdown>(OnRiteSourceShutdown);
        SubscribeLocalEvent<ADTCultTalismanComponent, UseInHandEvent>(OnTalismanUse);
        SubscribeLocalEvent<ADTCultTalismanComponent, AfterInteractEvent>(OnTalismanInteract);
        SubscribeLocalEvent<ADTCultTalismanComponent, ExaminedEvent>(OnTalismanExamined);
    }

    private void OnAltarInit(Entity<ADTCultAltarComponent> ent, ref MapInitEvent args)
    {
        EnsureComp<ADTCultRiteSourceComponent>(ent);
    }

    private void OnAltarCollide(Entity<ADTCultAltarComponent> ent, ref PreventCollideEvent args)
    {
        if (TryComp<BuckleComponent>(args.OtherEntity, out var buckle) && buckle.BuckledTo == ent.Owner)
            args.Cancelled = true;
    }

    private EntityUid? GetBuckledSurface(EntityUid? target)
    {
        if (!TryComp<BuckleComponent>(target, out var buckle) || buckle.BuckledTo is not { } strap)
            return target;

        return HasComp<ADTCultAltarComponent>(strap) || HasComp<ADTCultTortureTableComponent>(strap) ? strap : target;
    }

    private void OnAltarExamined(Entity<ADTCultAltarComponent> ent, ref ExaminedEvent args)
    {
        if (CanSeeCult(args.Examiner) && TryGetCult(out var cult))
            args.PushMarkup(Loc.GetString("adt-cult-tome-examine-resources", ("favor", (int) cult.Comp.Favor), ("piety", (int) cult.Comp.Piety)));
    }

    public ProtoId<OrganCategoryPrototype>? GetOrganCategory(EntityUid item)
    {
        if (TryComp<OrganComponent>(item, out var organ))
            return organ.Category;

        return _detachable.TryGetDetachedOrgan(item, out var detached) && TryComp<OrganComponent>(detached, out var inner) ? inner.Category : null;
    }

    private void OnAltarInteract(Entity<ADTCultAltarComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || GetAltarTarget(ent) != null)
            return;

        if (!IsCultist(args.User))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-altar-unknown"), args.User, args.User);
            return;
        }

        args.Handled = true;

        if (!TryGetCult(out var cult) || cult.Comp.Aspects.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-need-aspects"), args.User, args.User);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.OfferingTime, new ADTCultOfferingDoAfterEvent(), ent, ent)
        {
            BreakOnMove = true,
        });
    }

    private void OnOffering(Entity<ADTCultAltarComponent> ent, ref ADTCultOfferingDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !TryGetCult(out var cult))
            return;

        args.Handled = true;
        var accepted = false;

        foreach (var item in _lookup.GetEntitiesInRange<ItemComponent>(Transform(ent).Coordinates, ent.Comp.OfferingRange, LookupFlags.Uncontained))
        {
            if (Transform(item).Anchored || HasComp<UnremoveableComponent>(item) || HasComp<ADTCultTomeComponent>(item) || HasComp<ADTCultTalismanComponent>(item) || HasMind(item))
                continue;

            var best = 0f;
            foreach (var (id, power) in cult.Comp.Aspects)
            {
                var value = ProtoMan.Index(id).Offerings.Sum(offering => offering.GetValue(EntityManager, item));
                if (power > 1)
                    value *= 1 + MathF.Log(power);

                best = Math.Max(best, value);
            }

            if (best <= ent.Comp.MinOffering)
            {
                if (best > 0)
                    Popup.PopupEntity(Loc.GetString("adt-cult-offering-small", ("item", item.Owner)), args.User, args.User);

                continue;
            }

            AdjustFavor(cult, best);
            SpawnSparks(Transform(item).Coordinates);
            QueueDel(item);
            accepted = true;
        }

        if (!accepted)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-offering-nothing"), args.User, args.User);
            return;
        }

        Popup.PopupEntity(Loc.GetString("adt-cult-offering-accepted"), args.User, args.User);
        UpdateAltarUi(ent);
    }

    private bool HasMind(EntityUid item)
    {
        return _mind.TryGetMind(item, out _, out _);
    }

    private void OpenAltar(Entity<ADTCultAltarComponent> ent, EntityUid user, bool talisman = false)
    {
        if (!TryGetCult(out var cult))
            return;

        if (!cult.Comp.SectChosen && (!TryComp<ADTCultistComponent>(user, out var cultist) || !cultist.Leader))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-altar-leader"), user, user, PopupType.MediumCaution);
            return;
        }

        EnsureComp<UserInterfaceComponent>(ent);

        if (!_ui.HasUi(ent, ADTCultAltarUiKey.Key))
            _ui.SetUi(ent.Owner, ADTCultAltarUiKey.Key, new InterfaceData("ADTCultAltarBoundUserInterface"));

        UpdateAltarUi(ent, talisman);
        _ui.TryOpenUi(ent.Owner, ADTCultAltarUiKey.Key, user);
    }

    private void UpdateAltarUi(Entity<ADTCultAltarComponent> ent, bool talisman = false)
    {
        if (!TryGetCult(out var cult) || !_ui.HasUi(ent, ADTCultAltarUiKey.Key))
            return;

        var state = new ADTCultAltarState
        {
            ChoosingSect = !cult.Comp.SectChosen,
            CanChooseSect = !cult.Comp.SectChosen,
            Talisman = talisman,
            Busy = EnsureComp<ADTCultRiteSourceComponent>(ent).Busy,
            Favor = cult.Comp.Favor,
            MaxFavor = cult.Comp.MaxFavor,
            Piety = cult.Comp.Piety,
            PassiveGain = cult.Comp.PassiveGain,
            Members = GetMembers().Count(member => !_mobState.IsDead(member)),
            Aspects = new(cult.Comp.Aspects),
            Techs = cult.Comp.Techs.ToList(),
        };

        foreach (var rite in ProtoMan.EnumeratePrototypes<ADTCultRitePrototype>().OrderBy(rite => rite.Order).ThenBy(rite => rite.ID))
        {
            if (talisman && !rite.CanTalisman)
                continue;

            if (rite.NeedsNarsieObjective && !HasObjective(cult, ADTCultObjectiveKind.Narsie))
                continue;

            var multiplier = talisman ? 2 : 1;
            state.Rites.Add(new ADTCultAltarRiteEntry(rite.ID, rite.Favor * multiplier, rite.Piety * multiplier, GetPower(cult, rite.Aspects), Satisfies(cult, rite.Aspects)));
        }

        _ui.SetUiState(ent.Owner, ADTCultAltarUiKey.Key, state);
    }

    private void OnSectSelected(Entity<ADTCultAltarComponent> ent, ref ADTCultAltarSectMessage args)
    {
        if (!TryGetCult(out var cult) || cult.Comp.SectChosen || !TryComp<ADTCultistComponent>(args.Actor, out var cultist) || !cultist.Leader)
            return;

        if (!ProtoMan.TryIndex(args.Sect, out var sect) || args.Custom.Count != sect.CustomAspects || args.Custom.Any(id => !ProtoMan.HasIndex(id)))
            return;

        cult.Comp.SectChosen = true;
        cult.Comp.Sect = sect.ID;

        foreach (var (aspect, power) in sect.Aspects)
        {
            AddAspect(cult, aspect, power);
        }

        foreach (var aspect in args.Custom)
        {
            AddAspect(cult, aspect);
        }

        SendMessage(cult, Loc.GetString(sect.Greeting));
        UpdateAltarUi(ent);
    }

    private void OnRiteSelected(Entity<ADTCultAltarComponent> ent, ref ADTCultAltarRiteMessage args)
    {
        if (!IsCultist(args.Actor) || _mobState.IsIncapacitated(args.Actor) || !ProtoMan.TryIndex(args.Rite, out var rite) || !TryGetCult(out var cult))
            return;

        if (!Satisfies(cult, rite.Aspects))
            return;

        _hands.TryGetActiveItem(args.Actor, out var held);

        if (TryComp<ADTCultTalismanComponent>(held, out var talisman))
        {
            StartTalisman(cult, ent, (held.Value, talisman), rite, args.Actor);
            return;
        }

        if (!HasComp<ADTCultTomeComponent>(held) && !HasComp<ADTCultTomeComponent>(args.Actor))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-altar-need-tome"), args.Actor, args.Actor);
            return;
        }

        _ui.CloseUi(ent.Owner, ADTCultAltarUiKey.Key, args.Actor);
        TryStartRite((ent, EnsureComp<ADTCultRiteSourceComponent>(ent)), args.Actor, rite, GetPower(cult, rite.Aspects));
    }

    private void StartTalisman(Entity<ADTCultRuleComponent> cult, Entity<ADTCultAltarComponent> ent, Entity<ADTCultTalismanComponent> talisman, ADTCultRitePrototype rite, EntityUid user)
    {
        if (talisman.Comp.Rite != null)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-talisman-charged"), user, user);
            return;
        }

        if (!rite.CanTalisman || !CheckCosts(cult, rite.Favor * 2, rite.Piety * 2, user))
            return;

        _ui.CloseUi(ent.Owner, ADTCultAltarUiKey.Key, user);
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, ent.Comp.TalismanTime, new ADTCultTalismanDoAfterEvent(rite.ID), ent, ent, talisman)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    private void OnTalismanCharged(Entity<ADTCultAltarComponent> ent, ref ADTCultTalismanDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !TryGetCult(out var cult) || !TryComp<ADTCultTalismanComponent>(args.Used, out var talisman) || talisman.Rite != null)
            return;

        args.Handled = true;

        if (!ProtoMan.TryIndex<ADTCultRitePrototype>(args.Rite, out var rite) || !TryPay(cult, rite.Favor * 2, rite.Piety * 2, args.User))
            return;

        talisman.Rite = rite.ID;
        talisman.Power = Math.Max(1, (int) MathF.Round(MathF.Sqrt(GetPower(cult, rite.Aspects))));
        Popup.PopupEntity(Loc.GetString("adt-cult-talisman-done"), args.User, args.User);
    }

    private void OnTalismanInteract(Entity<ADTCultTalismanComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || !IsCultist(args.User) || GetBuckledSurface(args.Target) is not { } target || !TryComp<ADTCultAltarComponent>(target, out var altar))
            return;

        args.Handled = true;

        if (ent.Comp.Rite != null)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-talisman-charged"), args.User, args.User);
            return;
        }

        OpenAltar((target, altar), args.User, true);
    }

    private void OnTalismanExamined(Entity<ADTCultTalismanComponent> ent, ref ExaminedEvent args)
    {
        if (!CanSeeCult(args.Examiner))
            return;

        args.PushMarkup(ent.Comp.Rite is { } rite
            ? Loc.GetString("adt-cult-talisman-examine", ("rite", Loc.GetString(ProtoMan.Index(rite).Name)))
            : Loc.GetString("adt-cult-talisman-empty"));
    }

    private void OnTalismanUse(Entity<ADTCultTalismanComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !IsCultist(args.User) || ent.Comp.Rite is not { } id)
            return;

        args.Handled = true;
        var source = EnsureComp<ADTCultRiteSourceComponent>(ent);

        if (source.Busy)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-talisman-busy"), args.User, args.User);
            return;
        }

        Damage(args.User, _random.NextFloat(1, ent.Comp.MaxUseDamage), _random.NextFloat(1, ent.Comp.MaxUseDamage));
        TryStartRite((ent, source), args.User, ProtoMan.Index(id), ent.Comp.Power);
    }

    private EntityUid? GetAltarTarget(EntityUid source)
    {
        return TryComp<StrapComponent>(source, out var strap) && strap.BuckledEntities.Count > 0 ? strap.BuckledEntities.First() : null;
    }

    private bool IsFree(EntityUid source)
    {
        return HasComp<ADTCultTalismanComponent>(source);
    }

    private float GetRiteCost(Entity<ADTCultRiteSourceComponent> source, ADTCultRitePrototype rite, ADTCultRiteArgs args)
    {
        if (IsFree(source))
            return 0;

        var cost = (float) rite.Favor;
        foreach (var effect in rite.Effects)
        {
            cost *= effect.GetCostMultiplier(EntityManager, args);
        }

        return cost;
    }

    private bool CanPerformRite(Entity<ADTCultRuleComponent> cult, Entity<ADTCultRiteSourceComponent> source, ADTCultRitePrototype rite, ADTCultRiteArgs args)
    {
        if (!IsFree(source) && !Transform(source).Anchored)
            return false;

        foreach (var effect in rite.Effects)
        {
            if (effect.CanStart(EntityManager, args, out var reason))
                continue;

            if (reason != null)
                Popup.PopupEntity(Loc.GetString(reason), args.User, args.User, PopupType.MediumCaution);

            return false;
        }

        return CheckCosts(cult, GetRiteCost(source, rite, args), IsFree(source) ? 0 : rite.Piety, args.User);
    }

    public bool TryStartRite(Entity<ADTCultRiteSourceComponent> source, EntityUid user, ADTCultRitePrototype rite, int power, bool confirmed = false)
    {
        if (!TryGetCult(out var cult))
            return false;

        if (source.Comp.Busy)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-altar-busy"), user, user);
            return false;
        }

        var riteArgs = new ADTCultRiteArgs(source, user, GetAltarTarget(source), rite, power);
        if (!CanPerformRite(cult, source, rite, riteArgs))
            return false;

        if (rite.Confirmation is { } confirmation && !confirmed && TryComp<ActorComponent>(user, out var leader))
        {
            var uid = source.Owner;
            AskChoice(leader.PlayerSession, Loc.GetString(rite.Name), Loc.GetString(confirmation), accepted =>
            {
                if (accepted && !TerminatingOrDeleted(user) && !_mobState.IsIncapacitated(user) && TryComp<ADTCultRiteSourceComponent>(uid, out var comp) && _interaction.InRangeUnobstructed(user, uid))
                    TryStartRite((uid, comp), user, rite, power, true);
            });
            return true;
        }

        source.Comp.Busy = true;
        source.Comp.Rite = rite.ID;
        source.Comp.User = user;
        source.Comp.Power = power;
        _appearance.SetData(source, ADTCultStructureVisuals.Active, true);
        Popup.PopupEntity(Loc.GetString("adt-cult-rite-started", ("rite", Loc.GetString(rite.Name))), user, user);

        if (rite.Pedestals.Count > 0)
        {
            if (TryStartPedestals(source, rite, user))
                return true;

            ResetRite(source);
            return false;
        }

        if (rite.Consent is { } consent && riteArgs.Target is { } target && !_mobState.IsDead(target))
        {
            if (!TryComp<ActorComponent>(target, out var actor))
            {
                StartRiteStep(source, rite, 0, false);
                return true;
            }

            Popup.PopupEntity(Loc.GetString("adt-cult-rite-consent-wait"), user, user);
            AskChoice(actor.PlayerSession, Loc.GetString(rite.Name), Loc.GetString(consent), accepted => OnRiteConsent(source.Owner, rite.ID, accepted));
            return true;
        }

        StartRiteStep(source, rite, 0, false);
        return true;
    }

    public void AskChoice(ICommonSession session, string title, string text, Action<bool> callback)
    {
        _eui.OpenEui(new ADTCultChoiceEui(title, text, callback), session);
    }

    private void OnRiteConsent(EntityUid uid, ProtoId<ADTCultRitePrototype> rite, bool accepted)
    {
        if (!TryComp<ADTCultRiteSourceComponent>(uid, out var source) || !source.Busy || source.Rite != rite)
            return;

        if (accepted)
        {
            StartRiteStep((uid, source), ProtoMan.Index(rite), 0, true);
            return;
        }

        Popup.PopupEntity(Loc.GetString("adt-cult-rite-consent-refused"), source.User, source.User);
        ResetRite((uid, source));
    }

    private void StartRiteStep(Entity<ADTCultRiteSourceComponent> source, ADTCultRitePrototype rite, int step, bool consented)
    {
        var standing = rite.Steps > 1;
        var delay = standing ? step == 0 ? source.Comp.StandingPreparation : rite.Duration / (rite.Steps - 1) : rite.Duration;

        var doAfter = new DoAfterArgs(EntityManager, source.Comp.User, delay, new ADTCultRiteDoAfterEvent(rite.ID, step, consented), source, source)
        {
            BreakOnMove = standing,
            NeedHand = false,
            DistanceThreshold = 2f,
            BreakOnDamage = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            ResetRite(source);
    }

    private void OnRiteDoAfter(Entity<ADTCultRiteSourceComponent> ent, ref ADTCultRiteDoAfterEvent args)
    {
        if (args.Handled || !ent.Comp.Busy)
            return;

        args.Handled = true;

        if (args.Cancelled || !ProtoMan.TryIndex<ADTCultRitePrototype>(args.Rite, out var rite) || _mobState.IsIncapacitated(args.User))
        {
            ResetRite(ent);
            return;
        }

        if (rite.Steps <= 1)
        {
            FinishRite(ent, rite);
            return;
        }

        var riteArgs = new ADTCultRiteArgs(ent, args.User, GetAltarTarget(ent), rite, ent.Comp.Power);

        if (args.Step > 0)
        {
            if (args.Step < rite.Steps && Loc.TryGetString($"adt-cult-rite-{rite.ID.ToLowerInvariant()}-step-{args.Step}", out var phrase))
                _chatSystem.TrySendInGameICMessage(args.User, phrase, InGameICChatType.Speak, false);

            foreach (var effect in rite.Effects)
            {
                effect.Step(EntityManager, riteArgs, args.Step);
            }
        }

        if (args.Step >= rite.Steps)
        {
            FinishRite(ent, rite);
            return;
        }

        StartRiteStep(ent, rite, args.Step + 1, args.Consented);
    }

    private void FinishRite(Entity<ADTCultRiteSourceComponent> source, ADTCultRitePrototype rite)
    {
        var user = source.Comp.User;
        var riteArgs = new ADTCultRiteArgs(source, user, GetAltarTarget(source), rite, source.Comp.Power);

        if (!TryGetCult(out var cult) || !CanPerformRite(cult, source, rite, riteArgs))
        {
            ResetRite(source);
            return;
        }

        var cost = GetRiteCost(source, rite, riteArgs);
        var free = IsFree(source);

        if (rite.Invocation is { } invocation)
            _chatSystem.TrySendInGameICMessage(user, Loc.GetString(invocation), InGameICChatType.Speak, false);

        var success = false;
        foreach (var effect in rite.Effects)
        {
            success |= effect.Invoke(EntityManager, riteArgs);
        }

        if (success)
        {
            if (!free)
            {
                AdjustFavor(cult, -cost);
                AdjustPiety(cult, -rite.Piety);
            }

            cult.Comp.RiteCounts[rite.ID] = cult.Comp.RiteCounts.GetValueOrDefault(rite.ID) + 1;
        }

        if (!TerminatingOrDeleted(source))
            ResetRite(source);
    }

    private void ResetRite(Entity<ADTCultRiteSourceComponent> source)
    {
        ReleasePedestals(source);
        source.Comp.Busy = false;
        source.Comp.Rite = null;

        if (TerminatingOrDeleted(source))
            return;

        _appearance.SetData(source, ADTCultStructureVisuals.Active, false);

        if (TryComp<ADTCultAltarComponent>(source, out var altar))
            UpdateAltarUi((source, altar));
    }

    private void OnRiteSourceShutdown(Entity<ADTCultRiteSourceComponent> ent, ref ComponentShutdown args)
    {
        ReleasePedestals(ent);
    }

    private bool TryOpenReactions(Entity<ADTCultTomeComponent> tome, EntityUid target, EntityUid user)
    {
        if (!TryGetCult(out var cult) || !_solution.TryGetRefillableSolution(target, out _, out var solution))
            return false;

        var options = ProtoMan.EnumeratePrototypes<ADTCultReactionPrototype>()
            .Where(reaction => solution.ContainsPrototype(reaction.From) && Satisfies(cult, reaction.Aspects))
            .Select(reaction => new ADTCultRadialOption(ReactionPrefix + reaction.ID,
                GetCostText(Loc.GetString(reaction.Name), solution.GetTotalPrototypeQuantity(reaction.From).Float() * reaction.FavorPerUnit, 0),
                reaction.Icon))
            .ToList();

        if (options.Count == 0)
            return false;

        tome.Comp.ReactionTarget = target;
        OpenRadial(tome, user, options);
        return true;
    }

    private void React(Entity<ADTCultTomeComponent> tome, string id, EntityUid user)
    {
        if (tome.Comp.ReactionTarget is not { } target || TerminatingOrDeleted(target) || !TryGetCult(out var cult))
            return;

        tome.Comp.ReactionTarget = null;

        if (!ProtoMan.TryIndex<ADTCultReactionPrototype>(id, out var reaction) || !Satisfies(cult, reaction.Aspects))
            return;

        if (!_interaction.InRangeUnobstructed(user, target) || !_solution.TryGetRefillableSolution(target, out var container, out var solution))
            return;

        var amount = solution.GetTotalPrototypeQuantity(reaction.From);
        if (reaction.FavorPerUnit > 0)
            amount = FixedPoint2.Min(amount, FixedPoint2.New(cult.Comp.Favor / reaction.FavorPerUnit));

        if (amount <= 0)
            return;

        AdjustFavor(cult, -amount.Float() * reaction.FavorPerUnit);
        _solution.RemoveReagent(container.Value, reaction.From, amount);
        _solution.TryAddReagent(container.Value, reaction.To, amount);
        SpawnSparks(Transform(target).Coordinates);
        _audio.PlayPvs(tome.Comp.ReactionSound, target);
        Popup.PopupEntity(Loc.GetString("adt-cult-reaction-done", ("container", target)), user, user);
    }

}
