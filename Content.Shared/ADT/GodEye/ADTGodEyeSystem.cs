using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Network;

namespace Content.Shared.ADT.GodEye;

public sealed class ADTGodEyeSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTGodEyeComponent, InteractUsingEvent>(OnInteractUsing);
    }

    private void OnInteractUsing(Entity<ADTGodEyeComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || args.Used == ent.Owner || !HasComp<ADTGodEyeComponent>(args.Used))
            return;

        args.Handled = true;

        if (ent.Comp.Double)
        {
            _popup.PopupClient(Loc.GetString("adt-god-eye-vanish"), args.User, args.User);
        }
        else
        {
            ent.Comp.Double = true;
            Dirty(ent);

            _appearance.SetData(ent, ADTGodEyeVisuals.Double, true);
            _meta.SetEntityDescription(ent, Loc.GetString(ent.Comp.DoubleDescription));
        }

        if (_net.IsServer)
            QueueDel(args.Used);
    }
}
