using Content.Shared.ADT.Silicons.Borgs;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.ADT.TTS;
using Content.Shared.Actions;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Containers;
using Robust.Shared.Utility;

namespace Content.Server.Silicons.Borgs;

public sealed partial class BorgSwitchableTypeSystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedActionsSystem _actionsSystem = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private InteractionPopupSystem _interactionPopup = default!;

    private void SetRadioChannels(Entity<BorgSwitchableTypeComponent> ent, string[] channels)
    {
        var controller = CompOrNull<AiRemoteControllerComponent>(ent);

        if (controller?.AiHolder is { } ai)
        {
            if (TryComp(ai, out IntrinsicRadioTransmitterComponent? aiTransmitter)
                && TryComp(ent, out IntrinsicRadioTransmitterComponent? transmitter))
            {
                controller.PreviouslyTransmitterChannels = [.. channels];
                transmitter.Channels = [.. aiTransmitter.Channels];
            }

            if (TryComp(ai, out ActiveRadioComponent? aiRadio)
                && TryComp(ent, out ActiveRadioComponent? activeRadio))
            {
                controller.PreviouslyActiveRadioChannels = [.. channels];
                activeRadio.Channels = [.. aiRadio.Channels];
            }

            return;
        }

        if (TryComp(ent, out IntrinsicRadioTransmitterComponent? ownTransmitter))
            ownTransmitter.Channels = [.. channels];

        if (TryComp(ent, out ActiveRadioComponent? ownRadio))
            ownRadio.Channels = [.. channels];
    }

    public bool TryResetBorgType(Entity<BorgSwitchableTypeComponent> ent, EntityUid? user = null)
    {
        if (ent.Comp.SelectedBorgType is not { } selected || !ProtoMan.Resolve(selected, out var previousPrototype))
            return false;

        if (TryComp(ent, out BorgChassisComponent? chassis))
        {
            var chassisEnt = (ent.Owner, chassis);
            _container.EmptyContainer(chassis.ModuleContainer);
            _borgSystem.SetMaxModules(chassisEnt, 0);
            _borgSystem.SetModuleWhitelist(chassisEnt, null);
        }

        if (previousPrototype.AddComponents is { } removeComponents)
            EntityManager.RemoveComponents(ent, removeComponents);

        ResetEntityAppearance(ent);

        SetRadioChannels(ent, [.. ent.Comp.InherentRadioChannels]);

        if (TryComp(ent, out BorgTransponderComponent? transponder))
        {
            _borgSystem.SetTransponderSprite(
                (ent.Owner, transponder),
                new SpriteSpecifier.Rsi(BorgChassisBaseVisuals.Rsi, BorgChassisBaseVisuals.BodyState));

            _borgSystem.SetTransponderName((ent.Owner, transponder), BorgChassisBaseVisuals.TransponderName);
        }

        if (TryComp(ent, out InventoryComponent? inventory))
            _inventorySystem.SetTemplateId((ent.Owner, inventory), BorgChassisBaseVisuals.InventoryTemplate);

        if (TryComp(ent, out BorgSwitchableSubtypeComponent? subtypeComp))
        {
            subtypeComp.BorgSubtype = null;
            Dirty(ent, subtypeComp);
        }

        ent.Comp.SelectedBorgType = null;
        _actionsSystem.AddAction(ent, ref ent.Comp.SelectTypeAction, ActionId);
        Dirty(ent);

        _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-reset-module"), ent.Owner, user ?? ent.Owner);

        return true;
    }

    private void ResetEntityAppearance(Entity<BorgSwitchableTypeComponent> ent)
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
}
