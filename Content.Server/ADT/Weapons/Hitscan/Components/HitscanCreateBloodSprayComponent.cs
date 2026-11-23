using Robust.Shared.Maths;

namespace Content.Server.ADT.Weapons.Hitscan.Components;

/// <summary>
/// Spawns a cleanable blood-splatter decal when this hitscan deals damage to something with a bloodstream.
/// </summary>
[RegisterComponent]
public sealed partial class HitscanCreateBloodSprayComponent : Component
{
    /// <summary>
    /// Decals with this tag are picked at random.
    /// </summary>
    [DataField]
    public string DecalTag = "BloodSplatter";

    /// <summary>
    /// How far past the body, along the shot, the exit splatter sits, in tiles.
    /// </summary>
    [DataField]
    public float Offset = 1.3f;

    /// <summary>
    /// Added to the shot angle so the splatter streak points the way the bullet left.
    /// </summary>
    [DataField]
    public Angle ArtAngle = Angle.FromDegrees(-45);

    /// <summary>
    /// Wait before placing the decal, so it appears with the impact.
    /// </summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.FromMilliseconds(200);
}
