using Content.Shared._Goobstation.Wizard.UserInterface;
using Content.Shared.Access.Components;
using Content.Shared.Actions.Components;
using Content.Shared.Administration;
using Content.Shared.Administration.Managers;
using Content.Shared.ADT.Blob.Components;
using Content.Shared.ADT.MidroundCustomization;
using Content.Shared.ADT.ModSuits;
using Content.Shared.ADT.Morph;
using Content.Shared.ADT.NanoChat;
using Content.Shared.ADT.Silicons.Borgs;
using Content.Shared.ADT.Silicons.StationAi;
using Content.Shared.ADT.Vampire;
using Content.Shared.Changeling.Systems;
using Content.Shared.Humanoid;
using Content.Shared.Implants.Components;
using Content.Shared.Lock;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.PDA.Ringer;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.UserInterface;
using Content.Shared.Wires;

namespace Content.Server.ADT.UiAccess;

public sealed class ADTUiAccessSystem : EntitySystem
{
    [Dependency] private ISharedAdminManager _admin = default!;
    [Dependency] private SharedStationAiSystem _stationAi = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedWiresSystem _wires = default!;

    private static readonly HashSet<Enum> OwnerOnlyKeys = new()
    {
        BlobChemSwapUiKey.Key,
        BorgInfoUiKey.BorgInfo,
        BorgSwitchableTypeUiKey.SelectBorgType,
        ChangelingTransformUiKey.Key,
        MidroundCustomizationUiKey.Key,
        MimicryKey.Key,
        RemoteDevicesUiKey.Key,
        SiliconLawsUiKey.Key,
        StationAiInfoUiKey.Key,
        StationAiNanoChatUiKey.Key,
        VampireUiKey.ClassSelection,
        VampireUiKey.Devour,
        VampireUiKey.Trophies,
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BoundUserInterfaceMessageAttempt>(OnMessageAttempt);
        SubscribeLocalEvent<UserInterfaceComponent, BoundUIOpenedEvent>(OnUiOpened);
    }

    private void OnMessageAttempt(ref BoundUserInterfaceMessageAttempt args)
    {
        if (args.Cancelled)
            return;

        if (!CanUse(args.Target, args.UiKey, args.Actor))
        {
            args.Cancel();
            return;
        }

        var allowed = args.Message is OpenBoundInterfaceMessage
            ? CanOpen(args.Target, args.UiKey, args.Actor)
            : IsInRange(args.Target, args.UiKey, args.Actor);

        if (!allowed)
            args.Cancel();
    }

    private void OnUiOpened(Entity<UserInterfaceComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (!CanUse(ent.Owner, args.UiKey, args.Actor))
            _ui.CloseUi(ent.AsNullable(), args.UiKey, args.Actor);
    }

    private bool CanUse(EntityUid target, Enum key, EntityUid actor)
    {
        if (key is HumanoidMarkingModifierKey)
            return _admin.HasAdminFlag(actor, AdminFlags.Fun);

        if (key is StationAiCustomizationUiKey)
            return _stationAi.TryGetHeld((target, CompOrNull<StationAiCoreComponent>(target)), out var held) && held == actor;

        if (key is WiresUiKey && TryComp<WiresPanelComponent>(target, out var panel))
            return _wires.IsPanelOpen((target, panel)) && (target != actor || panel.AllowSelfInteraction);

        if (key is ModSuitUiKey or ModSuitMenuUiKey && TryComp<ModSuitComponent>(target, out var suit))
            return suit.TempUser == actor;

        if (key is StoreUiKey && TryComp<RingerUplinkComponent>(target, out var uplink) && !uplink.Unlocked)
            return false;

        return !IsOwnerOnly(target, key) || IsOwner(target, actor);
    }

    private bool CanOpen(EntityUid target, Enum key, EntityUid actor)
    {
        if (!TryComp<ActivatableUIComponent>(target, out var activatable) || !key.Equals(activatable.Key) || !IsOpeningRestricted(target))
            return true;

        var ev = new ActivatableUIOpenAttemptEvent(actor, true);
        RaiseLocalEvent(target, ev);
        return !ev.Cancelled;
    }

    private bool IsOpeningRestricted(EntityUid target)
    {
        return HasComp<ActivatableUIRequiresAccessComponent>(target) ||
            HasComp<ActivatableUIRequiresPanelComponent>(target) ||
            HasComp<ActivatableUiUserWhitelistComponent>(target) ||
            HasComp<UIRequiresLockComponent>(target) ||
            TryComp<StoreComponent>(target, out var store) && store.OwnerOnly;
    }

    private bool IsOwnerOnly(EntityUid target, Enum key)
    {
        if (OwnerOnlyKeys.Contains(key))
            return true;

        if (_ui.TryGetInterfaceData(target, key, out var data) && !data.RequireInputValidation)
            return true;

        if (HasComp<MindComponent>(target) || HasComp<ActionComponent>(target) || HasComp<SubdermalImplantComponent>(target))
            return true;

        if (TryComp<ActivatableUIComponent>(target, out var activatable) && key.Equals(activatable.Key))
            return false;

        if (TryComp<IntrinsicUIComponent>(target, out var intrinsic) && intrinsic.UIs.ContainsKey(key))
            return true;

        return key is StoreUiKey && HasComp<MindContainerComponent>(target);
    }

    private bool IsOwner(EntityUid target, EntityUid actor)
    {
        if (target == actor)
            return true;

        if (TryComp<MindComponent>(target, out var mind))
            return mind.OwnedEntity == actor || mind.VisitingEntity == actor;

        if (TryComp<ActionComponent>(target, out var action))
            return action.AttachedEntity == actor;

        return TryComp<SubdermalImplantComponent>(target, out var implant) && implant.ImplantedEntity == actor;
    }

    private bool IsInRange(EntityUid target, Enum key, EntityUid actor)
    {
        if (!_ui.TryGetInterfaceData(target, key, out var data) || data.InteractionRange <= 0f)
            return true;

        var targetXform = Transform(target);
        var actorXform = Transform(actor);

        if (targetXform.MapID != actorXform.MapID)
            return false;

        var ev = new BoundUserInterfaceCheckRangeEvent((target, targetXform), key, data, (actor, actorXform));
        RaiseLocalEvent(target, ref ev, true);

        return ev.Result != BoundUserInterfaceRangeResult.Fail || HasComp<IgnoreUIRangeComponent>(actor);
    }
}
