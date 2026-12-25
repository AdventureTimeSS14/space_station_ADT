using Content.Server.Polymorph.Components;
using Content.Server.Polymorph.Systems;
using Content.Shared.Administration.Systems;
using Content.Shared.ADT.Salvage;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Salvage.Systems;

public sealed class ADTShapeshiftSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTShapeshiftComponent, ADTShapeshiftActionEvent>(OnShapeshift);
        SubscribeLocalEvent<ADTShapeshiftComponent, ADTShapeshiftDoAfterEvent>(OnShapeshiftDoAfter);
    }

    private void OnShapeshift(Entity<ADTShapeshiftComponent> ent, ref ADTShapeshiftActionEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;

        if (TryComp<PolymorphedEntityComponent>(user, out var polymorphed))
        {
            if (polymorphed.Configuration.Entity != _prototype.Index(ent.Comp.Polymorph).Configuration.Entity)
            {
                _popup.PopupEntity(Loc.GetString("adt-shapeshift-wrong-form"), user, user);
                return;
            }

            args.Handled = true;
            Invoke(ent, user);

            var attempt = new ADTShapeshiftRevertAttemptEvent();
            RaiseLocalEvent(user, ref attempt);

            if (attempt.Cancelled)
                return;

            Revert((user, polymorphed), ent.Comp.ConvertGroup);
            return;
        }

        args.Handled = true;
        Invoke(ent, user);

        _popup.PopupEntity(Loc.GetString("adt-shapeshift-begin-others", ("user", user)), user, Filter.PvsExcept(user), true, PopupType.MediumCaution);
        _popup.PopupEntity(Loc.GetString("adt-shapeshift-begin-self"), user, user, PopupType.MediumCaution);

        var doAfter = new DoAfterArgs(EntityManager,
            user,
            ent.Comp.Delay,
            new ADTShapeshiftDoAfterEvent(),
            ent)
        {
            BreakOnMove = true,
            NeedHand = false,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnShapeshiftDoAfter(Entity<ADTShapeshiftComponent> ent, ref ADTShapeshiftDoAfterEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var user = args.User;

        if (args.Cancelled)
        {
            _popup.PopupEntity(Loc.GetString("adt-shapeshift-fail"), user, user, PopupType.MediumCaution);
            return;
        }

        if (HasComp<PolymorphedEntityComponent>(user))
            return;

        var fraction = GetDamageFraction(user);

        if (_polymorph.PolymorphEntity(user, ent.Comp.Polymorph) is not { } shape)
            return;

        ApplyDamageFraction(shape, fraction, ent.Comp.ConvertGroup);
    }

    private void Revert(Entity<PolymorphedEntityComponent> shape, ProtoId<DamageGroupPrototype> convertGroup)
    {
        var fraction = GetDamageFraction(shape);

        if (_polymorph.Revert(shape.AsNullable()) is not { } caster)
            return;

        _rejuvenate.PerformRejuvenate(caster);
        ApplyDamageFraction(caster, fraction, convertGroup);
    }

    private void Invoke(Entity<ADTShapeshiftComponent> ent, EntityUid user)
    {
        if (ent.Comp.Emote is { } emote)
            _chat.TryEmoteWithChat(user, emote, ignoreActionBlocker: true);
    }

    private float GetDamageFraction(EntityUid uid)
    {
        if (!_thresholds.TryGetIncapThreshold(uid, out var max) || max.Value <= FixedPoint2.Zero)
            return 0f;

        return (float) (_damageable.GetTotalDamage(uid) / max.Value);
    }

    private void ApplyDamageFraction(EntityUid uid, float fraction, ProtoId<DamageGroupPrototype> convertGroup)
    {
        if (fraction <= 0f)
            return;

        if (!_thresholds.TryGetIncapThreshold(uid, out var max))
            return;

        if (!_prototype.TryIndex(convertGroup, out var group))
            return;

        var damage = new DamageSpecifier(group, max.Value * fraction);
        _damageable.TryChangeDamage(uid, damage, true, false);
    }
}
