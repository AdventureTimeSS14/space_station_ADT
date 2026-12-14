using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.ModSuits;

/// <summary>
/// Задает модуль хранения для МОДа, выданного через выбор снаряжения.
/// </summary>
[RegisterComponent]
public sealed partial class ADTBagStorageModuleComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Module;
}
