using System.Numerics;
using Content.Shared.ADT.Heretic.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Heretic;

public sealed partial class SandRecallOverlay : Overlay
{
    [Dependency] private readonly IEntityManager _entMan = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly SharedTransformSystem _transform;
    private readonly SharedContainerSystem _container;
    private readonly SpriteSystem _sprite;

    private static readonly SpriteSpecifier TetherSprite =
        new SpriteSpecifier.Rsi(new ResPath("/Textures/ADT/Heretic/Sand/sand_tether.rsi"), "sand_tether");

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    public SandRecallOverlay()
    {
        IoCManager.InjectDependencies(this);

        ZIndex = (int) Shared.DrawDepth.DrawDepth.BelowMobs;

        _transform = _entMan.System<SharedTransformSystem>();
        _container = _entMan.System<SharedContainerSystem>();
        _sprite = _entMan.System<SpriteSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var bounds = args.WorldAABB.Enlarged(1f);
        var texture = _sprite.GetFrame(TetherSprite, _timing.CurTime);
        var half = -(Vector2) texture.Size / 2f / EyeManager.PixelsPerMeter;

        var query = _entMan.EntityQueryEnumerator<SandHourglassComponent, TransformComponent>();
        while (query.MoveNext(out _, out var glass, out var xform))
        {
            if (glass.RecordedTarget is not { } victim || xform.MapID != args.MapId)
                continue;

            if (!_entMan.TryGetComponent(victim, out TransformComponent? victimXform) ||
                victimXform.MapID != args.MapId ||
                _container.IsEntityInContainer(victim))
                continue;

            var glassPos = _transform.GetWorldPosition(xform);
            var victimPos = _transform.GetWorldPosition(victimXform);
            var delta = victimPos - glassPos;
            var length = delta.Length();

            if (length <= 0.01f || length > glass.RecallRange)
                continue;

            if (!bounds.Contains(glassPos) && !bounds.Contains(victimPos))
                continue;

            var matrix = Matrix3x2.CreateScale(new Vector2(1f, length));
            matrix = Matrix3x2.Multiply(matrix, Matrix3x2.CreateRotation(MathF.Atan2(-delta.X, delta.Y)));
            matrix = Matrix3x2.Multiply(matrix, Matrix3x2.CreateTranslation(glassPos + delta * 0.5f));

            handle.SetTransform(matrix);
            handle.DrawTexture(texture, half);
        }

        handle.SetTransform(Matrix3x2.Identity);
    }
}
