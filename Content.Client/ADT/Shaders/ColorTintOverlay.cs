using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Matrix3x2 = System.Numerics.Matrix3x2;

namespace Content.Client.ADT.Overlays.Shaders;

/// <summary>
///     A simple overlay that applies a colored tint to the screen.
/// </summary>
public class ColorTintOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> ColorTintShader = "ColorTint";

    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEntityManager _entity = default!;

    public override bool RequestScreenTexture => true;
    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    private ShaderInstance _shader;
    private ProtoId<ShaderPrototype> _shaderId = ColorTintShader;

    /// <summary>
    ///     The color to tint the screen to as RGB on a scale of 0-1.
    /// </summary>
    public Vector3? TintColor = null;
    /// <summary>
    ///     The percent to tint the screen by on a scale of 0-1.
    /// </summary>
    public float? TintAmount = null;
    /// <summary>
    ///     Component required to be on the entity to tint the screen.
    /// </summary>
    public Component? Comp = null;

    public ColorTintOverlay()
    {
        IoCManager.InjectDependencies(this);

        _shader = _prototype.Index(_shaderId).InstanceUnique();
    }

    public void SetShader(ProtoId<ShaderPrototype> id)
    {
        if (_shaderId == id)
            return;

        var shader = _prototype.Index(id).InstanceUnique();
        _shader.Dispose();
        _shader = shader;
        _shaderId = id;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null ||
            _player.LocalSession?.AttachedEntity is not { Valid: true } player ||
            Comp != null && !_entity.HasComponent(player, Comp.GetType()))
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        if (TintColor != null)
            _shader.SetParameter("tint_color", TintColor.Value);
        if (TintAmount != null)
            _shader.SetParameter("tint_amount", TintAmount.Value);

        var worldHandle = args.WorldHandle;
        var viewport = args.WorldBounds;
        worldHandle.SetTransform(Matrix3x2.Identity);
        worldHandle.UseShader(_shader);
        worldHandle.DrawRect(viewport, Color.White);
        worldHandle.UseShader(null);
    }
}
