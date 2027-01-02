using Content.Server.Instruments;
using Content.Shared.ADT.Cult;
using Content.Shared.Damage;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.ADT.Cult;

public sealed partial class ADTCultSystem
{
    private void InitializeSongs()
    {
        SubscribeLocalEvent<ADTCultSongComponent, ComponentStartup>(OnSongStartup);
    }

    private void OnSongStartup(Entity<ADTCultSongComponent> ent, ref ComponentStartup args)
    {
        Popup.PopupEntity(Loc.GetString("adt-cult-song-ready"), ent, ent, PopupType.Medium);
    }

    public bool RiteSong(ADTCultRiteArgs args, ADTCultSongRite rite)
    {
        var given = false;
        foreach (var member in GetAcolytes(args.Source, rite.Range))
        {
            if (HasComp<ADTCultSongComponent>(member) && member != args.User)
                continue;

            EnsureComp<ADTCultSongComponent>(member).Kind = rite.Kind;
            given = true;
        }

        return given;
    }

    private bool IsPlaying(EntityUid uid)
    {
        if (TryComp<InstrumentComponent>(uid, out var own) && own.Playing)
            return true;

        foreach (var held in _hands.EnumerateHeld(uid))
        {
            if (TryComp<InstrumentComponent>(held, out var instrument) && instrument.Playing)
                return true;
        }

        return false;
    }

    private void UpdateSongs()
    {
        var query = EntityQueryEnumerator<ADTCultSongComponent>();
        while (query.MoveNext(out var uid, out var song))
        {
            if (_timing.CurTime < song.NextEffect)
                continue;

            song.NextEffect = _timing.CurTime + song.Interval;

            if (IsPlaying(uid))
            {
                if (!song.Playing)
                {
                    song.Playing = true;
                    song.StartedAt = _timing.CurTime;
                    Popup.PopupEntity(Loc.GetString($"adt-cult-song-start-{song.Kind.ToString().ToLowerInvariant()}"), uid, PopupType.Medium);
                }

                foreach (var listener in GetSongListeners((uid, song)))
                {
                    AffectListener((uid, song), listener);
                }

                continue;
            }

            if (!song.Playing)
                continue;

            if (_timing.CurTime - song.StartedAt >= song.MinDuration)
            {
                foreach (var listener in GetSongListeners((uid, song)))
                {
                    FinishSong((uid, song), listener);
                }
            }
            else
            {
                Popup.PopupEntity(Loc.GetString("adt-cult-song-short"), uid, uid);
            }

            RemCompDeferred<ADTCultSongComponent>(uid);
        }
    }

    private List<EntityUid> GetSongListeners(Entity<ADTCultSongComponent> ent)
    {
        var helpful = ent.Comp.Kind is ADTCultSongKind.Hymn or ADTCultSongKind.Life;
        var listeners = new List<EntityUid>();
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(ent).Coordinates, ent.Comp.Range))
        {
            if (mob.Owner == ent.Owner || _mobState.IsDead(mob) || !helpful && (IsCultist(mob) || IsProtectedByFaith(mob)))
                continue;

            listeners.Add(mob);
        }

        return listeners;
    }

    private void Heal(EntityUid uid, float amount)
    {
        _damageable.HealEvenly(uid, -amount, "Brute");
        _damageable.HealEvenly(uid, -amount, "Burn");
        _damageable.HealEvenly(uid, -amount, "Airloss");
    }

    private void AffectListener(Entity<ADTCultSongComponent> ent, EntityUid listener)
    {
        switch (ent.Comp.Kind)
        {
            case ADTCultSongKind.Hymn:
                if (!IsCultist(listener) && HasComp<ActorComponent>(listener) && TryGetCult(out var cult))
                    AdjustFavor(cult, 2);

                break;
            case ADTCultSongKind.Life:
                Heal(listener, IsCultist(listener) ? 0.8f : 0.4f);
                break;
            case ADTCultSongKind.Pain:
                Damage(listener, 1, 0, ent);
                break;
            case ADTCultSongKind.Lullaby:
                ent.Comp.Listeners[listener] = ent.Comp.Listeners.GetValueOrDefault(listener) + 1;

                if (!_random.Prob(0.25f))
                    break;

                Popup.PopupEntity(Loc.GetString("adt-cult-song-sleepy"), listener, listener);
                _status.TryAddStatusEffectDuration(listener, ent.Comp.SleepyEffect, TimeSpan.FromSeconds(4));
                break;
        }
    }

    private void FinishSong(Entity<ADTCultSongComponent> ent, EntityUid listener)
    {
        switch (ent.Comp.Kind)
        {
            case ADTCultSongKind.Hymn:
                Popup.PopupEntity(Loc.GetString("adt-cult-song-blessed"), listener, listener);
                break;
            case ADTCultSongKind.Life:
                Heal(listener, 7);
                break;
            case ADTCultSongKind.Pain:
                Damage(listener, 14, 0, ent);
                _bloodstream.TryModifyBleedAmount(listener, 5);
                Deafen(listener, 20);
                break;
            case ADTCultSongKind.Lullaby:
                var count = ent.Comp.Listeners.GetValueOrDefault(listener);
                if (count > 0)
                    _status.TryAddStatusEffectDuration(listener, ent.Comp.SleepEffect, TimeSpan.FromSeconds(Math.Round(Math.Sqrt(count))));

                break;
        }
    }
}
