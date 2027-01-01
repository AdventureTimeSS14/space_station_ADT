using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.BossBar;
using Content.Shared.Damage.Systems;
using Robust.Server.Player;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.BossBar;

public sealed class ADTBossBarSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private MegafaunaSystem _megafauna = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly TimeSpan ViewerInterval = TimeSpan.FromSeconds(1);

    private TimeSpan _nextViewers;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTActiveBossBarComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<ADTActiveBossBarComponent, ComponentShutdown>(OnShutdown);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextViewers)
            return;

        _nextViewers = _timing.CurTime + ViewerInterval;

        var query = EntityQueryEnumerator<ADTActiveBossBarComponent, ADTBossBarComponent>();
        while (query.MoveNext(out var uid, out var active, out var bar))
        {
            RefreshViewers((uid, active, bar));
        }
    }

    public void Show(EntityUid uid)
    {
        if (!TryComp<ADTBossBarComponent>(uid, out var bar))
            return;

        var active = EnsureComp<ADTActiveBossBarComponent>(uid);
        active.Boss = GetNetEntity(uid);
        RefreshViewers((uid, active, bar));
    }

    public void Hide(EntityUid uid)
    {
        RemComp<ADTActiveBossBarComponent>(uid);
    }

    public void Mark(EntityUid uid, float bodyPosition, TimeSpan until)
    {
        if (!TryComp<ADTActiveBossBarComponent>(uid, out var active) || !TryComp<ADTBossBarComponent>(uid, out var bar))
            return;

        active.Marks[(int) MathF.Round(Math.Clamp(bodyPosition, 0f, 1f) * bar.Segments)] = until;
        Broadcast((uid, active));
    }

    private void OnDamageChanged(Entity<ADTActiveBossBarComponent> ent, ref DamageChangedEvent args)
    {
        Broadcast(ent);
    }

    private void OnShutdown(Entity<ADTActiveBossBarComponent> ent, ref ComponentShutdown args)
    {
        var ev = new ADTBossBarHideEvent(ent.Comp.Boss);

        foreach (var viewer in ent.Comp.Viewers)
        {
            Send(ev, viewer);
        }

        ent.Comp.Viewers.Clear();
    }

    private void RefreshViewers(Entity<ADTActiveBossBarComponent, ADTBossBarComponent> ent)
    {
        var (uid, active, bar) = ent;
        var position = _transform.GetMapCoordinates(uid);

        active.Viewers.RemoveWhere(viewer => viewer.Status != SessionStatus.InGame);

        foreach (var session in _player.Sessions)
        {
            if (session.Status != SessionStatus.InGame)
                continue;

            if (!CanSee(session, position, bar.Range))
            {
                if (active.Viewers.Remove(session))
                    Send(new ADTBossBarHideEvent(active.Boss), session);

                continue;
            }

            if (active.Viewers.Add(session))
                Send(CreateUpdate((uid, active)), session);
        }
    }

    private bool CanSee(ICommonSession session, MapCoordinates position, float range)
    {
        return session.AttachedEntity is { } viewer && _transform.GetMapCoordinates(viewer).InRange(position, range);
    }

    private void Broadcast(Entity<ADTActiveBossBarComponent> ent)
    {
        var ev = CreateUpdate(ent);

        foreach (var viewer in ent.Comp.Viewers)
        {
            Send(ev, viewer);
        }
    }

    private void Send(EntityEventArgs ev, ICommonSession session)
    {
        if (session.Status == SessionStatus.InGame)
            RaiseNetworkEvent(ev, session);
    }

    private ADTBossBarUpdateEvent CreateUpdate(Entity<ADTActiveBossBarComponent> ent)
    {
        var max = _megafauna.GetMaxHealth(ent);
        var health = max > 0f ? Math.Clamp(_megafauna.GetHealth(ent) / max, 0f, 1f) : 0f;

        return new ADTBossBarUpdateEvent(ent.Comp.Boss, Prototype(ent)?.ID ?? string.Empty, health, new Dictionary<int, TimeSpan>(ent.Comp.Marks));
    }
}
