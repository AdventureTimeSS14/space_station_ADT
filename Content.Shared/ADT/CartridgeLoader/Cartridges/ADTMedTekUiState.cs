using Content.Shared.MedicalScanner;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.CartridgeLoader.Cartridges;

[Serializable, NetSerializable]
public sealed class ADTMedTekUiState(HealthAnalyzerUiState scan) : BoundUserInterfaceState
{
    public HealthAnalyzerUiState Scan = scan;
}
