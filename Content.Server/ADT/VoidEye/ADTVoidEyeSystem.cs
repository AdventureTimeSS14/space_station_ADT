using System.Diagnostics.CodeAnalysis;
using Content.Shared.Actions;
using Content.Shared.ADT.MesonVision;
using Content.Shared.ADT.NightVision;
using Content.Shared.ADT.ThermalVision;
using Content.Shared.ADT.VoidEye;
using Content.Shared.Body;
using Content.Shared.DoAfter;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.VoidEye;

public sealed class ADTVoidEyeSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTVoidEyeComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<ADTVoidEyeComponent, ADTVoidEyeInsertDoAfterEvent>(OnInsertDoAfter);
        SubscribeLocalEvent<ADTVoidEyeComponent, ContainerGettingInsertedAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<ADTVoidEyeComponent, OrganGotInsertedEvent>(OnOrganInserted);
        SubscribeLocalEvent<ADTVoidEyeComponent, OrganGotRemovedEvent>(OnOrganRemoved);
        SubscribeLocalEvent<ADTVoidEyeComponent, ADTVoidEyeActionEvent>(OnAction);

        Subs.BuiEvents<ADTVoidEyeComponent>(ADTVoidEyeUiKey.Key, subs =>
        {
            subs.Event<ADTVoidEyeToggleMessage>(OnToggle);
        });
    }

    private void OnUseInHand(Entity<ADTVoidEyeComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!TryComp<BodyComponent>(args.User, out var body) || body.Organs == null)
        {
            _popup.PopupEntity(Loc.GetString("adt-void-eye-no-body"), args.User, args.User);
            return;
        }

        if (HasOtherEye(body.Organs, ent))
        {
            _popup.PopupEntity(Loc.GetString("adt-void-eye-already-have"), args.User, args.User);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.InsertDelay, new ADTVoidEyeInsertDoAfterEvent(), ent, args.User, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupEntity(Loc.GetString("adt-void-eye-insert-start", ("user", args.User)), args.User, PopupType.MediumCaution);
    }

    private void OnInsertDoAfter(Entity<ADTVoidEyeComponent> ent, ref ADTVoidEyeInsertDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        if (!TryComp<BodyComponent>(args.User, out var body) || body.Organs is not { } organs)
            return;

        if (_container.Insert(ent.Owner, organs))
            _popup.PopupEntity(Loc.GetString("adt-void-eye-insert-done"), args.User, args.User, PopupType.Medium);
    }

    private void OnInsertAttempt(Entity<ADTVoidEyeComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        if (args.Container.ID == BodyComponent.ContainerID && HasOtherEye(args.Container, ent))
            args.Cancel();
    }

    private bool HasOtherEye(BaseContainer organs, EntityUid eye)
    {
        foreach (var organ in organs.ContainedEntities)
        {
            if (organ != eye && HasComp<ADTVoidEyeComponent>(organ))
                return true;
        }

        return false;
    }

    private void OnOrganInserted(Entity<ADTVoidEyeComponent> ent, ref OrganGotInsertedEvent args)
    {
        ent.Comp.User = args.Target;
        _actions.AddAction(args.Target, ref ent.Comp.ActionUid, ent.Comp.ActionProto, ent.Owner);

        foreach (var effect in ent.Comp.Effects)
        {
            if (!ent.Comp.Disabled.Contains(effect.Id))
                Enable(ent, effect, args.Target);
        }
    }

    private void OnOrganRemoved(Entity<ADTVoidEyeComponent> ent, ref OrganGotRemovedEvent args)
    {
        _ui.CloseUi(ent.Owner, ADTVoidEyeUiKey.Key);
        _actions.RemoveAction(ent.Comp.ActionUid);

        ent.Comp.ActionUid = null;
        ent.Comp.User = null;

        foreach (var effect in ent.Comp.Effects)
        {
            Disable(ent, effect, args.Target);
        }
    }

    private void OnAction(Entity<ADTVoidEyeComponent> ent, ref ADTVoidEyeActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Comp.User)
            return;

        args.Handled = _ui.TryToggleUi(ent.Owner, ADTVoidEyeUiKey.Key, args.Performer);
    }

    private void OnToggle(Entity<ADTVoidEyeComponent> ent, ref ADTVoidEyeToggleMessage args)
    {
        if (ent.Comp.User is not { } user || args.Actor != user || !TryGetEffect(ent.Comp, args.Effect, out var effect))
            return;

        if (ent.Comp.Disabled.Remove(effect.Id))
        {
            Enable(ent, effect, user);
        }
        else
        {
            ent.Comp.Disabled.Add(effect.Id);
            Disable(ent, effect, user);
        }

        Dirty(ent);
    }

    private bool TryGetEffect(ADTVoidEyeComponent eye, string id, [NotNullWhen(true)] out ADTVoidEyeEffect? found)
    {
        found = null;

        foreach (var effect in eye.Effects)
        {
            if (effect.Id != id)
                continue;

            found = effect;
            return true;
        }

        return false;
    }

    private void Enable(Entity<ADTVoidEyeComponent> ent, ADTVoidEyeEffect effect, EntityUid user)
    {
        if (ent.Comp.Granted.ContainsKey(effect.Id))
            return;

        var missing = new ComponentRegistry();
        var granted = new HashSet<string>();

        foreach (var (name, entry) in effect.Components)
        {
            if (HasOwnComponent(user, entry.Component.GetType()))
                continue;

            missing.Add(name, entry);
            granted.Add(name);
        }

        ent.Comp.Granted.Add(effect.Id, granted);
        EntityManager.AddComponents(user, missing);
    }

    private bool HasOwnComponent(EntityUid user, Type type)
    {
        return EntityManager.TryGetComponent(user, type, out var component)
               && component is not (NightVisionComponent { Innate: false }
                   or ThermalVisionComponent { Innate: false }
                   or MesonVisionComponent { Innate: false });
    }

    private void Disable(Entity<ADTVoidEyeComponent> ent, ADTVoidEyeEffect effect, EntityUid user)
    {
        if (!ent.Comp.Granted.Remove(effect.Id, out var granted) || TerminatingOrDeleted(user))
            return;

        var removed = new ComponentRegistry();

        foreach (var name in granted)
        {
            removed.Add(name, effect.Components[name]);
        }

        EntityManager.RemoveComponents(user, removed);
    }
}
