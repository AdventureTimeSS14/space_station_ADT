//

using Content.Server.GameTicking.Rules;
using Content.Server.Heretic.EntitySystems;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Actions.Components;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Heretic;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.Heretic.Abilities;

public sealed partial class HereticAbilitySystem
{
    protected override void SubscribeLock()
    {
        base.SubscribeLock();
        SubscribeLocalEvent<EventHereticShapeshift>(OnShapeshift);

        SubscribeLocalEvent<ShapeshiftActionComponent, HereticShapeshiftMessage>(OnShapeshiftMessage);
    }

    private void OnShapeshiftMessage(Entity<ShapeshiftActionComponent> ent, ref HereticShapeshiftMessage args)
    {
        var key = args.UiKey;
        var user = args.Actor;

        if (!TryComp(user, out ActorComponent? actor))
            return;

        var session = actor.PlayerSession;

        _ui.CloseUi(ent.Owner, key);

        if (!Heretic.IsHereticOrGhoul(user) || !ent.Comp.Polymorphs.Contains(args.ProtoId))
            return;

        if (!TryComp(ent, out ActionComponent? action) ||
            action.AttachedEntity != user ||
            _actions.IsCooldownActive(action))
            return;

        // We have to do this shit because otherwise actor isn't removed from client ui actors list and ui remains
        // opened after polymorph
        _pvs.AddSessionOverride(user, session);

        var polymorphed = _poly.PolymorphEntity(user, args.ProtoId);

        _actions.StartUseDelay((ent, action));

        if (polymorphed == null)
            return;

        // This shouldn't break because ghoul comp should be copied on polymorph (it copies max health),
        // change this behavior if this ability is ever given to heretic
        if (TryComp(user, out DamageableComponent? userDamage) &&
            TryComp(polymorphed.Value, out DamageableComponent? polymorphedDamage))
            _dmg.SetDamage((polymorphed.Value, polymorphedDamage), userDamage.Damage);

        _npcFaction.AddFaction(polymorphed.Value, HereticSystem.HereticFactionId);

        if (TryComp(polymorphed, out GhoulComponent? ghoul))
            ghoul.ExamineMessage = null;

        var speech = Loc.GetString(ent.Comp.Speech);

        // Spawning a timer because otherwise speech wouldn't trigger (same issue as wizard polymorphs)
        Timer.Spawn(200,
            () =>
            {
                if (!Timing.InSimulation)
                    return;

                _pvs.RemoveSessionOverride(user, session);

                if (TerminatingOrDeleted(polymorphed.Value))
                    return;

                _chat.TrySendInGameICMessage(polymorphed.Value, speech, InGameICChatType.Speak, false);
            });
    }

    private void OnShapeshift(EventHereticShapeshift args)
    {
        if (!HasComp<ShapeshiftActionComponent>(args.Action))
            return;

        if (!Heretic.IsHereticOrGhoul(args.Performer))
            return;

        _ui.TryOpenUi(args.Action.Owner, HereticShapeshiftUiKey.Key, args.Performer);
    }
}
