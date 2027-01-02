using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Throwing;

/// <summary>
/// Позволяет существу бросать ёмкости с жидкостью без вращения, пролития и разбития.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTSteadyThrowComponent : Component
{
    /// <summary>
    ///     Включён ли аккуратный бросок. Переключается действием.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Enabled = true;

    [DataField]
    public EntProtoId Action = "ADTActionToggleSteadyThrow";

    /// <summary>
    ///     Не датафилд: при клонировании CopyTo скопировал бы действие оригинала.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntityUid? ActionEntity;
}

public sealed partial class ADTToggleSteadyThrowEvent : InstantActionEvent;
