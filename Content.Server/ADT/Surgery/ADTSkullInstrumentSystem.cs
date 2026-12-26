using Content.Server.Instruments;
using Content.Shared.Actions;
using Content.Shared.ADT.Surgery.Events;
using Content.Shared.Instruments;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Surgery;

public sealed class ADTSkullInstrumentSystem : EntitySystem
{
    private const string SkullCavity = "adt-surgery-cavity-head";
    private static readonly EntProtoId PlayAction = "ActionADTPlaySkullInstrument";

    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InstrumentComponent, EntGotInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<InstrumentComponent, EntGotRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<ADTSkullInstrumentHostComponent, ADTPlaySkullInstrumentEvent>(OnPlay);
    }

    private void OnInserted(Entity<InstrumentComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != SkullCavity)
            return;

        var host = args.Container.Owner;
        var comp = EnsureComp<ADTSkullInstrumentHostComponent>(host);
        if (comp.Instrument != null)
            return;

        comp.Instrument = ent;
        _actions.AddAction(host, ref comp.Action, PlayAction);
    }

    private void OnRemoved(Entity<InstrumentComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (args.Container.ID != SkullCavity)
            return;

        var host = args.Container.Owner;
        if (!TryComp<ADTSkullInstrumentHostComponent>(host, out var comp) || comp.Instrument != ent.Owner)
            return;

        _ui.CloseUi(ent.Owner, InstrumentUiKey.Key, host);
        _actions.RemoveAction(host, comp.Action);
        RemComp<ADTSkullInstrumentHostComponent>(host);
    }

    private void OnPlay(Entity<ADTSkullInstrumentHostComponent> ent, ref ADTPlaySkullInstrumentEvent args)
    {
        if (args.Handled || ent.Comp.Instrument is not { } instrument)
            return;

        args.Handled = true;
        _ui.TryToggleUi(instrument, InstrumentUiKey.Key, ent.Owner);
    }
}

[RegisterComponent]
public sealed partial class ADTSkullInstrumentHostComponent : Component
{
    [ViewVariables]
    public EntityUid? Instrument;

    [ViewVariables]
    public EntityUid? Action;
}
