using Content.Shared.MedicalScanner;

namespace Content.Server.ADT.CartridgeLoader.Cartridges;

[RegisterComponent, Access(typeof(ADTMedTekCartridgeSystem))]
public sealed partial class ADTMedTekSessionComponent : Component
{
    [ViewVariables]
    public bool UiReady;

    [ViewVariables]
    public int ScanId;

    [ViewVariables]
    public HealthAnalyzerUiState? LastScan;
}
