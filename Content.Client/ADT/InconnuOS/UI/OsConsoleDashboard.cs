using System.Numerics;
using Content.Client.ADT.Arena;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.ADT.InconnuOS;
using Content.Shared.Input;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.ADT.InconnuOS.UI;

public sealed class OsConsoleDashboard : Control
{
    private static readonly Color Night = Color.FromHex("#070912");

    private readonly OsContext _context;
    private readonly ADTArenaConsoleSystem _system;
    private readonly IPlayerManager _player;
    private readonly OsToastLayer _toasts = new();
    private readonly Dictionary<ProtoId<ADTArenaGamePrototype>, int> _modes = new();
    private readonly OsArenaShelf _shelf;
    private readonly OsArenaCover _cover;
    private readonly Vector2[] _band = new Vector2[4];

    private readonly Label _user;
    private readonly Label _title;
    private readonly OsArenaChip _chip;
    private readonly RichTextLabel _description;
    private readonly Label _status;
    private readonly Label _hint;

    private readonly Button _mode;
    private readonly Button _play;
    private readonly Button _stop;

    private Color _tint = OsStyle.PanelLight;

    public event Action<OsPowerAction>? OnPowerPicked;

    public OsConsoleDashboard(OsContext context)
    {
        _context = context;
        _system = context.Entities.System<ADTArenaConsoleSystem>();
        _player = IoCManager.Resolve<IPlayerManager>();
        _system.Updated += OnConsoleUpdated;

        HorizontalExpand = true;
        VerticalExpand = true;

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(28f, 18f, 28f, 0f),
            SeparationOverride = 12,
        };

        var top = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
        };

        top.AddChild(new Label
        {
            Text = Loc.GetString("adt-arena-dashboard-brand"),
            FontOverride = OsStyle.CreateBoldFont(context.Cache, 16),
            Modulate = OsStyle.TextBright,
            HorizontalExpand = true,
        });

        _user = new Label
        {
            Modulate = OsStyle.TextDim,
            FontOverride = OsStyle.CreateFont(context.Cache, 12),
        };
        top.AddChild(_user);
        root.AddChild(top);

        _shelf = new OsArenaShelf(context)
        {
            HorizontalExpand = true,
            MinSize = new Vector2(0f, OsArenaShelf.Height),
        };
        _shelf.OnSelected += Refresh;
        root.AddChild(_shelf);

        var hero = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            VerticalExpand = true,
            SeparationOverride = 24,
        };

        var info = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 8,
        };

        _chip = new OsArenaChip(context)
        {
            HorizontalAlignment = HAlignment.Left,
        };
        info.AddChild(_chip);

        _title = new Label
        {
            FontOverride = OsStyle.CreateBoldFont(context.Cache, 30),
            Modulate = OsStyle.TextBright,
            HorizontalAlignment = HAlignment.Left,
        };
        info.AddChild(_title);

        _description = new RichTextLabel
        {
            HorizontalAlignment = HAlignment.Left,
            MaxWidth = 460f,
        };
        info.AddChild(_description);

        _status = new Label
        {
            Modulate = OsStyle.TextDim,
            FontOverride = OsStyle.CreateFont(context.Cache, 13),
            HorizontalAlignment = HAlignment.Left,
        };
        info.AddChild(_status);

        var buttons = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
            Margin = new Thickness(0f, 6f, 0f, 0f),
        };

        _mode = new Button
        {
            MinSize = new Vector2(190f, 38f),
        };
        _mode.OnPressed += _ => CycleMode();
        buttons.AddChild(_mode);

        _play = new Button
        {
            MinSize = new Vector2(170f, 38f),
        };
        _play.OnPressed += _ => Launch();
        buttons.AddChild(_play);

        _stop = new Button
        {
            Text = Loc.GetString("adt-arena-dashboard-stop"),
            MinSize = new Vector2(150f, 38f),
        };
        _stop.OnPressed += _ => _context.Send(new ADTArenaStopMessage());
        buttons.AddChild(_stop);

        info.AddChild(buttons);

        _hint = new Label
        {
            Modulate = OsStyle.TextDim,
            FontOverride = OsStyle.CreateFont(context.Cache, 12),
            HorizontalAlignment = HAlignment.Left,
        };
        info.AddChild(_hint);

        hero.AddChild(info);

        _cover = new OsArenaCover(context)
        {
            MinSize = new Vector2(250f, 190f),
            VerticalAlignment = VAlignment.Top,
        };
        hero.AddChild(_cover);

        root.AddChild(hero);

        var bottom = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            MinSize = new Vector2(0f, 46f),
        };

        bottom.AddChild(new Control
        {
            HorizontalExpand = true,
        });

        var power = new Button
        {
            Text = Loc.GetString("adt-arena-dashboard-power"),
            MinSize = new Vector2(120f, 30f),
            VerticalAlignment = VAlignment.Center,
        };
        power.OnPressed += _ => OnPowerPicked?.Invoke(OsPowerAction.Shutdown);
        bottom.AddChild(power);

        root.AddChild(bottom);

        AddChild(root);
        AddChild(_toasts);
        AddChild(new OsArenaCountdown(context));

        OnConsoleUpdated(_context.Owner);
        Refresh();
    }

    public void Toast(string text)
    {
        _toasts.Add(text, _context.Accent, _context.State.Settings.Animations);
    }

    public void StateChanged()
    {
        _user.Text = _context.State.UserName;
        Refresh();
    }

    private ADTArenaConsoleComponent? ConsoleState => _context.Entities.TryGetComponent<ADTArenaConsoleComponent>(_context.Owner, out var console) ? console : null;

    private void OnConsoleUpdated(EntityUid uid)
    {
        if (uid != _context.Owner || ConsoleState is not { } console)
            return;

        _shelf.SetConsole(console);
        Refresh();
    }

    private int SelectedMode(ProtoId<ADTArenaGamePrototype> game)
    {
        return _modes.GetValueOrDefault(game);
    }

    private void CycleMode()
    {
        if (_shelf.Selected is not { } entry || !_context.Prototypes.TryIndex(entry.Game, out var game) || game.Modes.Count < 2)
            return;

        _modes[entry.Game] = (SelectedMode(entry.Game) + 1) % game.Modes.Count;
        Refresh();
    }

    private void Launch()
    {
        if (_shelf.Selected is { Installing: false } entry)
            _context.Send(new ADTArenaLaunchMessage(entry.Game, SelectedMode(entry.Game)));
    }

    private void Refresh()
    {
        _user.Text = _context.State.UserName;

        var console = ConsoleState;
        var entry = _shelf.Selected;

        ADTArenaGamePrototype? game = null;

        if (entry != null)
            _context.Prototypes.TryIndex(entry.Value.Game, out game);

        _cover.SetGame(game, entry?.Installing ?? false);

        if (game == null)
        {
            _title.Text = Loc.GetString("adt-arena-dashboard-empty");
            _description.SetMessage(FormattedMessage.FromUnformatted(Loc.GetString("adt-arena-dashboard-empty-desc")), OsStyle.Text);
        }
        else
        {
            _title.Text = Loc.GetString(game.Name);
            _description.SetMessage(FormattedMessage.FromUnformatted(Loc.GetString(game.Description)), OsStyle.Text);
        }

        _play.Text = Loc.GetString("adt-arena-dashboard-play");
        _play.Visible = game != null;
        _play.Disabled = true;
        _mode.Visible = false;
        _stop.Visible = console?.Running != null;
        _status.Text = string.Empty;
        _hint.Text = string.Empty;
        _chip.Visible = false;

        if (console == null || entry == null || game == null)
            return;

        _chip.Visible = true;

        if (entry.Value.Installing)
        {
            _chip.Set(Loc.GetString("adt-arena-dashboard-chip-installing"), OsStyle.TextDim);
            _play.Visible = false;
            UpdateInstallStatus();
            return;
        }

        var running = console.Running == entry.Value.Game;
        var mode = running ? console.RunningMode : SelectedMode(entry.Value.Game);
        var team = _player.LocalEntity is { } local ? _system.FindHeldTeam(_context.Owner, local) : null;
        var taken = team is { } own && console.Playing.Contains(own);
        var full = running && team is { } joining && game.Teamplay && SideCount(console, joining) >= game.GetPerSide(mode);

        if (game.Modes.Count > 0)
        {
            _mode.Visible = true;
            _mode.Disabled = running || game.Modes.Count < 2;
            _mode.Text = Loc.GetString("adt-arena-dashboard-mode", ("mode", Loc.GetString(game.Modes[Math.Clamp(mode, 0, game.Modes.Count - 1)].Name)));
        }

        if (running)
        {
            _chip.Set(Loc.GetString("adt-arena-dashboard-chip-running"), OsStyle.Good);
            if (console.Scores.Count > 0)
                _status.Text = Loc.GetString("adt-arena-dashboard-running", ("score", FormatScores(console)));
        }
        else
        {
            _chip.Set(Loc.GetString("adt-arena-dashboard-chip-installed"), game.Color);
        }

        if (!console.HasPicture)
            _status.Text = Loc.GetString("adt-arena-dashboard-no-picture");

        _play.Text = Loc.GetString(running ? "adt-arena-dashboard-join" : "adt-arena-dashboard-play");
        _play.Disabled = team == null || !console.HasPicture || taken || full || (console.Running != null && !running);

        if (team == null)
            _hint.Text = Loc.GetString("adt-arena-dashboard-hint-pad");
        else if (console.Running != null && !running)
            _hint.Text = Loc.GetString("adt-arena-dashboard-hint-busy");
        else if (taken)
            _hint.Text = Loc.GetString("adt-arena-dashboard-hint-taken");
        else if (full)
            _hint.Text = Loc.GetString("adt-arena-dashboard-hint-full");
        else
            _hint.Text = Loc.GetString("adt-arena-dashboard-hint-team", ("team", ADTArenaTeams.Name(team.Value)));
    }

    private static int SideCount(ADTArenaConsoleComponent console, ADTArenaTeam team)
    {
        var side = ADTArenaTeams.Side(team);
        var count = 0;

        foreach (var playing in console.Playing)
        {
            if (ADTArenaTeams.Side(playing) == side)
                count++;
        }

        return count;
    }

    private static string FormatScores(ADTArenaConsoleComponent console)
    {
        var parts = new List<string>();

        foreach (var team in ADTArenaTeams.All)
        {
            if (console.Scores.TryGetValue(team, out var score))
                parts.Add(Loc.GetString("adt-arena-dashboard-score", ("team", ADTArenaTeams.Name(team)), ("score", score)));
        }

        return string.Join(", ", parts);
    }

    private void UpdateInstallStatus()
    {
        if (ConsoleState is not { Installing: not null } console)
            return;

        var progress = console.InstallProgress(_context.Timing.CurTime);
        _status.Text = Loc.GetString("adt-arena-dashboard-installing", ("percent", (int) (progress * 100f)));
        _cover.Progress = progress;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        var target = OsStyle.PanelLight;

        if (_shelf.Selected is { } entry && _context.Prototypes.TryIndex(entry.Game, out var game))
            target = game.Color;

        _tint = OsStyle.Mix(_tint, target, Math.Clamp(args.DeltaSeconds * 4f, 0f, 1f));

        if (_shelf.Selected is { Installing: true })
            UpdateInstallStatus();
    }

    protected override void VisibilityChanged(bool newVisible)
    {
        base.VisibilityChanged(newVisible);

        if (newVisible)
            OnConsoleUpdated(_context.Owner);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var size = (Vector2) PixelSize;
        var scale = UIScale;
        const int steps = 24;

        for (var i = 0; i < steps; i++)
        {
            var t = i / (float) (steps - 1);
            var color = OsStyle.Mix(OsStyle.Mix(Night, _tint, 0.5f), Night, t);
            var y0 = size.Y * i / steps;
            var y1 = size.Y * (i + 1) / steps;
            handle.DrawRect(new UIBox2(0f, y0, size.X, y1 + 1f), color);
        }

        var time = (float) _context.Timing.RealTime.TotalSeconds;

        for (var i = 0; i < 3; i++)
        {
            var offset = (time * 12f * scale + i * size.X / 3f) % (size.X * 1.4f) - size.X * 0.2f;
            var width = (60f + i * 40f) * scale;
            var top = new Vector2(offset, 0f);
            var bottom = new Vector2(offset - size.Y * 0.6f, size.Y);

            _band[0] = top;
            _band[1] = top + new Vector2(width, 0f);
            _band[2] = bottom + new Vector2(width, 0f);
            _band[3] = bottom;

            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _band, Color.White.WithAlpha(0.025f));
        }

        handle.DrawRect(new UIBox2(0f, size.Y - 46f * scale, size.X, size.Y), Color.Black.WithAlpha(0.35f));
        handle.DrawRect(new UIBox2(0f, size.Y - 46f * scale, size.X, size.Y - 45f * scale), _tint.WithAlpha(0.6f));

        base.Draw(handle);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        base.ArrangeOverride(finalSize);
        _toasts.Arrange(new UIBox2(Vector2.Zero, finalSize));
        return finalSize;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            _system.Updated -= OnConsoleUpdated;
    }
}

public sealed class OsArenaCountdown : Control
{
    private readonly OsContext _context;
    private readonly Font _number;
    private readonly Font _title;

    public OsArenaCountdown(OsContext context)
    {
        _context = context;
        _number = OsStyle.CreateBoldFont(context.Cache, 96);
        _title = OsStyle.CreateBoldFont(context.Cache, 20);

        HorizontalExpand = true;
        VerticalExpand = true;
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (!_context.Entities.TryGetComponent<ADTArenaConsoleComponent>(_context.Owner, out var console) || console.StartAt is not { } startAt)
            return;

        var left = (startAt - _context.Timing.CurTime).TotalSeconds;

        if (left <= 0)
            return;

        var size = (Vector2) PixelSize;
        var scale = UIScale;
        var center = size / 2f;
        var number = ((int) Math.Ceiling(left)).ToString();
        var phase = (float) (left - Math.Floor(left));
        var color = OsStyle.Mix(Color.White, _context.Accent, 1f - phase);

        handle.DrawRect(new UIBox2(Vector2.Zero, size), Color.Black.WithAlpha(0.7f));

        if (console.Running is { } running && _context.Prototypes.TryIndex(running, out var game))
        {
            var title = Loc.GetString(game.Name);
            var titleSize = handle.GetDimensions(_title, title, scale);
            handle.DrawString(_title, new Vector2(center.X - titleSize.X / 2f, center.Y - 110f * scale), title, scale, game.Color);
        }

        var numberScale = scale * (1f + phase * 0.4f);
        var numberSize = handle.GetDimensions(_number, number, numberScale);
        handle.DrawString(_number, center - numberSize / 2f, number, numberScale, color.WithAlpha(0.4f + 0.6f * phase));
    }
}

public sealed class OsArenaChip : Control
{
    private readonly Label _label;
    private Color _color = Color.White;

    public OsArenaChip(OsContext context)
    {
        _label = new Label
        {
            FontOverride = OsStyle.CreateBoldFont(context.Cache, 11),
            Margin = new Thickness(10f, 3f, 10f, 3f),
        };

        AddChild(_label);
    }

    public void Set(string text, Color color)
    {
        _label.Text = text;
        _color = color;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var box = UIBox2.FromDimensions(Vector2.Zero, PixelSize);
        OsDraw.RoundedRect(handle, box, box.Height / 2f, _color.WithAlpha(0.3f));

        base.Draw(handle);
    }
}

public sealed class OsArenaCover : Control
{
    private static readonly SpriteSpecifier Disc = new SpriteSpecifier.Rsi(new ResPath("/Textures/Objects/Misc/cd.rsi"), "icon");

    private readonly OsContext _context;
    private readonly SpriteSystem _sprites;
    private readonly Font _name;

    private ADTArenaGamePrototype? _game;
    private bool _installing;

    public float Progress;

    public OsArenaCover(OsContext context)
    {
        _context = context;
        _sprites = context.Entities.System<SpriteSystem>();
        _name = OsStyle.CreateBoldFont(context.Cache, 15);
    }

    public void SetGame(ADTArenaGamePrototype? game, bool installing)
    {
        _game = game;
        _installing = installing;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var scale = UIScale;
        var box = UIBox2.FromDimensions(Vector2.Zero, PixelSize);
        var radius = 16f * scale;
        var color = _game?.Color ?? OsStyle.PanelLight;
        var time = (float) _context.Timing.RealTime.TotalSeconds;

        OsDraw.Shadow(handle, box, radius, 12f * scale, 0.6f);
        OsDraw.RoundedRect(handle, box, radius, OsStyle.Mix(color, Color.Black, 0.55f));
        OsDraw.RoundedRect(handle, new UIBox2(box.Left, box.Top, box.Right, box.Top + box.Height * 0.7f), radius, OsStyle.Mix(color, Color.Black, 0.15f));

        for (var i = 0; i < 5; i++)
        {
            var y = box.Top + box.Height * 0.7f * (i + 1) / 6f;
            handle.DrawRect(new UIBox2(box.Left + radius, y, box.Right - radius, y + 1f * scale), Color.White.WithAlpha(0.05f));
        }

        var bob = MathF.Sin(time * 1.6f) * 4f * scale;
        var icon = Math.Min(box.Width, box.Height * 0.7f) * 0.7f;
        var center = new Vector2(box.Center.X, box.Top + box.Height * 0.35f + bob);
        var iconBox = UIBox2.FromDimensions(center - new Vector2(icon / 2f), new Vector2(icon, icon));
        var texture = _sprites.Frame0(_game?.Icon ?? Disc);

        handle.DrawTextureRect(texture, iconBox, _game == null || _installing ? Color.White.WithAlpha(0.45f) : Color.White);

        if (_installing)
        {
            var bar = new UIBox2(box.Left + 18f * scale, box.Bottom - 26f * scale, box.Right - 18f * scale, box.Bottom - 18f * scale);
            OsDraw.RoundedRect(handle, bar, 4f * scale, Color.White.WithAlpha(0.2f));
            OsDraw.RoundedRect(handle, new UIBox2(bar.Left, bar.Top, bar.Left + bar.Width * Progress, bar.Bottom), 4f * scale, Color.White);
            return;
        }

        if (_game == null)
            return;

        var name = Loc.GetString(_game.Name);
        var size = handle.GetDimensions(_name, name, scale);
        handle.DrawString(_name, new Vector2(box.Center.X - size.X / 2f, box.Bottom - box.Height * 0.15f - size.Y / 2f), name, scale, Color.White);
    }
}

public sealed class OsArenaShelf : Control
{
    public const float Height = 168f;

    private const float TileSize = 130f;
    private const float Gap = 16f;
    private const float Small = 0.8f;
    private const float Arrow = 22f;

    private readonly OsContext _context;
    private readonly SpriteSystem _sprites;
    private readonly Font _name;
    private readonly Font _arrow;

    private readonly List<OsArenaShelfEntry> _entries = new();
    private readonly List<float> _scales = new();

    private ADTArenaConsoleComponent? _console;
    private int _selected;
    private float _scroll;
    private float _target;

    public event Action? OnSelected;

    public OsArenaShelf(OsContext context)
    {
        _context = context;
        _sprites = context.Entities.System<SpriteSystem>();
        _name = OsStyle.CreateBoldFont(context.Cache, 13);
        _arrow = OsStyle.CreateBoldFont(context.Cache, 20);

        MouseFilter = MouseFilterMode.Stop;
        CanKeyboardFocus = true;
        KeyboardFocusOnClick = true;
    }

    public OsArenaShelfEntry? Selected => _selected < _entries.Count ? _entries[_selected] : null;

    public void SetConsole(ADTArenaConsoleComponent console)
    {
        var previous = Selected?.Game;

        _console = console;
        _entries.Clear();

        foreach (var game in console.Installed)
        {
            _entries.Add(new OsArenaShelfEntry(game, false));
        }

        if (console.Installing is { } installing)
            _entries.Add(new OsArenaShelfEntry(installing, true));

        while (_scales.Count < _entries.Count)
        {
            _scales.Add(Small);
        }

        _selected = 0;

        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Game == previous)
                _selected = i;
        }

        UpdateTarget();
    }

    private void Select(int index)
    {
        if (_entries.Count == 0)
            return;

        _selected = Math.Clamp(index, 0, _entries.Count - 1);
        UpdateTarget();
        OnSelected?.Invoke();
    }

    private void UpdateTarget()
    {
        var left = Arrow + _selected * (TileSize * Small + Gap);
        var right = left + TileSize + Gap + Arrow;
        var width = PixelWidth / Math.Max(UIScale, 0.01f);

        if (width <= 0f)
            return;

        if (left - _target < Arrow)
            _target = left - Arrow;
        else if (right - _target > width)
            _target = right - width;

        _target = Math.Max(0f, _target);
    }

    protected override void Resized()
    {
        base.Resized();
        UpdateTarget();
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);

        if (args.Delta.Y == 0f)
            return;

        Select(_selected - Math.Sign(args.Delta.Y));
        args.Handle();
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Handled)
            return;

        if (args.Function == EngineKeyFunctions.UIClick)
        {
            var scale = UIScale;
            var position = args.RelativePixelPosition.X;

            if (position < Arrow * scale)
            {
                Select(_selected - 1);
                args.Handle();
                return;
            }

            if (position > PixelWidth - Arrow * scale)
            {
                Select(_selected + 1);
                args.Handle();
                return;
            }

            var x = (Arrow - _scroll) * scale;

            for (var i = 0; i < _entries.Count; i++)
            {
                var width = TileSize * _scales[i] * scale;

                if (position >= x && position <= x + width)
                {
                    Select(i);
                    args.Handle();
                    return;
                }

                x += width + Gap * scale;
            }

            return;
        }

        if (args.Function == ContentKeyFunctions.ArcadeLeft || args.Function == EngineKeyFunctions.MoveLeft)
        {
            Select(_selected - 1);
            args.Handle();
        }
        else if (args.Function == ContentKeyFunctions.ArcadeRight || args.Function == EngineKeyFunctions.MoveRight)
        {
            Select(_selected + 1);
            args.Handle();
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        var blend = Math.Clamp(args.DeltaSeconds * 10f, 0f, 1f);

        for (var i = 0; i < _entries.Count; i++)
        {
            _scales[i] += ((i == _selected ? 1f : Small) - _scales[i]) * blend;
        }

        _scroll += (_target - _scroll) * blend;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var scale = UIScale;
        var x = (Arrow - _scroll) * scale;
        var top = 4f * scale;
        var now = _context.Timing.CurTime;

        if (_entries.Count == 0)
        {
            var box = UIBox2.FromDimensions(new Vector2(x, top), new Vector2(TileSize * Small * scale, TileSize * Small * scale));
            OsDraw.RoundedRect(handle, box, 14f * scale, Color.White.WithAlpha(0.06f));
            return;
        }

        var contentRight = x;

        for (var i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            var tile = TileSize * _scales[i] * scale;
            var box = UIBox2.FromDimensions(new Vector2(x, top + (TileSize * scale - tile) / 2f), new Vector2(tile, tile));
            var selected = i == _selected;

            _context.Prototypes.TryIndex(entry.Game, out var game);

            var color = game?.Color ?? OsStyle.PanelLight;

            if (entry.Installing)
                color = OsStyle.Mix(color, Color.Black, 0.6f);

            if (selected)
            {
                OsDraw.Shadow(handle, box, 14f * scale, 10f * scale, 0.6f);
                OsDraw.RoundedRect(handle, OsDraw.Shrink(box, -3f * scale), 17f * scale, Color.White);
            }

            OsDraw.RoundedRect(handle, box, 14f * scale, OsStyle.Mix(color, Color.Black, 0.35f));
            OsDraw.RoundedRect(handle, new UIBox2(box.Left, box.Top, box.Right, box.Top + tile * 0.62f), 14f * scale, color);

            if (game != null)
            {
                var icon = tile * 0.56f;
                var center = new Vector2(box.Center.X, box.Top + tile * 0.4f);
                var iconBox = UIBox2.FromDimensions(center - new Vector2(icon / 2f), new Vector2(icon, icon));
                handle.DrawTextureRect(_sprites.Frame0(game.Icon), iconBox, entry.Installing ? Color.White.WithAlpha(0.45f) : Color.White);
            }

            if (entry.Installing && _console != null)
            {
                var progress = _console.InstallProgress(now);
                var bar = new UIBox2(box.Left + 12f * scale, box.Bottom - 20f * scale, box.Right - 12f * scale, box.Bottom - 14f * scale);
                OsDraw.RoundedRect(handle, bar, 3f * scale, Color.White.WithAlpha(0.2f));
                OsDraw.RoundedRect(handle, new UIBox2(bar.Left, bar.Top, bar.Left + bar.Width * progress, bar.Bottom), 3f * scale, Color.White);
            }

            if (selected && game != null)
                handle.DrawString(_name, new Vector2(box.Left + 2f * scale, top + TileSize * scale + 8f * scale), Loc.GetString(game.Name), scale, Color.White);

            x += tile + Gap * scale;
            contentRight = x;
        }

        var middle = top + TileSize * scale / 2f;

        if (_scroll > 1f || _selected > 0)
            DrawArrow(handle, "‹", Arrow * scale / 2f, middle, scale, _selected > 0);

        if (contentRight > PixelWidth || _selected < _entries.Count - 1)
            DrawArrow(handle, "›", PixelWidth - Arrow * scale / 2f, middle, scale, _selected < _entries.Count - 1);
    }

    private void DrawArrow(DrawingHandleScreen handle, string glyph, float x, float y, float scale, bool active)
    {
        var size = handle.GetDimensions(_arrow, glyph, scale);
        handle.DrawCircle(new Vector2(x, y), 11f * scale, Color.Black.WithAlpha(0.45f));
        handle.DrawString(_arrow, new Vector2(x - size.X / 2f, y - size.Y / 2f - 1f * scale), glyph, scale, active ? Color.White : Color.White.WithAlpha(0.3f));
    }
}

public readonly record struct OsArenaShelfEntry(ProtoId<ADTArenaGamePrototype> Game, bool Installing);
