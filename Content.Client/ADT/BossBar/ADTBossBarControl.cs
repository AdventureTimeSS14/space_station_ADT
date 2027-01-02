using System.Numerics;
using Content.Shared.ADT.BossBar;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.ADT.BossBar;

public sealed class ADTBossBarControl : Control
{
    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const float DrainSpeed = 0.15f;
    private const float PulseSpeed = 8f;

    private readonly ADTBossBarComponent _bar;
    private readonly List<Piece> _pieces = new();

    private Dictionary<int, TimeSpan> _marks = new();
    private float _health;
    private float _shownHealth;

    public ADTBossBarControl(ADTBossBarComponent bar, float health)
    {
        IoCManager.InjectDependencies(this);

        _bar = bar;
        _health = health;
        _shownHealth = health;

        AddPiece("head", 0, bar.HeadWidth);

        for (var i = 0; i < bar.Segments; i++)
        {
            AddPiece("segment", bar.HeadWidth + i * (bar.SegmentWidth - bar.Overlap), bar.SegmentWidth);
        }

        var last = _pieces[^1];
        SetSize = new Vector2(last.Offset + last.Width, last.Empty.Height) * bar.Scale;
        HorizontalAlignment = HAlignment.Center;
    }

    public void SetState(float health, Dictionary<int, TimeSpan> marks)
    {
        _health = health;
        _shownHealth = Math.Max(_shownHealth, health);
        _marks = marks;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_shownHealth > _health)
            _shownHealth = Math.Max(_health, _shownHealth - DrainSpeed * args.DeltaSeconds);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var pulse = 0.65f + 0.35f * MathF.Sin((float) _timing.RealTime.TotalSeconds * PulseSpeed);

        for (var i = _pieces.Count - 1; i >= 0; i--)
        {
            var piece = _pieces[i];
            var fill = Math.Clamp(_health * _pieces.Count - i, 0f, 1f);
            var shown = Math.Clamp(_shownHealth * _pieces.Count - i, 0f, 1f);

            DrawPart(handle, piece, piece.Empty, shown, 1f, Color.White);
            DrawPart(handle, piece, piece.Hurt, fill, shown, Color.White);
            DrawPart(handle, piece, piece.Full, 0f, fill, Color.White);

            if (_marks.TryGetValue(i, out var until) && _timing.CurTime < until)
                DrawPart(handle, piece, piece.Mark, 0f, 1f, Color.White.WithAlpha(pulse));
        }
    }

    private void DrawPart(DrawingHandleScreen handle, Piece piece, Texture texture, float from, float to, Color color)
    {
        var left = MathF.Round(piece.Width * from);
        var right = MathF.Round(piece.Width * to);

        if (right <= left)
            return;

        var scale = _bar.Scale * UIScale;
        var region = new UIBox2(left, 0f, right, texture.Height);
        var rect = new UIBox2((piece.Offset + left) * scale, 0f, (piece.Offset + right) * scale, texture.Height * scale);

        handle.DrawTextureRectRegion(texture, rect, region, color);
    }

    private void AddPiece(string name, int offset, int width)
    {
        _pieces.Add(new Piece(
            offset,
            width,
            GetTexture($"{name}-empty"),
            GetTexture($"{name}-full"),
            GetTexture($"{name}-hurt"),
            GetTexture($"{name}-mark")));
    }

    private Texture GetTexture(string state)
    {
        return _entity.System<SpriteSystem>().Frame0(new SpriteSpecifier.Rsi(_bar.Sprite, state));
    }

    private readonly record struct Piece(int Offset, int Width, Texture Empty, Texture Full, Texture Hurt, Texture Mark);
}
