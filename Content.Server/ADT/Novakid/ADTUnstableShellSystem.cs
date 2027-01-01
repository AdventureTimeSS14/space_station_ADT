using Content.Shared.ADT.Surgery.Events;
using Content.Shared.Body;
using Content.Shared.Damage.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Novakid;

public sealed class ADTUnstableShellSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTUnstableShellComponent, SurgeryStepFinishedEvent>(OnStepFinished);
        SubscribeLocalEvent<ADTUnstableShellComponent, SurgeryClosedEvent>(OnClosed);
        SubscribeLocalEvent<ADTUnstableShellComponent, OrganRemovedFromEvent>(OnOrganRemoved);
        SubscribeLocalEvent<ADTUnstableShellComponent, RejuvenateEvent>(OnRejuvenate);
    }

    private void OnStepFinished(Entity<ADTUnstableShellComponent> ent, ref SurgeryStepFinishedEvent args)
    {
        if (args.Closing)
            return;

        if (ent.Comp.Leaking)
        {
            StartBurst(ent, args.Surgeon);
            return;
        }

        ent.Comp.Leaking = true;
        _audio.PlayPvs(ent.Comp.LeakSound, ent);
        _popup.PopupEntity(Loc.GetString(ent.Comp.LeakPopup, ("target", ent.Owner)), ent, PopupType.LargeCaution);
    }

    private void OnClosed(Entity<ADTUnstableShellComponent> ent, ref SurgeryClosedEvent args)
    {
        if (!ent.Comp.Leaking || ent.Comp.BurstAt != null)
            return;

        ent.Comp.Leaking = false;
        _popup.PopupEntity(Loc.GetString(ent.Comp.SealedPopup, ("target", ent.Owner)), ent, PopupType.Medium);
    }

    private void OnOrganRemoved(Entity<ADTUnstableShellComponent> ent, ref OrganRemovedFromEvent args)
    {
        if (LifeStage(ent) != EntityLifeStage.MapInitialized || EntityManager.IsQueuedForDeletion(ent))
            return;

        StartBurst(ent, null);
    }

    private void OnRejuvenate(Entity<ADTUnstableShellComponent> ent, ref RejuvenateEvent args)
    {
        ent.Comp.Leaking = false;
        ent.Comp.BurstAt = null;
    }

    private void StartBurst(Entity<ADTUnstableShellComponent> ent, EntityUid? cause)
    {
        if (ent.Comp.BurstAt != null)
            return;

        ent.Comp.Leaking = true;
        ent.Comp.BurstAt = _timing.CurTime + ent.Comp.BurstDelay;
        ent.Comp.Cause = cause;

        _audio.PlayPvs(ent.Comp.LeakSound, ent);
        _popup.PopupEntity(Loc.GetString(ent.Comp.BurstPopup, ("target", ent.Owner)), ent, PopupType.LargeCaution);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ADTUnstableShellComponent>();
        while (query.MoveNext(out var uid, out var shell))
        {
            if (shell.BurstAt is not { } burstAt || now < burstAt)
                continue;

            shell.Leaking = false;
            shell.BurstAt = null;
            _damageable.TryChangeDamage(uid, shell.BurstDamage, ignoreResistances: true, origin: shell.Cause);
        }
    }
}
