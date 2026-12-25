// taken and adapted from https://github.com/RMC-14/RMC-14?ysclid=lzx00zxd6e53093995

using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Inventory.Events;
using Content.Shared.Rounding;
using Content.Shared.Toggleable;
using Content.Shared.ADT.Eye.Blinding;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared.ADT.NightVision;

public abstract class SharedNightVisionSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<NightVisionComponent, ComponentStartup>(OnNightVisionStartup);
        SubscribeLocalEvent<NightVisionComponent, MapInitEvent>(OnNightVisionMapInit);
        SubscribeLocalEvent<NightVisionComponent, AfterAutoHandleStateEvent>(OnNightVisionAfterHandle);
        SubscribeLocalEvent<NightVisionComponent, ComponentRemove>(OnNightVisionRemove);
        SubscribeLocalEvent<NightVisionComponent, ToggleNightVisionActionEvent>(OnNightVisionToggleAction);

        SubscribeLocalEvent<NightVisionItemComponent, GetItemActionsEvent>(OnNightVisionItemGetActions);
        SubscribeLocalEvent<NightVisionItemComponent, ToggleNightVisionActionEvent>(OnNightVisionItemToggle);
        SubscribeLocalEvent<NightVisionItemComponent, GotEquippedEvent>(OnNightVisionItemGotEquipped);
        SubscribeLocalEvent<NightVisionItemComponent, GotUnequippedEvent>(OnNightVisionItemGotUnequipped);
        SubscribeLocalEvent<NightVisionItemComponent, ActionRemovedEvent>(OnNightVisionItemActionRemoved);
        SubscribeLocalEvent<NightVisionItemComponent, ComponentRemove>(OnNightVisionItemRemove);
        SubscribeLocalEvent<NightVisionItemComponent, EntityTerminatingEvent>(OnNightVisionItemTerminating);
    }

    private void OnNightVisionStartup(Entity<NightVisionComponent> ent, ref ComponentStartup args)
    {
        NightVisionChanged(ent);
    }

    private void OnNightVisionAfterHandle(Entity<NightVisionComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        NightVisionChanged(ent);
    }

    private void OnNightVisionMapInit(Entity<NightVisionComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.ToggleAction is { } action)
            _actions.AddAction(ent.Owner, ref ent.Comp.ToggleActionEntity, action);

        UpdateAlert(ent);
    }

    private void OnNightVisionRemove(Entity<NightVisionComponent> ent, ref ComponentRemove args)
    {
        if (ent.Comp.Alert is { } alert)
            _alerts.ClearAlert(ent.Owner, alert);

        _actions.RemoveAction(ent.Owner, ent.Comp.ToggleActionEntity);

        NightVisionRemoved(ent);
    }

    private void OnNightVisionToggleAction(Entity<NightVisionComponent> ent, ref ToggleNightVisionActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        Toggle((ent.Owner, ent.Comp));
    }

    private void OnNightVisionItemGetActions(Entity<NightVisionItemComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.InHands || !ent.Comp.Toggleable)
            return;

        if (ent.Comp.SlotFlags != args.SlotFlags)
            return;

        args.AddAction(ref ent.Comp.Action, ent.Comp.ActionId);
    }

    private void OnNightVisionItemToggle(Entity<NightVisionItemComponent> ent, ref ToggleNightVisionActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ToggleNightVisionItem(ent, args.Performer);
    }

    private void OnNightVisionItemGotEquipped(Entity<NightVisionItemComponent> ent, ref GotEquippedEvent args)
    {
        if (ent.Comp.SlotFlags != args.SlotFlags)
            return;

        _appearance.SetData(ent, NightVisionItemVisuals.Active, false);
        _actions.SetToggled(ent.Comp.Action, false);
    }

    private void OnNightVisionItemGotUnequipped(Entity<NightVisionItemComponent> ent, ref GotUnequippedEvent args)
    {
        if (ent.Comp.SlotFlags != args.SlotFlags)
            return;

        DisableNightVisionItem(ent, args.EquipTarget);
    }

    private void OnNightVisionItemActionRemoved(Entity<NightVisionItemComponent> ent, ref ActionRemovedEvent args)
    {
        DisableNightVisionItem(ent, ent.Comp.User);
    }

    private void OnNightVisionItemRemove(Entity<NightVisionItemComponent> ent, ref ComponentRemove args)
    {
        DisableNightVisionItem(ent, ent.Comp.User);
    }

    private void OnNightVisionItemTerminating(Entity<NightVisionItemComponent> ent, ref EntityTerminatingEvent args)
    {
        DisableNightVisionItem(ent, ent.Comp.User);
    }

    public void Toggle(Entity<NightVisionComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        ent.Comp.State = ent.Comp.State switch
        {
            NightVisionState.Off => NightVisionState.Full,
            NightVisionState.Full => NightVisionState.Off,
            _ => throw new ArgumentOutOfRangeException(),
        };

        Dirty(ent);
        _actions.SetToggled(ent.Comp.ToggleActionEntity, ent.Comp.State == NightVisionState.Full);
        UpdateAlert((ent, ent.Comp));
    }

    private void UpdateAlert(Entity<NightVisionComponent> ent)
    {
        if (ent.Comp.Alert is { } alert)
        {
            var level = MathF.Max((int)NightVisionState.Off, (int)ent.Comp.State);
            var max = _alerts.GetMaxSeverity(alert);
            var severity = max - ContentHelpers.RoundToLevels(level, (int)NightVisionState.Full, max + 1);
            _alerts.ShowAlert(ent.Owner, alert, (short)severity);
        }

        NightVisionChanged(ent);
    }

    private void ToggleNightVisionItem(Entity<NightVisionItemComponent> item, EntityUid user)
    {
        if (item.Comp.User == user && item.Comp.Toggleable)
        {
            DisableNightVisionItem(item, item.Comp.User);
            return;
        }

        EnableNightVisionItem(item, user);
    }

    private void EnableNightVisionItem(Entity<NightVisionItemComponent> item, EntityUid user)
    {
        DisableNightVisionItem(item, item.Comp.User, playSound: false);

        item.Comp.User = user;
        Dirty(item);

        _appearance.SetData(item, NightVisionItemVisuals.Active, true);

        if (!_timing.ApplyingState)
        {
            var nightVision = EnsureComp<NightVisionComponent>(user);
            item.Comp.PreviousShader = nightVision.Shader;
            item.Comp.PreviousEffectPrototype = nightVision.EffectPrototype;
            item.Comp.PreviousTint = nightVision.Tint;
            item.Comp.PreviousOverlay = nightVision.Overlay;
            nightVision.State = NightVisionState.Full;
            nightVision.Shader = item.Comp.Shader;
            nightVision.EffectPrototype = item.Comp.EffectPrototype;
            nightVision.Tint = null;
            nightVision.Overlay = true;
            Dirty(user, nightVision);

            var eyeDamage = EnsureComp<DamageEyesOnFlashedComponent>(user);
            Dirty(user, eyeDamage);

            _audio.PlayLocal(item.Comp.SoundOn, item, user);
        }

        _actions.SetToggled(item.Comp.Action, true);
    }

    public void DisableDevices(EntityUid user)
    {
        var query = EntityQueryEnumerator<NightVisionItemComponent>();
        while (query.MoveNext(out var uid, out var item))
        {
            if (item.User == user)
                DisableNightVisionItem((uid, item), user, playSound: false);
        }
    }

    protected virtual void NightVisionChanged(Entity<NightVisionComponent> ent)
    {
    }

    protected virtual void NightVisionRemoved(Entity<NightVisionComponent> ent)
    {
    }

    protected void DisableNightVisionItem(Entity<NightVisionItemComponent> item, EntityUid? user, bool playSound = true)
    {
        var wasActive = item.Comp.User != null;
        var soundUser = item.Comp.User ?? user;

        _actions.SetToggled(item.Comp.Action, false);

        item.Comp.User = null;
        Dirty(item);

        _appearance.SetData(item, NightVisionItemVisuals.Active, false);

        if (TryComp(user, out NightVisionComponent? nightVision))
        {
            if (!nightVision.Innate)
            {
                RemCompDeferred<NightVisionComponent>(user.Value);
                RemCompDeferred<DamageEyesOnFlashedComponent>(user.Value);
            }
            else
            {
                if (item.Comp.PreviousShader != null)
                    nightVision.Shader = item.Comp.PreviousShader;

                if (item.Comp.PreviousEffectPrototype != null)
                    nightVision.EffectPrototype = item.Comp.PreviousEffectPrototype.Value;

                if (wasActive)
                {
                    nightVision.Tint = item.Comp.PreviousTint;
                    nightVision.Overlay = item.Comp.PreviousOverlay;
                    Dirty(user.Value, nightVision);
                }

                RemCompDeferred<DamageEyesOnFlashedComponent>(user.Value);
            }
        }

        item.Comp.PreviousShader = null;
        item.Comp.PreviousEffectPrototype = null;
        item.Comp.PreviousTint = null;
        item.Comp.PreviousOverlay = false;

        if (playSound && wasActive && !_timing.ApplyingState && soundUser != null)
            _audio.PlayLocal(item.Comp.SoundOff, item, soundUser);
    }

    /// <summary>
    /// Enables or disables night vision on an entity from outside this system.
    /// </summary>
    public void SetActive(Entity<NightVisionComponent?> ent, bool active, bool overlay = true)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.State = active ? NightVisionState.Full : NightVisionState.Off;
        ent.Comp.Overlay = overlay;
        Dirty(ent, ent.Comp);
        _actions.SetToggled(ent.Comp.ToggleActionEntity, active);
        UpdateAlert((ent.Owner, ent.Comp));
    }

    public void SetVision(Entity<NightVisionComponent?> ent, string shader, EntProtoId effect, Color? tint, bool overlay, bool innate)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.Shader = shader;
        ent.Comp.EffectPrototype = effect;
        ent.Comp.Tint = tint;
        ent.Comp.Overlay = overlay;
        ent.Comp.Innate = innate;
        Dirty(ent, ent.Comp);
        NightVisionChanged((ent.Owner, ent.Comp));
    }

    public void SetToggleAction(Entity<NightVisionComponent?> ent, EntProtoId? action)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        _actions.RemoveAction(ent.Owner, ent.Comp.ToggleActionEntity);
        ent.Comp.ToggleActionEntity = null;
        ent.Comp.ToggleAction = action;

        if (action is { } id)
        {
            _actions.AddAction(ent.Owner, ref ent.Comp.ToggleActionEntity, id);
            _actions.SetToggled(ent.Comp.ToggleActionEntity, ent.Comp.State == NightVisionState.Full);
        }

        Dirty(ent, ent.Comp);
    }
}
