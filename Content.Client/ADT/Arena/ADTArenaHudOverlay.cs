using System.Numerics;
using Content.Client.ADT.InconnuOS.UI;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaHudOverlay : Overlay
{
    private static readonly Color Plate = Color.FromHex("#0b0e14cc");

    private readonly IEntityManager _entities;
    private readonly IPlayerManager _player;
    private readonly IUserInterfaceManager _ui;
    private readonly Font _scoreFont;
    private readonly Font _infoFont;
    private readonly Font _bannerFont;
    private readonly List<(string Text, Color Color)> _scores = new();

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public ADTArenaHudOverlay(IEntityManager entities, IPlayerManager player, IResourceCache cache, IUserInterfaceManager ui)
    {
        _entities = entities;
        _player = player;
        _ui = ui;
        _scoreFont = OsStyle.CreateBoldFont(cache, 26);
        _infoFont = OsStyle.CreateFont(cache, 12);
        _bannerFont = OsStyle.CreateBoldFont(cache, 32);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _player.LocalEntity is { } local && _entities.HasComponent<ADTArenaAvatarComponent>(local);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } local || !_entities.TryGetComponent<ADTArenaAvatarComponent>(local, out var player))
            return;

        var handle = args.ScreenHandle;
        var scale = _ui.RootControl.UIScale;
        var width = args.ViewportBounds.Width;
        var top = args.ViewportBounds.Top + 14f * scale;
        var center = args.ViewportBounds.Left + width / 2f;

        _scores.Clear();

        foreach (var team in player.Teamplay ? ADTArenaTeams.Sides : ADTArenaTeams.All)
        {
            if (player.Scores.TryGetValue(team, out var score))
                _scores.Add((score.ToString(), ADTArenaTeams.GetColor(team)));
        }

        var separator = " : ";
        var separatorWidth = handle.GetDimensions(_scoreFont, separator, scale).X;
        var height = handle.GetDimensions(_scoreFont, "0", scale).Y;
        var total = 0f;

        foreach (var (text, _) in _scores)
        {
            total += handle.GetDimensions(_scoreFont, text, scale).X;
        }

        total += Math.Max(0, _scores.Count - 1) * separatorWidth;

        var plate = new UIBox2(center - total / 2f - 18f * scale, top - 6f * scale, center + total / 2f + 18f * scale, top + height + 6f * scale);
        handle.DrawRect(plate, Plate);

        var x = center - total / 2f;
        var stripe = _scores.Count > 0 ? plate.Width / _scores.Count : 0f;

        for (var i = 0; i < _scores.Count; i++)
        {
            var (text, color) = _scores[i];

            handle.DrawRect(new UIBox2(plate.Left + stripe * i, plate.Bottom - 3f * scale, plate.Left + stripe * (i + 1), plate.Bottom), color);

            if (i > 0)
            {
                handle.DrawString(_scoreFont, new Vector2(x, top), separator, scale, Color.White);
                x += separatorWidth;
            }

            handle.DrawString(_scoreFont, new Vector2(x, top), text, scale, color);
            x += handle.GetDimensions(_scoreFont, text, scale).X;
        }

        var y = plate.Bottom + 8f * scale;

        if (player.WinScore > 0)
            y = DrawCentered(handle, _infoFont, Loc.GetString("adt-arena-hud-win-score", ("score", player.WinScore)), center, y, scale, OsStyle.TextDim);

        foreach (var line in player.Info.Split('\n'))
        {
            if (line.Length > 0)
                y = DrawCentered(handle, _infoFont, line, center, y, scale, OsStyle.Text);
        }

        if (player.Banner.Length == 0)
            return;

        var bannerSize = handle.GetDimensions(_bannerFont, player.Banner, scale);
        var bannerY = args.ViewportBounds.Top + args.ViewportBounds.Height * 0.35f;
        var bannerBox = new UIBox2(center - bannerSize.X / 2f - 24f * scale, bannerY - 10f * scale, center + bannerSize.X / 2f + 24f * scale, bannerY + bannerSize.Y + 10f * scale);
        handle.DrawRect(bannerBox, Plate);
        handle.DrawString(_bannerFont, new Vector2(center - bannerSize.X / 2f, bannerY), player.Banner, scale, Color.White);
    }

    private static float DrawCentered(DrawingHandleScreen handle, Font font, string text, float center, float y, float scale, Color color)
    {
        var size = handle.GetDimensions(font, text, scale);
        handle.DrawString(font, new Vector2(center - size.X / 2f, y), text, scale, color);
        return y + size.Y + 2f * scale;
    }
}
