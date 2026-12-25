using Content.Shared.ADT.Arena.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Timing;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaRtaView
{
    public readonly ADTArenaRtaRenderer Renderer = new();
    public OwnedTexture? Texture;
    public TimeSpan Started;
    public TimeSpan LastUsed;
}

public sealed class ADTArenaRtaSystem : EntitySystem
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan ViewTimeout = TimeSpan.FromSeconds(5);

    private readonly Dictionary<EntityUid, ADTArenaRtaView> _views = new();
    private readonly List<EntityUid> _stale = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaRtaComponent, ComponentShutdown>(OnShutdown);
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

    private void OnShutdown(Entity<ADTArenaRtaComponent> ent, ref ComponentShutdown args)
    {
        if (_views.Remove(ent, out var view))
            view.Texture?.Dispose();
    }

    public bool IsPlayer(ADTArenaRtaComponent comp)
    {
        return _player.LocalEntity is { } local && comp.Players.Contains(local);
    }

    public float Elapsed(ADTArenaRtaComponent comp)
    {
        return (float) Math.Max(0, (_timing.CurTime - comp.Started).TotalSeconds);
    }

    public Texture? GetTexture(Entity<ADTArenaRtaComponent> console)
    {
        if (!_views.TryGetValue(console, out var view) || view.Started != console.Comp.Started)
        {
            if (view != null)
                view.Texture?.Dispose();

            view = new ADTArenaRtaView
            {
                Started = console.Comp.Started,
            };

            _views[console] = view;
        }

        view.LastUsed = _timing.RealTime;

        var changed = view.Renderer.Render(Elapsed(console.Comp), (float) console.Comp.IntroTime.TotalSeconds);
        var size = new Vector2i(ADTArenaRtaRenderer.Width, ADTArenaRtaRenderer.Height);

        if (view.Texture == null)
        {
            view.Texture = _clyde.CreateBlankTexture<Rgba32>(size, "arena-rta");
            changed = true;
        }

        if (changed)
            view.Texture.SetSubImage(Vector2i.Zero, size, new ReadOnlySpan<Rgba32>(view.Renderer.Pixels));

        return view.Texture;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.RealTime;

        foreach (var (uid, view) in _views)
        {
            if (now - view.LastUsed > ViewTimeout)
                _stale.Add(uid);
        }

        foreach (var uid in _stale)
        {
            if (_views.Remove(uid, out var view))
                view.Texture?.Dispose();
        }

        _stale.Clear();
    }
}
