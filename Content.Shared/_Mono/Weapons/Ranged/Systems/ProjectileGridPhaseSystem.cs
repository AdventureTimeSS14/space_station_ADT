using Content.Shared._Mono.Weapons.Ranged.Components;
using Robust.Shared.Physics.Events;

namespace Content.Shared._Mono.Weapons.Ranged.Systems;

public sealed partial class ProjectileGridPhaseSystem : EntitySystem
{
    [Dependency] private EntityQuery<ProjectileGridPhaseComponent> _phaseQuery;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ProjectileGridPhaseComponent, MapInitEvent>(OnInit);
        SubscribeLocalEvent<ProjectileGridPhaseComponent, PreventCollideEvent>(OnPreventCollide);
    }

    private void OnInit(Entity<ProjectileGridPhaseComponent> ent, ref MapInitEvent args)
    {
        var xform = Transform(ent);
        ent.Comp.SourceGrid ??= xform.GridUid; // LuaM
    }

    private void OnPreventCollide(Entity<ProjectileGridPhaseComponent> ent, ref PreventCollideEvent args)
    {
        if (ShouldPhase(ent.Comp.SourceGrid, args.OtherEntity))
            args.Cancelled = true;
    }

    // LuaM Start
    public bool ShouldPhase(EntityUid? source, EntityUid target)
    {
        return source != null &&
               (Transform(target).GridUid == source ||
                _phaseQuery.TryComp(target, out var other) && other.SourceGrid == source);
    }
    // LuaM End
}
