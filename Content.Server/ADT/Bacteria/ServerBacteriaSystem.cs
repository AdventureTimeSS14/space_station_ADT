using Content.Server.Chat.Systems;
using Content.Shared.ADT.Bacteria;
using Content.Shared.Cuffs;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.Audio.Systems;

namespace Content.Server.ADT.Bacteria;

public sealed class ServerBacteriaSystem : SharedBacteriaSystem
{
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedCuffableSystem _cuffable = default!;
    [Dependency] private readonly SharedStaminaSystem _stamina = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BacteriaComponent, BacteriaStunActionEvent>(OnStunAction);
    }

    protected override void OnTransformToggled(Entity<BacteriaComponent> ent)
    {
        base.OnTransformToggled(ent);

        if (ent.Comp.Transformed)
        {
            if (TryComp<CuffableComponent>(ent.Owner, out var cuffable) && _cuffable.TryGetLastCuff((ent.Owner, cuffable), out var cuff))
                _cuffable.Uncuff(ent.Owner, ent.Owner, cuff.Value, cuffable);

            foreach (var actionProto in ent.Comp.MonsterActions)
            {
                EntityUid? actEnt = null;
                Actions.AddAction(ent.Owner, ref actEnt, actionProto);
                if (actEnt.HasValue)
                    ent.Comp.StoredMonsterActions.Add(actEnt.Value);
            }

            Dirty(ent);

            if (TryComp<MovementSpeedModifierComponent>(ent.Owner, out var speed))
            {
                _movementSpeed.ChangeBaseSpeed(ent.Owner, ent.Comp.MonsterWalkSpeed, ent.Comp.MonsterSprintSpeed, speed.BaseAcceleration, speed);
            }

            if (!_chat.TryEmoteWithChat(ent.Owner, ent.Comp.TransformEmote.Id, forceEmote: true) && ent.Comp.TransformSound != null)
                _audio.PlayPvs(ent.Comp.TransformSound, ent.Owner);
        }
        else
        {
            foreach (var action in ent.Comp.StoredMonsterActions)
            {
                Actions.RemoveAction(ent.Owner, action);
            }

            ent.Comp.StoredMonsterActions.Clear();
            Dirty(ent);

            if (TryComp<MovementSpeedModifierComponent>(ent.Owner, out var speed))
            {
                _movementSpeed.ChangeBaseSpeed(ent.Owner, ent.Comp.AssistantWalkSpeed, ent.Comp.AssistantSprintSpeed, speed.BaseAcceleration, speed);
            }
        }
    }

    private void OnStunAction(Entity<BacteriaComponent> ent, ref BacteriaStunActionEvent args)
    {
        if (args.Handled || args.Target == ent.Owner || !HasComp<MobStateComponent>(args.Target))
            return;

        _stun.TryUpdateParalyzeDuration(args.Target, args.StunDuration);
        _stamina.TakeStaminaDamage(args.Target, args.StaminaDamage, source: ent.Owner);

        if (args.Sound != null)
            _audio.PlayPvs(args.Sound, args.Target);

        args.Handled = true;
    }
}
