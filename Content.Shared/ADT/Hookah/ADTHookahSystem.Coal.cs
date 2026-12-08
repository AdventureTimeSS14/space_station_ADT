using Content.Shared.Atmos;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Temperature;

namespace Content.Shared.ADT.Hookah;

public sealed partial class ADTHookahSystem
{
    private void InitializeCoal()
    {
        SubscribeLocalEvent<ADTHookahCoalComponent, MapInitEvent>(OnCoalMapInit);
        SubscribeLocalEvent<ADTHookahCoalComponent, InteractUsingEvent>(OnCoalInteractUsing);
        SubscribeLocalEvent<ADTHookahCoalComponent, AfterInteractEvent>(OnCoalAfterInteract);
        SubscribeLocalEvent<ADTHookahCoalComponent, IsHotEvent>(OnCoalIsHot);
        SubscribeLocalEvent<ADTHookahCoalComponent, ExaminedEvent>(OnCoalExamined);
        Subs.SubscribeWithRelay<ADTHookahCoalComponent, ExtinguishEvent>(OnCoalExtinguish);
    }

    private void OnCoalMapInit(Entity<ADTHookahCoalComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.State == ADTHookahCoalState.Lit)
        {
            ent.Comp.BurnEnd = _timing.CurTime + ent.Comp.BurnLeft;
            EnsureComp<ADTActiveHookahCoalComponent>(ent);
            Dirty(ent);
        }

        UpdateCoalVisuals(ent);
    }

    private void OnCoalInteractUsing(Entity<ADTHookahCoalComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.State != ADTHookahCoalState.Unlit)
            return;

        var isHot = new IsHotEvent();
        RaiseLocalEvent(args.Used, isHot);
        if (!isHot.IsHot)
            return;

        SetCoalState(ent, ADTHookahCoalState.Lit, args.User);
        _popup.PopupClient(Loc.GetString("adt-hookah-coal-lit"), ent, args.User);
        args.Handled = true;
    }

    private void OnCoalAfterInteract(Entity<ADTHookahCoalComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || ent.Comp.State != ADTHookahCoalState.Unlit)
            return;

        var isHot = new IsHotEvent();
        RaiseLocalEvent(target, isHot);
        if (!isHot.IsHot)
            return;

        SetCoalState(ent, ADTHookahCoalState.Lit, args.User);
        _popup.PopupClient(Loc.GetString("adt-hookah-coal-lit"), ent, args.User);
        args.Handled = true;
    }

    private void OnCoalIsHot(Entity<ADTHookahCoalComponent> ent, ref IsHotEvent args)
    {
        if (ent.Comp.State == ADTHookahCoalState.Lit)
            args.IsHot = true;
    }

    private void OnCoalExtinguish(Entity<ADTHookahCoalComponent> ent, ref ExtinguishEvent args)
    {
        if (ent.Comp.State == ADTHookahCoalState.Lit)
            SetCoalState(ent, ADTHookahCoalState.Unlit);
    }

    private void OnCoalExamined(Entity<ADTHookahCoalComponent> ent, ref ExaminedEvent args)
    {
        switch (ent.Comp.State)
        {
            case ADTHookahCoalState.Lit:
            {
                var fraction = (ent.Comp.BurnEnd - _timing.CurTime) / ent.Comp.BurnTime;
                var key = fraction switch
                {
                    > 0.66 => "adt-hookah-coal-examine-lit-fresh",
                    > 0.33 => "adt-hookah-coal-examine-lit-half",
                    _ => "adt-hookah-coal-examine-lit-low",
                };
                args.PushMarkup(Loc.GetString(key));
                break;
            }
            case ADTHookahCoalState.Ash:
                args.PushMarkup(Loc.GetString("adt-hookah-coal-examine-ash"));
                break;
            default:
                if (ent.Comp.BurnLeft < ent.Comp.BurnTime)
                    args.PushMarkup(Loc.GetString("adt-hookah-coal-examine-used"));
                break;
        }
    }

    public void SetCoalState(Entity<ADTHookahCoalComponent> ent, ADTHookahCoalState state, EntityUid? user = null, bool playSound = true)
    {
        if (ent.Comp.State == state)
            return;

        var now = _timing.CurTime;
        if (ent.Comp.State == ADTHookahCoalState.Lit)
        {
            ent.Comp.BurnLeft = ent.Comp.BurnEnd > now
                ? ent.Comp.BurnEnd - now
                : TimeSpan.Zero;
        }

        ent.Comp.State = state;

        switch (state)
        {
            case ADTHookahCoalState.Lit:
                ent.Comp.BurnEnd = now + ent.Comp.BurnLeft;
                EnsureComp<ADTActiveHookahCoalComponent>(ent);
                if (playSound)
                    _audio.PlayPredicted(ent.Comp.LightSound, ent, user);
                break;
            case ADTHookahCoalState.Unlit:
                RemComp<ADTActiveHookahCoalComponent>(ent);
                if (playSound)
                    _audio.PlayPredicted(ent.Comp.ExtinguishSound, ent, user);
                break;
            default:
                ent.Comp.BurnLeft = TimeSpan.Zero;
                RemComp<ADTActiveHookahCoalComponent>(ent);
                break;
        }

        Dirty(ent);
        UpdateCoalVisuals(ent);

        if (_container.TryGetContainingContainer((ent.Owner, null, null), out var container)
            && TryComp<ADTHookahComponent>(container.Owner, out var hookah))
        {
            UpdateHookah((container.Owner, hookah));
        }
    }

    private void UpdateCoalVisuals(Entity<ADTHookahCoalComponent> ent)
    {
        _appearance.SetData(ent, ADTHookahCoalVisuals.State, ent.Comp.State);
        _light.SetEnabled(ent, ent.Comp.State == ADTHookahCoalState.Lit);
    }
}
