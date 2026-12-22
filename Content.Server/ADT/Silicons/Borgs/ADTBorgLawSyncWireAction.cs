using Content.Server.ADT.Silicons.Borgs.Components;
using Content.Server.Wires;
using Content.Shared.ADT.Silicons.Borgs.Components;
using Content.Shared.Popups;
using Content.Shared.Wires;

namespace Content.Server.ADT.Silicons.Borgs;

public sealed partial class ADTBorgLawSyncWireAction : ComponentWireAction<ADTBorgAiLinkComponent>
{
    private SharedPopupSystem _popup => EntityManager.System<SharedPopupSystem>();

    public override string Name { get; set; } = "wire-name-borg-law-sync";
    public override Color Color { get; set; } = Color.YellowGreen;
    public override bool LightRequiresPower { get; set; } = false;
    public override object StatusKey { get; } = nameof(ADTBorgLawSyncWireAction);

    public override StatusLightState? GetLightState(Wire wire, ADTBorgAiLinkComponent comp)
        => comp.AiLinkEnabled && comp.LawSyncEnabled ? StatusLightState.On : StatusLightState.Off;

    public override bool Cut(EntityUid user, Wire wire, ADTBorgAiLinkComponent comp)
    {
        if (!comp.LawSyncEnabled)
            return true;

        comp.LawSyncEnabled = false;

        _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-lawsync-cut"), wire.Owner, user);
        return true;
    }

    public override bool Mend(EntityUid user, Wire wire, ADTBorgAiLinkComponent comp)
    {
        if (comp.LawSyncEnabled)
            return true;

        comp.LawSyncEnabled = true;

        _popup.PopupEntity(Loc.GetString("adt-borg-wires-popup-lawsync-mended"), wire.Owner, user);
        return true;
    }

    public override void Pulse(EntityUid user, Wire wire, ADTBorgAiLinkComponent comp)
    {
    }
}
