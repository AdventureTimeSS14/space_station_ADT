using Content.Server.Strip;
using Content.Shared.ADT.Emoting;
using Content.Shared.Interaction;

namespace Content.Server.ADT.Emoting;

public sealed class HandEmotesActivateSystem : EntitySystem
{
    [Dependency] private readonly HandEmotesSystem _handEmotes = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandEmotesComponent, ActivateInWorldEvent>(OnActivate,
            before: new[] { typeof(StrippableSystem) });
    }

    private void OnActivate(Entity<HandEmotesComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        if (_handEmotes.CanOpenWheel(args.User, ent.Owner))
            args.Handled = true;
    }
}
