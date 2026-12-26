using Content.Shared.MedicalScanner;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.CartridgeLoader.Cartridges;

[Serializable, NetSerializable]
public sealed class ADTMedTekUiState(HealthAnalyzerUiState scan, int scanId) : BoundUserInterfaceState
{
    public HealthAnalyzerUiState Scan = scan;
    public int ScanId = scanId;
}
