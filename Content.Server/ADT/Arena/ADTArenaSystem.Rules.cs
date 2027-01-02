using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.Mobs;
using Robust.Shared.Physics.Events;

namespace Content.Server.ADT.Arena;

public sealed partial class ADTArenaSystem
{
    private void InitializeRules()
    {
        SubscribeLocalEvent<ADTArenaAvatarComponent, MobStateChangedEvent>(OnAvatarMobState);
        SubscribeLocalEvent<ADTArenaGoalComponent, StartCollideEvent>(OnGoalCollide);
        SubscribeLocalEvent<ADTArenaBallComponent, StartCollideEvent>(OnBallCollide);
    }

    private void OnAvatarMobState(Entity<ADTArenaAvatarComponent> ent, ref MobStateChangedEvent args)
    {
        if (ent.Comp.Console is { } owner)
        {
            var state = new ADTArenaAvatarStateEvent(ent.Comp.Team, ent.Owner, args.NewMobState);
            RaiseLocalEvent(owner, ref state);

            if (state.Handled)
                return;
        }

        if (args.NewMobState == MobState.Alive)
            return;

        if (ent.Comp.Console is not { } console || !TryComp<ADTArenaSessionComponent>(console, out var session))
            return;

        if (!_prototypes.TryIndex(session.Game, out var game))
            return;

        if (game.DeathEffect is { } effect)
            Spawn(effect, Transform(ent).Coordinates);

        var side = ADTArenaTeams.Side(ent.Comp.Team);

        foreach (var (team, avatar) in session.Avatars)
        {
            if (avatar != ent.Owner && ADTArenaTeams.Side(team) == side && _mobState.IsAlive(avatar))
                return;
        }

        Score((console, session), ADTArenaTeams.Opposite(ent.Comp.Team));
    }

    private void OnGoalCollide(Entity<ADTArenaGoalComponent> ent, ref StartCollideEvent args)
    {
        if (!HasComp<ADTArenaBallComponent>(args.OtherEntity) || Transform(ent).MapUid is not { } map)
            return;

        var query = EntityQueryEnumerator<ADTArenaSessionComponent>();
        while (query.MoveNext(out var console, out var session))
        {
            if (session.Map != map)
                continue;

            Score((console, session), ADTArenaTeams.Opposite(ent.Comp.Team), ent.Owner);
            return;
        }
    }

    private void OnBallCollide(Entity<ADTArenaBallComponent> ent, ref StartCollideEvent args)
    {
        if (args.OurFixtureId != ent.Comp.KickFixture || !HasComp<ADTArenaAvatarComponent>(args.OtherEntity))
            return;

        var now = _timing.CurTime;
        if (now < ent.Comp.NextKick)
            return;

        ent.Comp.NextKick = now + ent.Comp.KickCooldown;

        var direction = _transform.GetWorldPosition(ent) - _transform.GetWorldPosition(args.OtherEntity);
        if (direction.LengthSquared() < 0.0001f)
            return;

        direction = direction.Normalized() * ent.Comp.KickDistance;

        _throwing.TryThrow(ent, direction, ent.Comp.KickSpeed, args.OtherEntity, playSound: false, doSpin: false, recoil: false);
        _audio.PlayPvs(ent.Comp.KickSound, ent);
    }
}
