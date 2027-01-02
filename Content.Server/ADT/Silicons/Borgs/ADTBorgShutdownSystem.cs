using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Stunnable;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed partial class ADTBorgShutdownSystem : EntitySystem
{
    [Dependency] private SharedBorgSystem _borg = default!;
    [Dependency] private SharedHandheldLightSystem _handheldLight = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTBorgShutdownComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTBorgShutdownComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<ADTBorgFrozenComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ADTBorgFrozenComponent, ComponentRemove>(OnRemove);
    }

    public bool TryShutdown(EntityUid uid, TimeSpan duration)
    {
        if (!HasComp<BorgChassisComponent>(uid))
            return false;

        var comp = EnsureComp<ADTBorgShutdownComponent>(uid);
        var end = _timing.CurTime + duration;

        if (comp.EndTime < end)
        {
            comp.EndTime = end;
            Dirty(uid, comp);
        }

        return true;
    }

    private void OnStartup(EntityUid uid, Component component, ComponentStartup args)
    {
        if (TryComp<BorgChassisComponent>(uid, out var chassis))
            _borg.SetActive((uid, chassis), false);

        if (TryComp<HandheldLightComponent>(uid, out var light) && light.Activated)
            _handheldLight.TurnOff((uid, light), false);

        if (component is ADTBorgFrozenComponent)
        {
            _pulling.StopAllPulls(uid, stopPullable: false);
            EnsureComp<StunnedComponent>(uid);
        }
    }

    private void OnRemove(EntityUid uid, Component component, ComponentRemove args)
    {
        if (TerminatingOrDeleted(uid))
            return;

        if (component is ADTBorgFrozenComponent)
            _stun.TryUnstun(uid);

        if (TryComp<BorgChassisComponent>(uid, out var chassis))
            _borg.TryActivate((uid, chassis));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTBorgShutdownComponent>();

        while (query.MoveNext(out var uid, out var comp))
        {
            if (now < comp.EndTime)
                continue;

            RemCompDeferred<ADTBorgShutdownComponent>(uid);
        }
    }
}
