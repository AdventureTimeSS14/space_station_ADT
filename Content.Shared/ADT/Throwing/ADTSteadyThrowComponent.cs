using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Throwing;

/// <summary>
/// Броски ёмкостей с жидкостью от этого существа летят без вращения и не разливаются при приземлении.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ADTSteadyThrowComponent : Component;
