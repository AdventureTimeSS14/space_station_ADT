using Content.Shared.ADT.Addiction; // ADT-Tweak
using Content.Shared.ADT.BloodTypes;
using Content.Shared.ADT.Virology;
using Content.Shared.FixedPoint; // ADT-Tweak
using Robust.Shared.Serialization;

namespace Content.Shared.MedicalScanner;

/// <summary>
/// On interacting with an entity retrieves the entity UID for use with getting the current damage of the mob.
/// </summary>
[Serializable, NetSerializable]
public sealed class HealthAnalyzerScannedUserMessage : BoundUserInterfaceMessage
{
    public HealthAnalyzerUiState State;

    public bool OpenUi; // ADT-Tweak: Opened UI state

    public HealthAnalyzerScannedUserMessage(HealthAnalyzerUiState state, bool openUi = false) // ADT-Tweak
    {
        State = state;
        OpenUi = openUi; // ADT-Tweak
    }
}

/// <summary>
/// Contains the current state of a health analyzer control. Used for the health analyzer and cryo pod.
/// </summary>
[Serializable, NetSerializable]
public struct HealthAnalyzerUiState
{
    public readonly NetEntity? TargetEntity;
    public float Temperature;
    public float BloodLevel;
    public bool? ScanMode;
    public bool? Bleeding;
    public bool? Unrevivable;
    public List<(string ReagentId, FixedPoint2 Quantity)>? MetabolizingReagents; // ADT-Tweak - list of metabolizing reagents inside scanned user
    public List<AddictionInfo>? Addictions; // ADT-Tweak - list of addictions inside scanned user
    public List<ADTDiseaseInfo>? Diseases; // ADT-Tweak
    public ADTBloodTypeData? BloodType; // ADT-Tweak

    public HealthAnalyzerUiState(NetEntity? targetEntity, float temperature, float bloodLevel, bool? scanMode, bool? bleeding, bool? unrevivable, List<(string ReagentId, FixedPoint2 Quantity)>? metabolizingReagents = null, List<AddictionInfo>? addictions = null, List<ADTDiseaseInfo>? diseases = null, ADTBloodTypeData? bloodType = null) // Starlight - added metabolizingReagents parameter
    {
        TargetEntity = targetEntity;
        Temperature = temperature;
        BloodLevel = bloodLevel;
        ScanMode = scanMode;
        Bleeding = bleeding;
        Unrevivable = unrevivable;
        MetabolizingReagents = metabolizingReagents; // ADT-Tweak
        Addictions = addictions; // ADT-Tweak
        Diseases = diseases; // ADT-Tweak
        BloodType = bloodType; // ADT-Tweak
    }
}
