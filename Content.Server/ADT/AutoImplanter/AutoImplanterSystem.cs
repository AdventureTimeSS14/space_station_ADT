using Content.Shared.ADT.AutoImplanter;
using Content.Shared.ADT.Implants;
using Content.Shared.Body;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Server.Audio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.AutoImplanter;

public sealed class AutoImplanterSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSubdermalImplantSystem _implants = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private IComponentFactory _compFactory = default!;

    private static readonly ProtoId<TagPrototype> UnimplantableTag = "Unimplantable";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AutoImplanterComponent, UseInHandEvent>(OnUseInHand);
    }

    private void OnUseInHand(Entity<AutoImplanterComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.User;

        if (!HasComp<BodyComponent>(user) || _tag.HasTag(user, UnimplantableTag))
        {
            _popup.PopupEntity(Loc.GetString("autoimplanter-unsuitable"), user, user);
            return;
        }

        var hosts = new List<(EntProtoId Implant, EntityUid Host)>();
        foreach (var implant in ent.Comp.Implants)
        {
            if (GetHost(implant, user) is not { } host)
            {
                _popup.PopupEntity(Loc.GetString("autoimplanter-no-part"), user, user);
                return;
            }

            if (HasImplant(host, implant))
            {
                _popup.PopupEntity(Loc.GetString("autoimplanter-already"), user, user);
                return;
            }

            hosts.Add((implant, host));
        }

        foreach (var (implant, host) in hosts)
        {
            var spawned = Spawn(implant, Transform(user).Coordinates);
            _implants.ForceImplant(host, spawned);
        }

        _popup.PopupEntity(Loc.GetString("autoimplanter-used-self"), user, user, PopupType.Medium);
        _popup.PopupEntity(Loc.GetString("autoimplanter-used-others", ("user", user)), user, Filter.PvsExcept(user), true);
        _popup.PopupEntity(Loc.GetString("autoimplanter-burns"), user, PopupType.SmallCaution);

        if (ent.Comp.Sound != null)
            _audio.PlayPvs(ent.Comp.Sound, user);

        if (ent.Comp.Remains is { } remains)
            Spawn(remains, Transform(user).Coordinates);

        QueueDel(ent);
    }

    private EntityUid? GetHost(EntProtoId implant, EntityUid body)
    {
        var proto = ProtoMan.Index(implant);
        if (!proto.TryGetComponent<OrganImplantComponent>(out var organImplant, _compFactory))
            return body;

        foreach (var organ in _body.EnumerateOrgans<OrganComponent>(body))
        {
            if (organ.Comp1.Category == organImplant.Organ)
                return organ.Owner;
        }

        return null;
    }

    private bool HasImplant(EntityUid host, EntProtoId implant)
    {
        if (!TryComp<ImplantedComponent>(host, out var implanted))
            return false;

        foreach (var existing in implanted.ImplantContainer.ContainedEntities)
        {
            if (Prototype(existing)?.ID == implant.Id)
                return true;
        }

        return false;
    }
}
