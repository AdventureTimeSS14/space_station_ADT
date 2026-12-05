using Content.Server.Inventory;
using Content.Shared.ADT.Silicons.Borgs;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Actions;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server.Silicons.Borgs;

/// <summary>
/// Server-side logic for borg type switching. Handles more heavyweight and server-specific switching logic.
/// </summary>
public sealed partial class BorgSwitchableTypeSystem : SharedBorgSwitchableTypeSystem
{
    [Dependency] private BorgSystem _borgSystem = default!;
    [Dependency] private ServerInventorySystem _inventorySystem = default!;
    // ADT-Tweak start
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedActionsSystem _actionsSystem = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    // ADT-Tweak end

    protected override void SelectBorgModule(Entity<BorgSwitchableTypeComponent> ent, ProtoId<BorgTypePrototype> borgType)
    {
        var prototype = ProtoMan.Index(borgType);

        // Assign radio channels
        string[] radioChannels = [.. ent.Comp.InherentRadioChannels, .. prototype.RadioChannels];
        SetRadioChannels(ent, radioChannels); // ADT-Tweak-AiRemoteControl

        // Borg transponder for the robotics console
        if (TryComp(ent, out BorgTransponderComponent? transponder))
        {
            _borgSystem.SetTransponderSprite(
                (ent.Owner, transponder),
                new SpriteSpecifier.Rsi(prototype.SpriteRsi ?? BorgChassisBaseVisuals.Rsi, prototype.SpriteBodyState)); // ADT-Tweak

            _borgSystem.SetTransponderName(
                (ent.Owner, transponder),
                Loc.GetString($"borg-type-{borgType}-transponder"));
        }

        // Configure modules
        if (TryComp(ent, out BorgChassisComponent? chassis))
        {
            var chassisEnt = (ent.Owner, chassis);
            _borgSystem.SetMaxModules(
                chassisEnt,
                prototype.ExtraModuleCount + prototype.DefaultModules.Length);

            _borgSystem.SetModuleWhitelist(chassisEnt, prototype.ModuleWhitelist);

            foreach (var module in prototype.DefaultModules)
            {
                var moduleEntity = Spawn(module);
                var borgModule = Comp<BorgModuleComponent>(moduleEntity);

                // ADT-Tweak start
                var isDefault = !HasComp<ADTBorgStorageModuleComponent>(moduleEntity);
                _borgSystem.SetBorgModuleDefault((moduleEntity, borgModule), isDefault);
                // ADT-Tweak end

                _borgSystem.InsertModule(chassisEnt, moduleEntity);
            }
        }

        // Configure special components
        if (ProtoMan.Resolve(ent.Comp.SelectedBorgType, out var previousPrototype))
        {
            if (previousPrototype.AddComponents is { } removeComponents)
                EntityManager.RemoveComponents(ent, removeComponents);
        }

        if (prototype.AddComponents is { } addComponents)
        {
            EntityManager.AddComponents(ent, addComponents);
        }

        // Configure inventory template (used for hat spacing)
        if (TryComp(ent, out InventoryComponent? inventory))
        {
            _inventorySystem.SetTemplateId((ent.Owner, inventory), prototype.InventoryTemplateId);
        }

        base.SelectBorgModule(ent, borgType);
    }

    // ADT-Tweak-AiRemoteControl start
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
    // ADT-Tweak end
}
