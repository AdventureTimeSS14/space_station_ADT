using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Fluids;

/// <summary>
/// Позволяет впитывающему предмету набирать воду из ёмкостей, из которых можно только наливать (раковина).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ADTDrawFromDrainableComponent : Component;
