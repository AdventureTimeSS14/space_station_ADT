using Content.Server._Mono.Projectiles.TargetGuided;
using Content.Shared._Mono.FireControl;
using Content.Shared._Mono.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Server._Mono.FireControl;

public sealed partial class FireControlSystem
{
    [Dependency] private TargetGuidedSystem _targetGuided = default!;

    // LuaM Start
    private void InitializeTargetGuided()
    {
        SubscribeLocalEvent<FireControllableComponent, AmmoShotEvent>(OnTargetGuidedShot);
        SubscribeLocalEvent<FireControlConsoleComponent, FireControlConsoleFireEvent>(OnConsoleFireEvent);
    }

    private void OnTargetGuidedShot(Entity<FireControllableComponent> ent, ref AmmoShotEvent args)
    {
        if (args.FiredProjectiles.Count == 0 || !TryComp<GunComponent>(ent, out var gun) ||
            gun.ShootCoordinates is not { } target || !target.IsValid(EntityManager))
            return;

        foreach (var projectile in args.FiredProjectiles)
        {
            if (!TryComp<TargetGuidedComponent>(projectile, out var guided))
                continue;

            guided.ControllingConsole = ent.Comp.FiringConsole;
            _targetGuided.SetTargetPosition(projectile, target, guided);
        }
    }

    private void OnConsoleFireEvent(Entity<FireControlConsoleComponent> ent, ref FireControlConsoleFireEvent args)
    {
        if (Transform(ent).GridUid is not { } grid || !CanFireWeapons(grid))
            return;

        // Only actual cursor messages renew the link. Replaying a cached position masks disconnects.
        var position = GetCoordinates(args.Coordinates);
        var query = EntityQueryEnumerator<TargetGuidedComponent, ProjectileGridPhaseComponent>();
        while (query.MoveNext(out var uid, out var guided, out var phase))
        {
            if (guided.ControllingConsole == ent.Owner && phase.SourceGrid == grid)
                _targetGuided.SetTargetPosition(uid, position, guided);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdatePendingConsoleUi();
    }
    // LuaM End
}
