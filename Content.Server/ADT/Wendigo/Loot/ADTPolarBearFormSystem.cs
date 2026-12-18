using Content.Server.Polymorph.Components;
using Content.Server.Polymorph.Systems;
using Content.Shared.ADT.Wendigo.Loot;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Polymorph;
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
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTPolarBearFormActionEvent>(OnPolarBearForm);
        SubscribeLocalEvent<ADTPolarBearFormDoAfterEvent>(OnPolarBearFormDoAfter);
        SubscribeLocalEvent<ADTPolarBearFormComponent, PolymorphedEvent>(OnBearPolymorphed);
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
            _polymorph.Revert((user, polymorphed));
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

        if (HasComp<PolymorphedEntityComponent>(user) || !_mind.TryGetMind(user, out _, out _))
            return;

        if (_polymorph.PolymorphEntity(user, args.Polymorph) is not { } shape)
            return;

        if (TryComp<ADTPolarBearFormComponent>(shape, out var bearComp))
            bearComp.ConvertGroup = args.ConvertGroup;

        TransferScaledDamage(user, shape, args.ConvertGroup);
    }

    private void OnBearPolymorphed(Entity<ADTPolarBearFormComponent> ent, ref PolymorphedEvent args)
    {
        if (!args.IsRevert)
            return;

        TransferScaledDamage(args.OldEntity, args.NewEntity, ent.Comp.ConvertGroup);
    }

    private void Invoke(EntityUid user, ADTPolarBearFormActionEvent args)
    {
        if (args.Emote is { } emote)
            _chat.TryEmoteWithChat(user, emote, ignoreActionBlocker: true);
    }

    private void TransferScaledDamage(EntityUid source, EntityUid target, ProtoId<DamageGroupPrototype> convertGroup)
    {
        if (!_thresholds.TryGetIncapThreshold(source, out var sourceThreshold) || sourceThreshold.Value <= FixedPoint2.Zero ||
            !_thresholds.TryGetIncapThreshold(target, out var targetThreshold) || targetThreshold.Value <= FixedPoint2.Zero)
            return;

        if (!_prototype.TryIndex(convertGroup, out var group))
            return;

        var sourceDamage = _damageable.GetTotalDamage(source);
        if (sourceDamage <= FixedPoint2.Zero)
        {
            _damageable.SetDamage(target, new DamageSpecifier());
            return;
        }

        var sourceMaxCenti = sourceThreshold.Value.Value;
        var targetMaxCenti = targetThreshold.Value.Value;
        var scaledCenti = (long) Math.Round((decimal) sourceDamage.Value * targetMaxCenti / sourceMaxCenti, MidpointRounding.AwayFromZero);
        var clamped = (int) Math.Clamp(scaledCenti, 0L, int.MaxValue);
        var scaled = FixedPoint2.FromHundredths(clamped);
        var damage = scaled > FixedPoint2.Zero
            ? new DamageSpecifier(group, scaled)
            : new DamageSpecifier();

        _damageable.SetDamage(target, damage);
    }
}
