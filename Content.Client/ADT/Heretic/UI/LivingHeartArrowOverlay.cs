using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Heretic.UI;

public sealed class LivingHeartArrowOverlay : Overlay
{
    private static readonly ResPath ArrowRsiPath = new("/Textures/ADT/Heretic/Interface/living_heart_arrow.rsi");
    private const string ArrowState = "arrow";
    private const float ArrowOffsetRadius = 80f;
    private const float MinDirectionLengthSq = 0.001f;

    private static readonly (float MaxDistance, Color Color)[] DistanceColors =
    {
        (15f, Color.FromHex("#22e07a")),
        (31f, Color.Yellow),
        (127f, Color.Orange),
    };
    private static readonly Color DefaultFarColor = Color.Red;

    private readonly IEntityManager _entMan;
    private readonly IEyeManager _eye;
    private readonly SharedTransformSystem _transform;
    private readonly IGameTiming _timing;
    private readonly IPlayerManager _player;
    private readonly Texture[] _frames = Array.Empty<Texture>();

    private MapCoordinates _target;
    private TimeSpan _startTime;
    private TimeSpan _expiry;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public bool Expired => _timing.CurTime >= _expiry;

    public LivingHeartArrowOverlay(
        IEntityManager entMan,
        IEyeManager eye,
        SharedTransformSystem transform,
        IGameTiming timing,
        IPlayerManager player,
        IResourceCache resCache)
    {
        _entMan = entMan;
        _eye = eye;
        _transform = transform;
        _timing = timing;
        _player = player;

        var rsi = resCache.GetResource<RSIResource>(ArrowRsiPath).RSI;
        if (rsi.TryGetState(ArrowState, out var state))
            _frames = state.GetFrames(RsiDirection.South);
    }

    public void SetTarget(MapCoordinates target, TimeSpan duration)
    {
        _target = target;
        _startTime = _timing.CurTime;
        _expiry = _startTime + duration;
    }

    private static Color GetColorForDistance(float distance)
    {
        foreach (var (maxDistance, color) in DistanceColors)
        {
            if (distance <= maxDistance)
                return color;
        }

        return DefaultFarColor;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (Expired || _frames.Length == 0 || args.Viewport.Eye != _eye.CurrentEye)
            return;

        if (_player.LocalEntity is not { } playerUid || !_entMan.EntityExists(playerUid))
            return;

        if (!_entMan.TryGetComponent(playerUid, out TransformComponent? playerXform))
            return;

        var playerMap = _transform.GetMapCoordinates(playerUid, playerXform);

        if (playerMap.MapId != _target.MapId || playerMap.MapId == MapId.Nullspace)
            return;

        var dir = _target.Position - playerMap.Position;
        if (dir.LengthSquared() < MinDirectionLengthSq)
            return;

        var rotation = dir.ToWorldAngle() + _eye.CurrentEye.Rotation;
        var color = GetColorForDistance(dir.Length());

        var total = (_expiry - _startTime).TotalSeconds;
        var progress = total > 0
            ? Math.Clamp((_timing.CurTime - _startTime).TotalSeconds / total, 0.0, 0.9999)
            : 0.0;
        var texture = _frames[(int) (progress * _frames.Length)];

        var size = texture.Size;
        var center = args.ViewportBounds.Center;
        var offset = rotation.ToWorldVec() * ArrowOffsetRadius;
        var pos = center + new Vector2(offset.X, -offset.Y);
        var drawBox = new UIBox2(-size.X / 2f, -size.Y / 2f, size.X / 2f, size.Y / 2f);

        args.ScreenHandle.SetTransform(Matrix3Helpers.CreateTransform(pos, (float) (-rotation + Math.PI)));
        args.ScreenHandle.DrawTextureRect(texture, drawBox, color);
        args.ScreenHandle.SetTransform(Matrix3x2.Identity);
    }
}