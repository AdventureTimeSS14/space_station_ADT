using System.IO;
using Content.Client.ADT.Arena.Delta.Engine;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Robust.Client.Audio;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.ContentPack;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaDeltaView
{
    public DeltaGame? Game;
    public readonly DeltaRenderer Renderer = new();
    public OwnedTexture? Texture;
    public readonly Rgba32[] Pixels = new Rgba32[DeltaRenderer.Width * DeltaRenderer.Height];
    public readonly List<byte> Log = new();
    public readonly List<byte> Pending = new();
    public int PendingStart;
    public int Run = -1;
    public int Simulated;
    public bool Synced;
    public bool WasPilot;
    public bool Audible;
    public bool Rendered;
    public TimeSpan RequestedAt;
    public TimeSpan LastReceived;
    public TimeSpan LastUsed;
    public float Accumulator;
    public float MouseTurn;
    public string? Error;

    public int Logged => Log.Count / ADTArenaDelta.CommandSize;
}

public struct ADTArenaDeltaInput
{
    public bool Forward;
    public bool Back;
    public bool StrafeLeft;
    public bool StrafeRight;
    public bool TurnLeft;
    public bool TurnRight;
    public bool Fire;
    public bool Use;
    public int Slot;
    public bool NextWeapon;
    public float MouseTurn;
    public float EdgeTurn;
}

public sealed class ADTArenaDeltaSystem : EntitySystem
{
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioSystem _audio = default!;

    private const int FastForwardThreshold = 70;
    private const int FastForwardBudget = 1400;
    private const int MaxSoundsPerTic = 6;
    private const int TurnSpeed = 1100;
    private const float MaxMouseTurn = 12000f;

    private static readonly TimeSpan ViewTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SyncRetry = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(5);

    private readonly Dictionary<string, DeltaAssets?> _assets = new();
    private readonly Dictionary<EntityUid, ADTArenaDeltaView> _views = new();
    private readonly List<EntityUid> _stale = new();
    private readonly byte[] _command = new byte[ADTArenaDelta.CommandSize];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<ADTArenaDeltaInputEvent>(OnInputEvent);
        SubscribeLocalEvent<ADTArenaDeltaComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<ADTArenaDeltaComponent, ComponentShutdown>(OnShutdown);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        foreach (var view in _views.Values)
        {
            view.Texture?.Dispose();
        }

        _views.Clear();
    }

    private DeltaAssets? GetAssets(string path)
    {
        if (_assets.TryGetValue(path, out var cached))
            return cached;

        DeltaAssets? assets = null;

        try
        {
            using var stream = _resources.ContentFileRead(new ResPath(path));
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            assets = new DeltaAssets(new DeltaWad(memory.ToArray()));
        }
        catch (Exception e)
        {
            Log.Error($"Не удалось загрузить {path} для Кода Дельта: {e.Message}");
        }

        _assets[path] = assets;
        return assets;
    }

    public ADTArenaDeltaView GetView(Entity<ADTArenaDeltaComponent> console)
    {
        if (!_views.TryGetValue(console, out var view))
        {
            view = new ADTArenaDeltaView();
            _views[console] = view;
        }

        view.LastUsed = _timing.RealTime;

        if (view.Run != console.Comp.Run)
            Reset(console, view, true);

        return view;
    }

    private void Reset(Entity<ADTArenaDeltaComponent> console, ADTArenaDeltaView view, bool request)
    {
        view.Run = console.Comp.Run;
        view.Log.Clear();
        view.Pending.Clear();
        view.PendingStart = 0;
        view.Simulated = 0;
        view.Synced = false;
        view.Accumulator = 0;
        view.Game = null;
        view.Error = null;

        if (GetAssets(console.Comp.Wad) is not { } assets || console.Comp.Maps.Count == 0)
        {
            view.Error = "adt-arena-delta-error";
            return;
        }

        try
        {
            view.Game = new DeltaGame(assets, console.Comp.Maps.ToArray(), console.Comp.Skill, (uint) console.Comp.Seed);
        }
        catch (Exception e)
        {
            Log.Error($"Код Дельта не запустился: {e.Message}");
            view.Error = "adt-arena-delta-error";
            return;
        }

        if (request)
            RequestSync(console, view);
    }

    private void RequestSync(EntityUid console, ADTArenaDeltaView view)
    {
        view.RequestedAt = _timing.RealTime;
        RaiseNetworkEvent(new ADTArenaDeltaSyncRequestEvent(GetNetEntity(console), view.Run));
    }

    private void OnState(Entity<ADTArenaDeltaComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_views.TryGetValue(ent, out var view) && view.Run != ent.Comp.Run)
            Reset(ent, view, true);
    }

    private void OnShutdown(Entity<ADTArenaDeltaComponent> ent, ref ComponentShutdown args)
    {
        if (_views.Remove(ent, out var view))
            view.Texture?.Dispose();
    }

    private void OnInputEvent(ADTArenaDeltaInputEvent ev)
    {
        var console = GetEntity(ev.Console);

        if (!_views.TryGetValue(console, out var view) || !TryComp<ADTArenaDeltaComponent>(console, out var comp))
            return;

        if (ev.Run != view.Run)
        {
            if (ev.Run != comp.Run)
                return;

            Reset((console, comp), view, false);
        }

        view.LastReceived = _timing.RealTime;

        var count = ev.Commands.Length / ADTArenaDelta.CommandSize;

        if (ev.Start == 0 && count < view.Logged)
            Reset((console, comp), view, false);

        var logged = view.Logged;

        if (ev.Start > logged)
        {
            RequestSync(console, view);
            return;
        }

        var skip = logged - ev.Start;

        if (skip < count)
        {
            var start = skip * ADTArenaDelta.CommandSize;
            var end = count * ADTArenaDelta.CommandSize;

            for (var i = start; i < end; i++)
            {
                view.Log.Add(ev.Commands[i]);
            }
        }

        if (ev.Start != 0)
            return;

        view.Synced = true;
        view.Pending.Clear();
        view.PendingStart = view.Logged;
    }

    public bool IsPilot(ADTArenaDeltaComponent comp)
    {
        return _player.LocalEntity is { } local && comp.Pilot == local;
    }

    public bool IsPlayer(ADTArenaDeltaComponent comp)
    {
        return _player.LocalEntity is { } local && comp.Players.Contains(local);
    }

    public ADTArenaDeltaInputMessage? PilotStep(Entity<ADTArenaDeltaComponent> console, ADTArenaDeltaInput input, float frameTime)
    {
        if (!IsPilot(console.Comp))
            return null;

        var view = GetView(console);

        if (!view.WasPilot)
        {
            view.WasPilot = true;
            view.Synced = false;
            RequestSync(console, view);
        }

        if (view.Game is not { } game || !view.Synced || view.Simulated < view.Logged)
        {
            view.Accumulator = 0;
            view.MouseTurn = 0;
            return null;
        }

        view.Accumulator = Math.Min(view.Accumulator + frameTime, 0.25f);
        view.MouseTurn += input.MouseTurn;

        const float period = 1f / ADTArenaDelta.TicRate;
        var buffer = new byte[ADTArenaDelta.CommandSize];

        while (view.Accumulator >= period)
        {
            view.Accumulator -= period;

            var mouse = Math.Clamp(MathF.Round(view.MouseTurn), -MaxMouseTurn, MaxMouseTurn);
            view.MouseTurn -= mouse;

            var cmd = BuildCommand(game, input, (int) mouse);
            cmd.Write(buffer, 0);
            view.Log.AddRange(buffer);
            view.Pending.AddRange(buffer);

            input.NextWeapon = false;
            input.Slot = 0;
        }

        if (view.Pending.Count == 0)
            return null;

        var message = new ADTArenaDeltaInputMessage(view.Run, view.PendingStart, view.Pending.ToArray());
        view.Pending.Clear();
        view.PendingStart = view.Logged;
        return message;
    }

    private static DeltaCommand BuildCommand(DeltaGame game, ADTArenaDeltaInput input, int mouse)
    {
        var keys = (input.TurnLeft ? TurnSpeed : 0) - (input.TurnRight ? TurnSpeed : 0);
        var turn = keys + (int) MathF.Round(input.EdgeTurn) + mouse;

        var cmd = new DeltaCommand
        {
            Forward = (sbyte) ((input.Forward ? 50 : 0) - (input.Back ? 50 : 0)),
            Side = (sbyte) ((input.StrafeRight ? 40 : 0) - (input.StrafeLeft ? 40 : 0)),
            Turn = (short) Math.Clamp(turn, short.MinValue, short.MaxValue),
        };

        if (input.Fire)
            cmd.Buttons |= DeltaCommand.Attack;

        if (input.Use)
            cmd.Buttons |= DeltaCommand.Use;

        var slot = input.Slot;

        if (slot == 0 && input.NextWeapon)
            slot = NextSlot(game.Player);

        if (slot > 0)
            cmd.Buttons |= (byte) (DeltaCommand.Change | (slot << 3));

        return cmd;
    }

    private static int NextSlot(DeltaPlayer player)
    {
        var order = new[]
        {
            DeltaWeapon.Fist,
            DeltaWeapon.Chainsaw,
            DeltaWeapon.Pistol,
            DeltaWeapon.Shotgun,
            DeltaWeapon.SuperShotgun,
            DeltaWeapon.Chaingun,
            DeltaWeapon.Missile,
            DeltaWeapon.Plasma,
            DeltaWeapon.Bfg,
        };

        var current = Array.IndexOf(order, player.PendingWeapon ?? player.ReadyWeapon);

        for (var i = 1; i <= order.Length; i++)
        {
            var weapon = order[(current + i) % order.Length];

            if (player.Weapons[(int) weapon] && weapon != player.ReadyWeapon)
                return SlotOf(weapon);
        }

        return 0;
    }

    private static int SlotOf(DeltaWeapon weapon)
    {
        return weapon switch
        {
            DeltaWeapon.Fist or DeltaWeapon.Chainsaw => 1,
            DeltaWeapon.Pistol => 2,
            DeltaWeapon.Shotgun or DeltaWeapon.SuperShotgun => 3,
            DeltaWeapon.Chaingun => 4,
            DeltaWeapon.Missile => 5,
            DeltaWeapon.Plasma => 6,
            _ => 7,
        };
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.RealTime;

        foreach (var (uid, view) in _views)
        {
            if (now - view.LastUsed > ViewTimeout || !TryComp<ADTArenaDeltaComponent>(uid, out var comp))
            {
                _stale.Add(uid);
                continue;
            }

            if (view.WasPilot && !IsPilot(comp))
            {
                view.WasPilot = false;
                Reset((uid, comp), view, true);
            }

            try
            {
                Step((uid, comp), view, now);
            }
            catch (Exception e)
            {
                Log.Error($"Код Дельта упал на тике {view.Simulated}: {e}");
                view.Game = null;
                view.Error = "adt-arena-delta-error";
            }
        }

        foreach (var uid in _stale)
        {
            if (_views.Remove(uid, out var view))
                view.Texture?.Dispose();
        }

        _stale.Clear();
    }

    private void Step(Entity<ADTArenaDeltaComponent> console, ADTArenaDeltaView view, TimeSpan now)
    {
        if (view.Game is not { } game)
            return;

        if (!view.Synced && now - view.RequestedAt > SyncRetry)
            RequestSync(console, view);

        var silent = now - view.LastReceived > SilenceLimit && now - view.RequestedAt > SilenceLimit;

        if (view.Synced && silent && console.Comp.Pilot != null && !IsPilot(console.Comp))
            RequestSync(console, view);

        var behind = view.Logged - view.Simulated;
        var live = behind <= FastForwardThreshold;
        var budget = live ? behind : Math.Min(behind, FastForwardBudget);
        var buffer = view.Log;
        var ticked = false;

        for (var i = 0; i < budget; i++)
        {
            var offset = view.Simulated * ADTArenaDelta.CommandSize;

            for (var b = 0; b < _command.Length; b++)
            {
                _command[b] = buffer[offset + b];
            }

            game.Tick(DeltaCommand.Read(_command, 0));
            view.Simulated++;
            ticked = true;

            if (live && view.Audible)
                PlaySounds(console.Comp, game);
        }

        view.Audible = false;

        if (!ticked && view.Rendered)
            return;

        view.Renderer.Render(game);

        var rgba = view.Renderer.Rgba;

        for (var i = 0; i < view.Pixels.Length; i++)
        {
            var p = i * 4;
            view.Pixels[i] = new Rgba32(rgba[p], rgba[p + 1], rgba[p + 2], rgba[p + 3]);
        }

        var size = new Vector2i(DeltaRenderer.Width, DeltaRenderer.Height);
        view.Texture ??= _clyde.CreateBlankTexture<Rgba32>(size, "arena-delta");
        view.Texture.SetSubImage(Vector2i.Zero, size, new ReadOnlySpan<Rgba32>(view.Pixels));
        view.Rendered = true;
    }

    private void PlaySounds(ADTArenaDeltaComponent comp, DeltaGame game)
    {
        var played = 0;
        var listener = game.Player.Mo;

        foreach (var sound in game.Sounds)
        {
            if (played >= MaxSoundsPerTic)
                break;

            var volume = 0f;

            if (!sound.Local)
            {
                var distance = DeltaMath.ApproxDistance(sound.X - listener.X, sound.Y - listener.Y) >> DeltaMath.FracBits;

                if (distance > 1200)
                    continue;

                if (distance > 160)
                    volume = -(distance - 160) / 60f;
            }

            played++;
            _audio.PlayGlobal(new SoundPathSpecifier($"{comp.Sounds}/{sound.Name}.ogg"), Filter.Local(), false, AudioParams.Default.WithVolume(volume));
        }
    }
}
