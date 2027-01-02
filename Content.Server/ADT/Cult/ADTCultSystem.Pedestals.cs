using System.Linq;
using System.Numerics;
using Content.Server.Beam;
using Content.Shared.ADT.Cult;
using Content.Shared.Examine;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Audio;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private BeamSystem _beam = default!;

    private void InitializePedestals()
    {
        SubscribeLocalEvent<ADTCultPedestalComponent, ExaminedEvent>(OnPedestalExamined);
    }

    private void OnPedestalExamined(Entity<ADTCultPedestalComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Rule is { } rule && ent.Comp.Remaining > 0 && CanSeeCult(args.Examiner))
            args.PushMarkup(Loc.GetString("adt-cult-pedestal-examine", ("name", Loc.GetString(rule.Name)), ("count", ent.Comp.Remaining)));
    }

    private bool TryStartPedestals(Entity<ADTCultRiteSourceComponent> source, ADTCultRitePrototype rite, EntityUid user)
    {
        if (!TryComp<ADTCultAltarComponent>(source, out var altar))
            return false;

        var center = _transform.GetWorldPosition(source);
        var pedestals = _lookup.GetEntitiesInRange<ADTCultPedestalComponent>(Transform(source).Coordinates, altar.PedestalRange)
            .Where(pedestal => pedestal.Comp.Altar == null && Transform(pedestal).Anchored)
            .OrderBy(pedestal => (_transform.GetWorldPosition(pedestal) - center).ToAngle().Theta)
            .ToList();

        if (pedestals.Count < rite.Pedestals.Count)
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-pedestal-missing", ("count", rite.Pedestals.Count - pedestals.Count)), user, user, PopupType.MediumCaution);
            return false;
        }

        source.Comp.Pedestals.Clear();
        source.Comp.PedestalIndex = 0;

        for (var i = 0; i < rite.Pedestals.Count; i++)
        {
            var pedestal = pedestals[i * pedestals.Count / rite.Pedestals.Count];
            var rule = rite.Pedestals[i];
            pedestal.Comp.Altar = source;
            pedestal.Comp.Rule = rule;
            pedestal.Comp.Remaining = rule.Amount;
            pedestal.Comp.Position = _transform.GetMapCoordinates(pedestal);
            source.Comp.Pedestals.Add(pedestal);
            SetPedestalDisplay(pedestal, rule);
            SpawnSparks(Transform(pedestal).Coordinates);
        }

        source.Comp.PedestalDelay = rite.Duration / rite.Pedestals.Sum(rule => rule.Amount);
        source.Comp.NextPedestalStep = _timing.CurTime + source.Comp.PedestalDelay;
        source.Comp.PedestalTimeout = _timing.CurTime + altar.PedestalWaiting;
        source.Comp.AnnounceAt = rite.NeedsNarsieObjective ? _timing.CurTime + altar.NarsieAnnouncementDelay : null;
        return true;
    }

    private void SetPedestalDisplay(EntityUid uid, ADTCultPedestalRule? rule)
    {
        var display = EnsureComp<ADTCultPedestalDisplayComponent>(uid);
        display.Icon = rule?.Icon;
        Dirty(uid, display);
        _appearance.SetData(uid, ADTCultStructureVisuals.Active, rule != null);
    }

    private void ReleasePedestals(Entity<ADTCultRiteSourceComponent> source)
    {
        foreach (var uid in source.Comp.Pedestals)
        {
            if (TerminatingOrDeleted(uid) || !TryComp<ADTCultPedestalComponent>(uid, out var pedestal))
                continue;

            pedestal.Altar = null;
            pedestal.Rule = null;
            pedestal.Remaining = 0;
            SetPedestalDisplay(uid, null);
        }

        source.Comp.Pedestals.Clear();
        source.Comp.AnnounceAt = null;
    }

    private void UpdatePedestals()
    {
        var query = EntityQueryEnumerator<ADTCultRiteSourceComponent>();
        while (query.MoveNext(out var uid, out var source))
        {
            if (source.Pedestals.Count == 0)
                continue;

            if (source.AnnounceAt is { } announce && _timing.CurTime >= announce)
            {
                source.AnnounceAt = null;
                AnnounceNarsieRite(uid, TryGetCult(out var cult) ? cult.Comp.NarsieAnnouncementSound : null);
            }

            if (_timing.CurTime < source.NextPedestalStep)
                continue;

            source.NextPedestalStep = _timing.CurTime + source.PedestalDelay;
            StepPedestals((uid, source));
        }
    }

    private void AnnounceNarsieRite(EntityUid altar, SoundSpecifier? sound)
    {
        var area = _areas.TryGetArea(Transform(altar).Coordinates, out var id)
            ? GetAreaName(id.Value.Id)
            : Loc.GetString("adt-cult-narsie-unknown-area");

        _chatSystem.DispatchGlobalAnnouncement(Loc.GetString("adt-cult-narsie-announcement", ("area", area)), announcementSound: sound, colorOverride: Color.Red);
    }

    private void StepPedestals(Entity<ADTCultRiteSourceComponent> source)
    {
        if (source.Comp.Rite is not { } id
            || !ProtoMan.TryIndex(id, out var rite)
            || !TryGetCult(out var cult)
            || !TryComp<ADTCultAltarComponent>(source, out var altar))
        {
            ResetRite(source);
            return;
        }

        var args = new ADTCultRiteArgs(source, source.Comp.User, GetAltarTarget(source), rite, source.Comp.Power);
        var broken = _timing.CurTime > source.Comp.PedestalTimeout
            || TerminatingOrDeleted(source.Comp.User)
            || source.Comp.Pedestals.Any(uid => TerminatingOrDeleted(uid)
                || !Transform(uid).Anchored
                || !TryComp<ADTCultPedestalComponent>(uid, out var comp)
                || !comp.Position.InRange(_transform.GetMapCoordinates(uid), 0.1f));

        if (broken || !CanPerformRite(cult, source, rite, args))
        {
            Popup.PopupEntity(Loc.GetString("adt-cult-pedestal-failed"), source, PopupType.LargeCaution);
            ResetRite(source);
            return;
        }

        var current = source.Comp.Pedestals[source.Comp.PedestalIndex];
        var pedestal = Comp<ADTCultPedestalComponent>(current);

        if (pedestal.Rule is not { } rule || !TryConsume(current, rule))
            return;

        _beam.TryCreateBeam(current, source, altar.PedestalBeam);
        source.Comp.PedestalTimeout = _timing.CurTime + altar.PedestalWaiting;
        pedestal.Remaining--;

        if (pedestal.Remaining > 0)
            return;

        SetPedestalDisplay(current, null);
        source.Comp.PedestalIndex++;

        if (source.Comp.PedestalIndex >= source.Comp.Pedestals.Count)
            FinishRite(source, rite);
    }

    private bool TryConsume(EntityUid pedestal, ADTCultPedestalRule rule)
    {
        foreach (var item in _lookup.GetEntitiesInRange<ItemComponent>(Transform(pedestal).Coordinates, 0.6f, LookupFlags.Uncontained))
        {
            if (TerminatingOrDeleted(item) || Transform(item).Anchored)
                continue;

            var matches = rule.Organ != null && GetOrganCategory(item) == rule.Organ
                || rule.Whitelist != null && _whitelist.IsValid(rule.Whitelist, item)
                || rule.Stack != null && CompOrNull<StackComponent>(item)?.StackTypeId == rule.Stack
                || MetaData(item).EntityPrototype?.ID is { } id && rule.Prototypes.Contains(id);

            if (!matches)
                continue;

            if (TryComp<StackComponent>(item, out var stack) && stack.Count > 1)
                _stack.SetCount((item, stack), stack.Count - 1);
            else
                QueueDel(item);

            return true;
        }

        return false;
    }
}
