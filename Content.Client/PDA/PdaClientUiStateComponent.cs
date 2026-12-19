using Content.Shared.MedicalScanner;
using Robust.Shared.GameObjects;

namespace Content.Client.PDA;

[RegisterComponent]
public sealed partial class PdaClientUiStateComponent : Component
{
    public int LastView = PdaMenu.HomeView;
    public bool MedTekSessionActive;
    public HealthAnalyzerUiState? LastHealthScan;
    public bool WantedListSessionActive;
    public string? WantedListSelection;
    public bool WantedListHistoryOpen;
    public string? WantedListSearch;
    public EntityUid? LastProgram;
    public string? LastProgramName;
    public BoundUserInterfaceState? LastProgramState;
}
