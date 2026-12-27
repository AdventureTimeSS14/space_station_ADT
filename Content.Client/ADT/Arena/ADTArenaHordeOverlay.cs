using System.Numerics;
using Content.Client.ADT.InconnuOS.UI;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaHordeOverlay : Overlay
{
    private static readonly Color BarBack = Color.FromHex("#0b0e14cc");
    private static readonly Color BarFill = Color.FromHex("#4f8fff");
    private static readonly Color BarEdge = Color.FromHex("#9cc2ff");
    private static readonly Color ReviveFill = Color.FromHex("#7ad17a");
    private static readonly Color Plate = Color.FromHex("#0b0e14cc");

    private readonly IEntityManager _entities;
    private readonly IPlayerManager _player;
    private readonly IUserInterfaceManager _ui;
    private readonly Font _levelFont;
    private readonly Font _downFont;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public ADTArenaHordeOverlay(IEntityManager entities, IPlayerManager player, IResourceCache cache, IUserInterfaceManager ui)
    {
        _entities = entities;
        _player = player;
        _ui = ui;
        _levelFont = OsStyle.CreateBoldFont(cache, 12);
        _downFont = OsStyle.CreateBoldFont(cache, 18);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _player.LocalEntity is { } local && _entities.HasComponent<ADTArenaHordeSurvivorComponent>(local);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } local || !_entities.TryGetComponent<ADTArenaHordeSurvivorComponent>(local, out var survivor))
            return;

        var handle = args.ScreenHandle;
        var scale = _ui.RootControl.UIScale;
        var bounds = args.ViewportBounds;

        var bar = new UIBox2(bounds.Left, bounds.Top, bounds.Right, bounds.Top + 7f * scale);
        var fill = survivor.XpNext > 0 ? Math.Clamp(survivor.Xp / (float) survivor.XpNext, 0f, 1f) : 0f;

        handle.DrawRect(bar, BarBack);
        handle.DrawRect(new UIBox2(bar.Left, bar.Top, bar.Left + bar.Width * fill, bar.Bottom), BarFill);
        handle.DrawRect(new UIBox2(bar.Left, bar.Bottom - 1f * scale, bar.Right, bar.Bottom), BarEdge);

        var level = Loc.GetString("adt-arena-horde-hud-level", ("level", survivor.Level));
        var levelSize = handle.GetDimensions(_levelFont, level, scale);
        var levelPos = new Vector2(bar.Right - levelSize.X - 10f * scale, bar.Bottom + 4f * scale);

        handle.DrawRect(new UIBox2(levelPos.X - 6f * scale, levelPos.Y - 2f * scale, levelPos.X + levelSize.X + 6f * scale, levelPos.Y + levelSize.Y + 2f * scale), Plate);
        handle.DrawString(_levelFont, levelPos, level, scale, Color.White);

        if (!survivor.Downed)
            return;

        var text = Loc.GetString("adt-arena-horde-hud-downed");
        var size = handle.GetDimensions(_downFont, text, scale);
        var center = bounds.Left + bounds.Width / 2f;
        var top = bounds.Top + bounds.Height * 0.62f;
        var box = new UIBox2(center - size.X / 2f - 16f * scale, top - 8f * scale, center + size.X / 2f + 16f * scale, top + size.Y + 18f * scale);

        handle.DrawRect(box, Plate);
        handle.DrawString(_downFont, new Vector2(center - size.X / 2f, top), text, scale, Color.White);

        var progress = survivor.ReviveTime > 0f ? Math.Clamp(survivor.ReviveProgress / survivor.ReviveTime, 0f, 1f) : 0f;
        var track = new UIBox2(box.Left + 10f * scale, box.Bottom - 9f * scale, box.Right - 10f * scale, box.Bottom - 5f * scale);

        handle.DrawRect(track, BarBack);
        handle.DrawRect(new UIBox2(track.Left, track.Top, track.Left + track.Width * progress, track.Bottom), ReviveFill);
    }
}
