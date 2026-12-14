using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.ModSuits;

/// <summary>
/// Сумка с этим компонентом задаёт, какой модуль хранения получит МОД, выданный через выбор снаряжения.
/// </summary>
[RegisterComponent]
public sealed partial class ADTBagStorageModuleComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Module;
}
