using System.Threading;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Resomi.Abilities;
using Content.Shared.ADT.Wizard.TimeStop;
using Content.Shared.Doors.Components;
using Content.Shared.Placeable;
using Robust.Client.Physics;
using Robust.Client.Player;
using Robust.Client.Replays.Playback;
using Robust.Shared.Configuration;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;

namespace Content.Client.ADT.Physics;

public sealed partial class ContactCullingSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IReplayPlaybackManager _replay = default!;
    [Dependency] private SharedBroadphaseSystem _broadphase = default!;
    [Dependency] private EntityQuery<FixturesComponent> _fixturesQuery = default!;
    [Dependency] private EntityQuery<TurnstileComponent> _turnstileQuery = default!;
    [Dependency] private EntityQuery<AgillitySkillComponent> _agilityQuery = default!;
    [Dependency] private EntityQuery<ItemPlacerComponent> _placerQuery = default!;
    [Dependency] private EntityQuery<FreezeContactsComponent> _freezeQuery = default!;

    private bool _enabled;
    private bool _initialized;
    private long _culled;

    public bool Enabled => _enabled;

    public long Culled => Interlocked.Read(ref _culled);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PhysicsComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<PredictedPhysicsComponent, ComponentStartup>(OnPredictedStartup);
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnLocalPlayerAttached);
        Subs.CVar(_cfg, ADTCCVars.ContactCulling, OnEnabledChanged, true);
        _initialized = true;
    }

    private void OnEnabledChanged(bool value)
    {
        if (_enabled == value)
            return;

        _enabled = value;
        if (_initialized && !value)
            RefilterAll();
    }

    private void OnPreventCollide(Entity<PhysicsComponent> ent, ref PreventCollideEvent args)
    {
        if (args.Cancelled || !ShouldCull(args.OurEntity, args.OurBody, args.OtherEntity, args.OtherBody))
            return;

        args.Cancelled = true;
        Interlocked.Increment(ref _culled);
    }

    public bool ShouldCull(EntityUid our, PhysicsComponent ourBody, EntityUid other, PhysicsComponent otherBody)
    {
        if (!_enabled || _replay.Replay != null)
            return false;

        if (ourBody.Predict || otherBody.Predict)
            return false;

        var local = _player.LocalEntity;
        if (our == local || other == local)
            return false;

        if (IsClientSide(our) || IsClientSide(other))
            return false;

        return !IsContactVisualConsumer(our) && !IsContactVisualConsumer(other);
    }

    private bool IsContactVisualConsumer(EntityUid uid)
    {
        return _turnstileQuery.HasComp(uid)
               || _agilityQuery.HasComp(uid)
               || _placerQuery.HasComp(uid)
               || _freezeQuery.HasComp(uid);
    }

    private void OnPredictedStartup(Entity<PredictedPhysicsComponent> ent, ref ComponentStartup args)
    {
        Refilter(ent.Owner);
    }

    private void OnLocalPlayerAttached(LocalPlayerAttachedEvent args)
    {
        Refilter(args.Entity);
    }

    private void Refilter(EntityUid uid)
    {
        if (!_fixturesQuery.TryComp(uid, out var fixtures))
            return;

        var xform = Transform(uid);
        foreach (var fixture in fixtures.Fixtures.Values)
        {
            _broadphase.Refilter(uid, fixture, xform);
        }
    }

    private void RefilterAll()
    {
        var query = EntityQueryEnumerator<FixturesComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var fixtures, out var xform))
        {
            foreach (var fixture in fixtures.Fixtures.Values)
            {
                _broadphase.Refilter(uid, fixture, xform);
            }
        }
    }
}
