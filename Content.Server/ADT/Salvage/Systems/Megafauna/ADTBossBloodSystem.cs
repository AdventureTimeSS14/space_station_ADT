using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.ADT.Salvage.Components;
using Content.Shared.EntityEffects;
using Content.Shared.Humanoid;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;

namespace Content.Server.ADT.Salvage.Systems;

public sealed class ADTBossBloodSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ActionContainerSystem _actionContainer = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedEntityEffectsSystem _entityEffects = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTBossBloodComponent, UseInHandEvent>(OnUseInHand);
    }

    private void OnUseInHand(Entity<ADTBossBloodComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || ent.Comp.Outcomes.Count == 0)
            return;

        var user = args.User;
        if (!HasComp<HumanoidProfileComponent>(user))
            return;

        args.Handled = true;

        var outcome = _random.Pick(ent.Comp.Outcomes);
        LocId? message = outcome.Message;

        if (outcome.MindAction is { } action)
        {
            var granted = TryGrantMindAction(user, action);

            if (granted == null)
                message = null;
            else if (granted == false)
                message = outcome.KnownMessage;
        }

        if (message is { } text)
            _popup.PopupEntity(Loc.GetString(text), user, user, PopupType.LargeCaution);

        _audio.PlayPvs(ent.Comp.DrinkSound, user, AudioParams.Default.WithVolume(_random.NextFloat(-20f, -6f)));

        EntityManager.AddComponents(user, outcome.AddComponents, false);
        _entityEffects.ApplyEffects(user, outcome.Effects, user: user);

        QueueDel(ent);
    }

    private bool? TryGrantMindAction(EntityUid user, string action)
    {
        if (!_mind.TryGetMind(user, out var mindId, out _))
            return null;

        var container = EnsureComp<ActionsContainerComponent>(mindId);

        foreach (var contained in container.Container.ContainedEntities)
        {
            if (MetaData(contained).EntityPrototype?.ID == action)
                return false;
        }

        if (_actionContainer.AddAction(mindId, action, container) is not { } actionId)
            return null;

        _actions.GrantContainedAction(user, (mindId, container), actionId);
        return true;
    }
}
