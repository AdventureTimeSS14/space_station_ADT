using Content.Shared.Actions;
using Content.Shared.ADT.Silicons.Borgs;
using Content.Shared.ADT.TTS;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Shared.Silicons.Borgs;

/// <summary>
/// Implements borg type switching.
/// </summary>
/// <seealso cref="BorgSwitchableTypeComponent"/>
public abstract partial class SharedBorgSwitchableTypeSystem : EntitySystem
{
    // ADT-Tweak: resetting is implemented server-side by BorgSwitchableTypeSystem.TryResetBorgType
    [Dependency] private SharedActionsSystem _actionsSystem = default!;
    [Dependency] private SharedUserInterfaceSystem _userInterface = default!;
    [Dependency] private InteractionPopupSystem _interactionPopup = default!;

    public static readonly EntProtoId ActionId = "ActionSelectBorgType";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BorgSwitchableTypeComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<BorgSwitchableTypeComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BorgSwitchableTypeComponent, BorgToggleSelectTypeEvent>(OnSelectBorgTypeAction);

        Subs.BuiEvents<BorgSwitchableTypeComponent>(BorgSwitchableTypeUiKey.SelectBorgType,
            sub =>
            {
                sub.Event<BorgSelectTypeMessage>(SelectTypeMessageHandler);
            });
    }

    //
    // UI-adjacent code
    //

    private void OnMapInit(Entity<BorgSwitchableTypeComponent> ent, ref MapInitEvent args)
    {
        _actionsSystem.AddAction(ent, ref ent.Comp.SelectTypeAction, ActionId);
        Dirty(ent);

        if (ent.Comp.SelectedBorgType != null)
        {
            SelectBorgModule(ent, ent.Comp.SelectedBorgType.Value);
        }
    }

    private void OnShutdown(Entity<BorgSwitchableTypeComponent> ent, ref ComponentShutdown args)
    {
        _actionsSystem.RemoveAction(ent.Owner, ent.Comp.SelectTypeAction);
    }

    private void OnSelectBorgTypeAction(Entity<BorgSwitchableTypeComponent> ent, ref BorgToggleSelectTypeEvent args)
    {
        if (args.Handled || !TryComp<ActorComponent>(ent, out var actor))
            return;

        args.Handled = true;

        _userInterface.TryToggleUi((ent.Owner, null), BorgSwitchableTypeUiKey.SelectBorgType, actor.PlayerSession);
    }

    private void SelectTypeMessageHandler(Entity<BorgSwitchableTypeComponent> ent, ref BorgSelectTypeMessage args)
    {
        if (ent.Comp.SelectedBorgType != null)
            return;

        if (!ProtoMan.HasIndex(args.Prototype))
            return;

        SelectBorgModule(ent, args.Prototype);
    }

    //
    // Implementation
    //

    // ADT-Tweak start
    public ProtoId<BorgTypePrototype>? GetSelectedBorgType(Entity<BorgSwitchableTypeComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return null;

        return entity.Comp.SelectedBorgType;
    }
    // ADT-Tweak end

    protected virtual void SelectBorgModule(
        Entity<BorgSwitchableTypeComponent> ent,
        ProtoId<BorgTypePrototype> borgType)
    {
        ent.Comp.SelectedBorgType = borgType;

        _actionsSystem.RemoveAction(ent.Owner, ent.Comp.SelectTypeAction);
        ent.Comp.SelectTypeAction = null;
        Dirty(ent);

        _userInterface.CloseUi((ent.Owner, null), BorgSwitchableTypeUiKey.SelectBorgType);

        UpdateEntityAppearance(ent);

        // ADT-Tweak start
        var ev = new AfterBorgTypeSelectEvent();
        RaiseLocalEvent(ent, ref ev);
        // ADT-Tweak end
    }

    protected void UpdateEntityAppearance(Entity<BorgSwitchableTypeComponent> entity)
    {
        if (!ProtoMan.Resolve(entity.Comp.SelectedBorgType, out var proto))
            return;

        UpdateEntityAppearance(entity, proto);
    }

    protected virtual void UpdateEntityAppearance(
        Entity<BorgSwitchableTypeComponent> entity,
        BorgTypePrototype prototype)
    {
        if (TryComp(entity, out InteractionPopupComponent? popup))
        {
            _interactionPopup.SetInteractSuccessString((entity.Owner, popup), prototype.PetSuccessString);
            _interactionPopup.SetInteractFailureString((entity.Owner, popup), prototype.PetFailureString);
        }

        if (TryComp(entity, out FootstepModifierComponent? footstepModifier))
        {
            footstepModifier.FootstepSoundCollection = prototype.FootstepCollection;
        }

        // ADT-Tweak-Start
        if (prototype.VoicePrototypeId is { } voice && TryComp(entity, out TTSComponent? tts))
        {
            tts.VoicePrototypeId = voice;
        }
        // ADT-Tweak-End

        if (prototype.SpriteBodyMovementState is { } movementState)
        {
            var spriteMovement = EnsureComp<SpriteMovementComponent>(entity);
            spriteMovement.NoMovementLayers.Clear();
            spriteMovement.NoMovementLayers["movement"] = new PrototypeLayerData
            {
                State = prototype.SpriteBodyState,
            };
            spriteMovement.MovementLayers.Clear();
            spriteMovement.MovementLayers["movement"] = new PrototypeLayerData
            {
                State = movementState,
            };
        }
        else
        {
            RemComp<SpriteMovementComponent>(entity);
        }
    }

    // ADT-Tweak start
    protected virtual void ResetEntityAppearance(Entity<BorgSwitchableTypeComponent> ent)
    {
        RemComp<SpriteMovementComponent>(ent);

        if (MetaData(ent).EntityPrototype is not { } proto)
            return;

        if (TryComp(ent, out InteractionPopupComponent? popup)
            && proto.Components.TryGetValue("InteractionPopup", out var popupReg)
            && popupReg.Component is InteractionPopupComponent popupBase)
        {
            if (popupBase.InteractSuccessString is { } successString)
                _interactionPopup.SetInteractSuccessString((ent.Owner, popup), successString);

            if (popupBase.InteractFailureString is { } failureString)
                _interactionPopup.SetInteractFailureString((ent.Owner, popup), failureString);
        }

        if (TryComp(ent, out FootstepModifierComponent? footstep)
            && proto.Components.TryGetValue("FootstepModifier", out var footstepReg)
            && footstepReg.Component is FootstepModifierComponent footstepBase)
        {
            footstep.FootstepSoundCollection = footstepBase.FootstepSoundCollection;
            Dirty(ent, footstep);
        }

        if (TryComp(ent, out TTSComponent? tts)
            && proto.Components.TryGetValue("TTS", out var ttsReg)
            && ttsReg.Component is TTSComponent ttsBase)
        {
            tts.VoicePrototypeId = ttsBase.VoicePrototypeId;
            Dirty(ent, tts);
        }
    }
    // ADT-Tweak end
}
