using Content.Server.EUI;
using Content.Server.Ghost;
using Content.Shared.Administration.Systems;
using Content.Shared.ADT.Destructible;
using Content.Shared.ADT.VoidSpark;
using Content.Shared.Buckle;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.ADT.VoidSpark;

public sealed class ADTVoidSparkSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private const string BodyContainer = "adt-void-spark-body";
    private const string FallbackDamageType = "Blunt";
    private const float DeathDamageMargin = 1f;

    private readonly List<EntityUid> _pending = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTVoidSparkComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<ADTVoidSparkComponent, ADTVoidSparkUseDoAfterEvent>(OnUseDoAfter);
        SubscribeLocalEvent<ADTVoidSparkBearerComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<ADTVoidSparkBearerComponent, DestructionAttemptEvent>(OnDestructionAttempt);
        SubscribeLocalEvent<ADTVoidSparkBearerComponent, ADTBurnBodyAttemptEvent>(OnBurnBodyAttempt);
        SubscribeLocalEvent<ADTVoidSparkEmberComponent, DestructionEventArgs>(OnEmberDestroyed);
        SubscribeLocalEvent<ADTVoidSparkEmberComponent, ExaminedEvent>(OnEmberExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_pending.Count > 0)
        {
            foreach (var body in _pending)
            {
                if (!TerminatingOrDeleted(body) && TryComp<ADTVoidSparkBearerComponent>(body, out var bearer))
                    Ignite((body, bearer));
            }

            _pending.Clear();
        }

        var query = EntityQueryEnumerator<ADTVoidSparkEmberComponent>();
        while (query.MoveNext(out var uid, out var ember))
        {
            if (ember.Body != null && _timing.CurTime >= ember.RebirthAt)
                Rebirth((uid, ember));
        }
    }

    private void OnUseInHand(Entity<ADTVoidSparkComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!HasComp<MobStateComponent>(args.User))
            return;

        if (HasComp<ADTVoidSparkBearerComponent>(args.User))
        {
            _popup.PopupEntity(Loc.GetString("adt-void-spark-already-have"), args.User, args.User);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.UseDelay, new ADTVoidSparkUseDoAfterEvent(), ent, args.User, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });
    }

    private void OnUseDoAfter(Entity<ADTVoidSparkComponent> ent, ref ADTVoidSparkUseDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || HasComp<ADTVoidSparkBearerComponent>(args.User))
            return;

        args.Handled = true;

        EnsureComp<ADTVoidSparkBearerComponent>(args.User).Ember = ent.Comp.Ember;

        _audio.PlayPvs(ent.Comp.UseSound, args.User);
        _popup.PopupEntity(Loc.GetString("adt-void-spark-used"), args.User, args.User, PopupType.Medium);
        QueueDel(ent);
    }

    private void OnMobStateChanged(Entity<ADTVoidSparkBearerComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            QueueIgnite(ent);
    }

    private void OnDestructionAttempt(Entity<ADTVoidSparkBearerComponent> ent, ref DestructionAttemptEvent args)
    {
        args.Cancel();
        ent.Comp.GibPrevented = true;
        QueueIgnite(ent);
    }

    private void OnBurnBodyAttempt(Entity<ADTVoidSparkBearerComponent> ent, ref ADTBurnBodyAttemptEvent args)
    {
        args.Cancelled = true;
        ent.Comp.GibPrevented = true;
        QueueIgnite(ent);
    }

    private void QueueIgnite(Entity<ADTVoidSparkBearerComponent> ent)
    {
        if (ent.Comp.Ignited)
            return;

        ent.Comp.Ignited = true;
        _pending.Add(ent);
    }

    private void Ignite(Entity<ADTVoidSparkBearerComponent> ent)
    {
        var uid = Spawn(ent.Comp.Ember, _transform.GetMoverCoordinates(ent));

        if (!TryComp<ADTVoidSparkEmberComponent>(uid, out var ember))
        {
            QueueDel(uid);
            RemComp<ADTVoidSparkBearerComponent>(ent);
            return;
        }

        if (!_mobState.IsDead(ent))
            _mobState.ChangeMobState(ent, MobState.Dead);

        _buckle.TryUnbuckle(ent.Owner, null);
        _container.Insert(ent.Owner, _container.EnsureContainer<Container>(uid, BodyContainer), force: true);

        ember.Body = ent;
        ember.RebirthAt = _timing.CurTime + ember.RebirthDelay;

        _audio.PlayPvs(ember.IgniteSound, uid);
        _popup.PopupEntity(Loc.GetString("adt-void-spark-ignite-others", ("body", ent.Owner)), uid, PopupType.LargeCaution);

        if (TryComp<ActorComponent>(ent, out var actor))
            _popup.PopupCursor(Loc.GetString("adt-void-spark-ignite-self", ("time", (int) ember.RebirthDelay.TotalSeconds)), actor.PlayerSession, PopupType.Large);
    }

    private void Rebirth(Entity<ADTVoidSparkEmberComponent> ent)
    {
        if (!TryRelease(ent, out var body))
        {
            QueueDel(ent);
            return;
        }

        var damage = GetRebirthDamage(body, ent.Comp.HealthFraction);

        _rejuvenate.PerformRejuvenate(body);
        _damageable.SetDamage(body, damage);

        foreach (var (effect, duration) in ent.Comp.Effects)
        {
            _status.TryUpdateStatusEffectDuration(body, effect, duration);
        }

        var coordinates = Transform(ent).Coordinates;

        if (ent.Comp.RebirthEffect is { } visual)
            Spawn(visual, coordinates);

        _audio.PlayPvs(ent.Comp.RebirthSound, coordinates);
        _popup.PopupEntity(Loc.GetString("adt-void-spark-rebirth", ("body", body)), body, PopupType.LargeCaution);

        OfferReturn(body);
        QueueDel(ent);
    }

    private DamageSpecifier GetRebirthDamage(EntityUid body, float healthFraction)
    {
        return _threshold.TryGetIncapThreshold(body, out var incap)
            ? ScaleDamage(body, incap.Value * (1f - healthFraction))
            : new DamageSpecifier();
    }

    private DamageSpecifier ScaleDamage(EntityUid body, FixedPoint2 wanted)
    {
        var current = _damageable.GetAllDamage(body);
        var total = current.GetTotal();

        if (total <= FixedPoint2.Zero)
        {
            var damage = new DamageSpecifier();
            damage.DamageDict[FallbackDamageType] = wanted;
            return damage;
        }

        return current * (wanted.Float() / total.Float());
    }

    private void OfferReturn(EntityUid body)
    {
        if (_mind.TryGetMind(body, out _, out var mind)
            && mind.CurrentEntity != body
            && _player.TryGetSessionById(mind.UserId, out var session))
        {
            _eui.OpenEui(new ReturnToBodyEui(mind, _mind, _player), session);
        }
    }

    private void OnEmberDestroyed(Entity<ADTVoidSparkEmberComponent> ent, ref DestructionEventArgs args)
    {
        var gibPrevented = TryComp<ADTVoidSparkBearerComponent>(ent.Comp.Body, out var bearer) && bearer.GibPrevented;

        if (!TryRelease(ent, out var body))
            return;

        if (gibPrevented && _threshold.TryGetDeadThreshold(body, out var dead))
            _damageable.SetDamage(body, ScaleDamage(body, dead.Value + DeathDamageMargin));

        _popup.PopupEntity(Loc.GetString("adt-void-spark-broken", ("body", body)), body, PopupType.LargeCaution);
    }

    private void OnEmberExamined(Entity<ADTVoidSparkEmberComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Body is not { } body || TerminatingOrDeleted(body))
            return;

        var left = Math.Max(0, (int) Math.Ceiling((ent.Comp.RebirthAt - _timing.CurTime).TotalSeconds));
        args.PushMarkup(Loc.GetString("adt-void-spark-examine", ("body", body), ("time", left)));
    }

    private bool TryRelease(Entity<ADTVoidSparkEmberComponent> ent, out EntityUid body)
    {
        body = ent.Comp.Body ?? EntityUid.Invalid;
        ent.Comp.Body = null;

        if (TerminatingOrDeleted(body))
            return false;

        if (_container.TryGetContainer(ent, BodyContainer, out var container))
            _container.Remove(body, container, force: true, destination: Transform(ent).Coordinates);

        RemComp<ADTVoidSparkBearerComponent>(body);
        return true;
    }
}
