using System.Collections.Generic;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.VisionOverlay;

/// <summary>
/// Draws sprites through a shader (e.g. through-walls thermal highlight).
/// Ported from Starlight.
/// </summary>
public abstract partial class BaseEntityHighlightOverlay : BaseVisionOverlay
{
    private const string DisplacementMapParameter = "displacementMap";
    private const string UseDisplacementParameter = "useDisplacement";

    [Dependency] protected IEntityManager _entityManager = default!;
    protected readonly ContainerSystem _containerSystem;
    protected readonly TransformSystem _transform;

    public override bool RequestScreenTexture => false;
    public readonly HashSet<Type> IgnoredComponents = new();

    private readonly List<(int Index, SpriteComponent.Layer Layer, ShaderInstance? Shader, Color Color, bool Unshaded)> _clearedLayers = new();
    private readonly HashSet<SpriteComponent.Layer> _displacedLayers = new();
    private readonly List<ShaderInstance> _displacedShaders = new();
    private int _usedDisplacedShaders;
    private Color _savedSpriteColor;

    protected BaseEntityHighlightOverlay(ShaderPrototype shader) : base(shader)
    {
        _containerSystem = _entityManager.System<ContainerSystem>();
        _transform = _entityManager.System<TransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var worldHandle = args.WorldHandle;
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;

        _usedDisplacedShaders = 0;
        worldHandle.UseShader(_shader);
        DrawHighlights(args, eyeRotation);
        worldHandle.UseShader(null);
    }

    protected abstract void DrawHighlights(in OverlayDrawArgs args, Angle eyeRotation);

    protected void DrawEntity(in OverlayDrawArgs args, Angle eyeRotation, SpriteComponent sprite, TransformComponent xform)
    {
        var worldHandle = args.WorldHandle;

        PrepareSprite(sprite);
        try
        {
            worldHandle.UseShader(_shader);
            var (position, rotation) = _transform.GetWorldPositionRotation(xform);
            sprite.Render(worldHandle, eyeRotation, rotation, null, position);
        }
        finally
        {
            RestoreSprite(sprite);
        }

        worldHandle.UseShader(_shader);
    }

    protected bool IsIgnored(EntityUid uid)
    {
        foreach (var type in IgnoredComponents)
        {
            if (_entityManager.HasComponent(uid, type))
                return true;
        }

        return false;
    }

    private void PrepareSprite(SpriteComponent sprite)
    {
        _clearedLayers.Clear();
        _displacedLayers.Clear();
        _savedSpriteColor = sprite.Color;
        sprite.Color = Color.White;

        PrepareDisplacedLayers(sprite);

        var hasDisplaced = _displacedLayers.Count > 0;
        var index = -1;

        foreach (var spriteLayer in sprite.AllLayers)
        {
            index++;

            if (spriteLayer is not SpriteComponent.Layer layer || _displacedLayers.Contains(layer))
                continue;

            if (!hasDisplaced && layer.Shader == null && layer.Color.Equals(Color.White))
                continue;

            var unshaded = hasDisplaced && layer.Shader == null && layer.ShaderPrototype == SpriteSystem.UnshadedId;
            _clearedLayers.Add((index, layer, layer.Shader, layer.Color, unshaded));

            if (unshaded)
                sprite.LayerSetShader(index, _shader);
            else
                layer.Shader = hasDisplaced ? _shader : null;

            layer.Color = Color.White;
        }
    }

    private void PrepareDisplacedLayers(SpriteComponent sprite)
    {
        foreach (var spriteLayer in sprite.AllLayers)
        {
            if (spriteLayer is not SpriteComponent.Layer { Visible: true, Blank: false, CopyToShaderParameters: { } parameters })
                continue;

            if (parameters.ParameterTexture != DisplacementMapParameter)
                continue;

            if (sprite[parameters.LayerKey] is not SpriteComponent.Layer { Shader: not null } layer || !_displacedLayers.Add(layer))
                continue;

            _clearedLayers.Add((-1, layer, layer.Shader, layer.Color, false));
            layer.Shader = GetDisplacedShader();
            layer.Color = Color.White;
        }
    }

    private ShaderInstance GetDisplacedShader()
    {
        if (_usedDisplacedShaders == _displacedShaders.Count)
        {
            var shader = _shader.Duplicate();
            shader.SetParameter(UseDisplacementParameter, 1f);
            _displacedShaders.Add(shader);
        }

        return _displacedShaders[_usedDisplacedShaders++];
    }

    private void RestoreSprite(SpriteComponent sprite)
    {
        sprite.Color = _savedSpriteColor;

        foreach (var (index, layer, shader, color, unshaded) in _clearedLayers)
        {
            if (unshaded)
                sprite.LayerSetShader(index, SpriteSystem.UnshadedId.Id);
            else
                layer.Shader = shader;

            layer.Color = color;
        }

        _clearedLayers.Clear();
        _displacedLayers.Clear();
    }

    protected override void DisposeBehavior()
    {
        foreach (var shader in _displacedShaders)
        {
            shader.Dispose();
        }

        _displacedShaders.Clear();
        base.DisposeBehavior();
    }
}
