using Content.Server.ADT.Silicons.Borgs.Components;
using Content.Server.Wires;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Wires;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed partial class ADTBorgAiLinkWireAction : ComponentWireAction<ADTBorgAiLinkComponent>
{
    private SharedPopupSystem _popup => EntityManager.System<SharedPopupSystem>();
    private SharedMindSystem _mind => EntityManager.System<SharedMindSystem>();
    private AiRemoteControlSystem _remote => EntityManager.System<AiRemoteControlSystem>();

    public override string Name { get; set; } = "wire-name-borg-ai-link";
    public override Color Color { get; set; } = Color.Azure;
    public override bool LightRequiresPower { get; set; } = false;
    public override object StatusKey { get; } = nameof(ADTBorgAiLinkWireAction);

    public override StatusLightState? GetLightState(Wire wire, ADTBorgAiLinkComponent comp)
        => comp.AiLinkEnabled ? StatusLightState.On : StatusLightState.Off;

    public override bool Cut(EntityUid user, Wire wire, ADTBorgAiLinkComponent comp)
    {
        if (!comp.AiLinkEnabled)
            return true;

        comp.AiLinkEnabled = false;

        if (EntityManager.TryGetComponent(wire.Owner, out AiRemoteControllerComponent? controller) && controller.AiHolder != null)
            _remote.ReturnToAi(wire.Owner);

        _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-ai-cut"), wire.Owner, user);
        return true;
    }

    public override bool Mend(EntityUid user, Wire wire, ADTBorgAiLinkComponent comp)
    {
        if (comp.AiLinkEnabled)
            return true;

        comp.AiLinkEnabled = true;
        _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-ai-restored"), wire.Owner, user);
        return true;
    }

    public override void Pulse(EntityUid user, Wire wire, ADTBorgAiLinkComponent comp)
    {
        var borg = wire.Owner;

        if (!comp.AiLinkEnabled)
        {
            comp.AiLinkEnabled = true;
            _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-ai-restored"), borg, user);
            return;
        }

        var current = EntityManager.TryGetComponent(borg, out AiRemoteControllerComponent? controller)
            ? controller.AiHolder
            : null;

        EntityUid? first = null;
        EntityUid? next = null;
        var passedCurrent = false;

        var query = EntityManager.EntityQueryEnumerator<StationAiHeldComponent>();
        while (query.MoveNext(out var ai, out _))
        {
            if (!_mind.TryGetMind(ai, out _, out _))
                continue;

            first ??= ai;
            if (passedCurrent)
                next ??= ai;

            passedCurrent |= ai == current;
        }

        var target = next ?? first;

        if (target == null)
        {
            _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-ai-none"), borg, user);
            return;
        }

        if (target == current)
        {
            _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-ai-no-other"), borg, user);
            return;
        }

        if (current != null)
            _remote.ReturnToAi(borg);

        if (!_remote.TryTakeControl(target.Value, borg))
        {
            _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-ai-none"), borg, user);
            return;
        }

        var name = EntityManager.GetComponent<MetaDataComponent>(target.Value).EntityName;
        _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-ai-cycled", ("ai", name)), borg, user);
    }
}
