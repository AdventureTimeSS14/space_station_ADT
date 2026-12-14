using Content.Server.Polymorph.Components;
using Content.Server.Polymorph.Systems;
using Content.Shared.Administration.Systems;
using Content.Shared.ADT.Wendigo.Loot;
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

namespace Content.Server.ADT.Wendigo.Loot;

public sealed partial class ADTPolarBearFormSystem : EntitySystem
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

        SubscribeLocalEvent<ADTPolarBearFormActionEvent>(OnPolarBearForm);
        SubscribeLocalEvent<ADTPolarBearFormDoAfterEvent>(OnPolarBearFormDoAfter);
    }

    private void OnPolarBearForm(ADTPolarBearFormActionEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;

        if (TryComp<PolymorphedEntityComponent>(user, out var polymorphed))
        {
            if (!HasComp<ADTPolarBearFormComponent>(user))
            {
                _popup.PopupEntity(Loc.GetString(args.WrongFormPopup), user, user);
                return;
            }

            args.Handled = true;
            Invoke(user, args);
            Unshapeshift((user, polymorphed), args.ConvertGroup);
            return;
        }

        args.Handled = true;
        Invoke(user, args);

        _popup.PopupEntity(
            Loc.GetString(args.BeginOthersPopup, ("user", user)),
            user,
            Filter.PvsExcept(user),
            true,
            PopupType.MediumCaution);
        _popup.PopupEntity(Loc.GetString(args.BeginSelfPopup), user, user, PopupType.MediumCaution);

        var doAfter = new DoAfterArgs(
            EntityManager,
            user,
            args.Delay,
            new ADTPolarBearFormDoAfterEvent(args.Polymorph, args.ConvertGroup, args.FailPopup),
            user)
        {
            BreakOnMove = true,
            NeedHand = false,
            Broadcast = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnPolarBearFormDoAfter(ADTPolarBearFormDoAfterEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var user = args.User;

        if (args.Cancelled)
        {
            _popup.PopupEntity(Loc.GetString(args.FailPopup), user, user, PopupType.MediumCaution);
            return;
        }

        if (HasComp<PolymorphedEntityComponent>(user))
            return;

        var fraction = GetDamageFraction(user);

        if (_polymorph.PolymorphEntity(user, args.Polymorph) is not { } shape)
            return;

        ApplyDamageFraction(shape, fraction, args.ConvertGroup);
    }

    private void Unshapeshift(Entity<PolymorphedEntityComponent> shape, ProtoId<DamageGroupPrototype> convertGroup)
    {
        var fraction = GetDamageFraction(shape);

        if (_polymorph.Revert(shape.AsNullable()) is not { } caster)
            return;

        _rejuvenate.PerformRejuvenate(caster);
        ApplyDamageFraction(caster, fraction, convertGroup);
    }

    private void Invoke(EntityUid user, ADTPolarBearFormActionEvent args)
    {
        if (args.Emote is { } emote)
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
