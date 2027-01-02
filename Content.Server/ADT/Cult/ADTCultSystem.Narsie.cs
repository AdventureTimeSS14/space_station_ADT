using System.Linq;
using Content.Server.RoundEnd;
using Content.Shared.ADT.Cult;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    [Dependency] private RoundEndSystem _roundEnd = default!;

    private static readonly Color NarsieLight = Color.FromHex("#3a0808");

    private void InitializeNarsie()
    {
        SubscribeLocalEvent<ADTCultNarsieComponent, MapInitEvent>(OnNarsieInit);
    }

    public bool CanSummonNarsie(ADTCultRiteArgs args, int members, out LocId? reason)
    {
        reason = null;

        if (!TryGetCult(out var cult))
            return false;

        if (cult.Comp.NarsieRisen)
        {
            reason = "adt-cult-narsie-already";
            return false;
        }

        if (!HasObjective(cult, ADTCultObjectiveKind.Narsie))
        {
            reason = "adt-cult-narsie-no-objective";
            return false;
        }

        if (HasObjective(cult, ADTCultObjectiveKind.Sacrifice) && !IsSacrificeDone(cult))
        {
            reason = "adt-cult-narsie-sacrifice";
            return false;
        }

        if (IsInHeaven(args.Source))
        {
            reason = "adt-cult-narsie-heaven";
            return false;
        }

        if (GetAcolytes(args.Source, 3.5f).Count(member => !HasComp<ADTCultHomunculusComponent>(member)) >= members)
            return true;

        reason = "adt-cult-narsie-members";
        return false;
    }

    public bool RiteNarsie(ADTCultRiteArgs args, ADTCultNarsieRite rite)
    {
        if (!TryGetCult(out var cult))
            return false;

        cult.Comp.NarsieRisen = true;
        var omen = Spawn(rite.Omen, Transform(args.Source).Coordinates);
        EnsureComp<ADTCultNarsieOmenComponent>(omen).SummonTime = _timing.CurTime + rite.SummonDelay;

        if (Transform(args.Source).MapUid != null)
            _map.SetAmbientLight(Transform(args.Source).MapID, NarsieLight);

        return true;
    }

    private void OnNarsieInit(Entity<ADTCultNarsieComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextStep = _timing.CurTime + ent.Comp.WakeDelay;
        ent.Comp.ShuttleAt = _timing.CurTime + ent.Comp.ShuttleDelay;
        ent.Comp.NextPortal = _timing.CurTime + ent.Comp.PortalInterval;

        _audio.PlayGlobal(ent.Comp.Sound, Filter.Broadcast(), true);
        _chatSystem.DispatchGlobalAnnouncement(Loc.GetString("adt-cult-narsie-risen"), Loc.GetString("adt-cult-narsie-sender"), false, colorOverride: Color.Red);
    }

    private void UpdateNarsie()
    {
        var omens = EntityQueryEnumerator<ADTCultNarsieOmenComponent, TransformComponent>();
        while (omens.MoveNext(out var uid, out var omen, out var omenXform))
        {
            if (omen.SummonTime == TimeSpan.Zero || _timing.CurTime < omen.SummonTime)
                continue;

            _audio.PlayGlobal(omen.Sound, Filter.Broadcast(), true);
            Spawn(omen.Prototype, omenXform.Coordinates);
            QueueDel(uid);
        }

        var query = EntityQueryEnumerator<ADTCultNarsieComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var narsie, out var xform))
        {
            MoveNarsie((uid, narsie), xform);

            if (narsie.ShuttleAt is { } shuttle && _timing.CurTime >= shuttle)
            {
                narsie.ShuttleAt = null;
                _roundEnd.RequestRoundEnd(narsie.ShuttleTime, null, null, false, "adt-cult-narsie-shuttle", "adt-cult-narsie-shuttle-sender", true);
            }

            if (narsie.Portals > 0 && _timing.CurTime >= narsie.NextPortal)
            {
                narsie.NextPortal = _timing.CurTime + narsie.PortalInterval;
                narsie.Portals--;

                if (GetStationDestination() is { } destination)
                    Spawn(narsie.Portal, destination);
            }

            if (_timing.CurTime < narsie.NextStep)
                continue;

            var cult = EnsureCult();
            cult.Comp.NarsieRisen = true;
            narsie.NextStep = _timing.CurTime + narsie.StepInterval;
            UpdateEminenceTrail(cult);
            ConsumeAround((uid, narsie), xform, cult);

            if (TerminatingOrDeleted(narsie.Target) || _random.Prob(narsie.RetargetChance) || IsBadTarget(narsie.Target, xform))
                PickNarsieTarget((uid, narsie), xform);

            if (!_random.Prob(narsie.MesmerizeChance))
                continue;

            foreach (var victim in GetHeretics(uid, narsie.MesmerizeRange, false))
            {
                Stun.TryUpdateParalyzeDuration(victim, narsie.MesmerizeTime);
                Popup.PopupEntity(Loc.GetString("adt-cult-narsie-mesmerize"), victim, victim, PopupType.LargeCaution);
            }
        }
    }

    private bool IsBadTarget(EntityUid? target, TransformComponent xform)
    {
        return target is not { } uid || Transform(uid).MapID != xform.MapID || IsCultist(uid);
    }

    private void MoveNarsie(Entity<ADTCultNarsieComponent> ent, TransformComponent xform)
    {
        if (ent.Comp.Target is not { } target || TerminatingOrDeleted(target) || IsBadTarget(target, xform))
            return;

        var position = _transform.GetWorldPosition(xform);
        var delta = _transform.GetWorldPosition(target) - position;
        var distance = delta.Length();

        if (distance < 0.1f)
            return;

        var step = Math.Min(distance, ent.Comp.Speed * (float) _timing.TickPeriod.TotalSeconds);
        _transform.SetWorldPosition((ent, xform), position + delta / distance * step);
    }

    private void PickNarsieTarget(Entity<ADTCultNarsieComponent> ent, TransformComponent xform)
    {
        var living = new List<EntityUid>();
        var others = new List<EntityUid>();

        foreach (var session in _player.Sessions)
        {
            if (session.AttachedEntity is not { } player || Transform(player).MapID != xform.MapID || IsCultist(player))
                continue;

            if (HasComp<MobStateComponent>(player) && !_mobState.IsDead(player))
                living.Add(player);
            else
                others.Add(player);
        }

        if (living.Count == 0)
            living = others;

        if (living.Count == 0)
        {
            ent.Comp.Target = null;
            return;
        }

        ent.Comp.Target = _random.Pick(living);
        Popup.PopupEntity(Loc.GetString("adt-cult-narsie-target"), ent.Comp.Target.Value, ent.Comp.Target.Value, PopupType.LargeCaution);
    }

    private void ConsumeAround(Entity<ADTCultNarsieComponent> ent, TransformComponent xform, Entity<ADTCultRuleComponent> cult)
    {
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(xform.Coordinates, ent.Comp.ConsumeRange))
        {
            if (!IsCultist(mob) && !TerminatingOrDeleted(mob))
                _gibbing.Gib(mob);
        }

        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        ReligifyCircle(cult, (gridUid, grid), xform.LocalPosition, ent.Comp.ConsumeRange, ent.Comp.FloorChance, ent.Comp.WallChance);

        if (_areas.TryGetArea(xform.Coordinates, out var area))
            cult.Comp.Territory.Add((gridUid, area.Value.Id));

        if (_random.Prob(ent.Comp.AnomalyChance * 10))
            Spawn(_random.Pick(cult.Comp.Anomalies), xform.Coordinates.Offset(_random.NextVector2(ent.Comp.ConsumeRange)));
    }
}
