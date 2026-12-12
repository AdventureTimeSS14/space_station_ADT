using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Client.ADT.Vampire;

[RegisterComponent]
public sealed partial class VampireCloakVisualsComponent : Component
{
    [ViewVariables]
    public ShaderInstance? Shader;

    [ViewVariables]
    public readonly List<(TimeSpan Time, Vector2 Position)> History = new();

    [ViewVariables]
    public TimeSpan TransitionStart;

    [ViewVariables]
    public bool Disengaging;

    [ViewVariables]
    public TimeSpan LastRender;

    [ViewVariables]
    public Vector2 Velocity;

    [ViewVariables]
    public float Conceal = 1f;

    [ViewVariables]
    public float Seed;

    [ViewVariables]
    public bool HadOutline;
}
