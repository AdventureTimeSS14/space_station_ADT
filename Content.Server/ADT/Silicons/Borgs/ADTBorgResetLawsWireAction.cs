using Content.Server.Silicons.Borgs;
using Content.Server.Silicons.Laws;
using Content.Server.Wires;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Emag.Components;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Wires;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed partial class ADTBorgResetLawsWireAction : BaseWireAction
{
    private SiliconLawSystem _laws => EntityManager.System<SiliconLawSystem>();
    private SharedPopupSystem _popup => EntityManager.System<SharedPopupSystem>();

    public override string Name { get; set; } = "wire-name-borg-reset-laws";
    public override Color Color { get; set; } = Color.Orange;
    public override bool LightRequiresPower { get; set; } = false;
    public override object StatusKey { get; } = nameof(ADTBorgResetLawsWireAction);

    public override StatusLightState? GetLightState(Wire wire)
    {
        if (EntityManager.TryGetComponent(wire.Owner, out BorgChassisComponent? chassis)
            && chassis.BrainEntity is { } brain
            && EntityManager.TryGetComponent(brain, out SiliconLawProviderComponent? provider))
            return provider.Subverted ? StatusLightState.BlinkingFast : StatusLightState.Off;

        return StatusLightState.Off;
    }

    public override bool Cut(EntityUid user, Wire wire)
    {
        return false;
    }

    public override bool Mend(EntityUid user, Wire wire)
    {
        return true;
    }

    public override void Pulse(EntityUid user, Wire wire)
    {
        if (!EntityManager.TryGetComponent(wire.Owner, out BorgChassisComponent? chassis) || chassis.BrainEntity is not { } brain)
            return;

        if (EntityManager.HasComponent<AiRemoteBrainComponent>(brain))
        {
            _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-laws-reset-ai"), wire.Owner, user);
            return;
        }

        _laws.TryResetLaws(brain);

        EntityManager.RemoveComponent<EmaggedComponent>(wire.Owner);

        _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-laws-reset"), wire.Owner, user);
    }
}
