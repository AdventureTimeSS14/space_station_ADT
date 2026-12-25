using System.Numerics;
using Content.Client.ADT.Arena.UI;
using Content.Shared.ADT.Arena;
using Content.Shared.ADT.Arena.Components;
using Content.Shared.CCVar;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.ADT.Arena;

public sealed class ADTArenaHordeSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private static readonly Color HitColor = Color.FromHex("#ff7070");

    private const float AuraSpriteRadius = 0.47f;
    private const float ChoiceMargin = 120f;

    private readonly Dictionary<EntityUid, Visuals> _visuals = new();
    private readonly HashSet<EntityUid> _seen = new();
    private readonly List<EntityUid> _stale = new();
    private readonly List<ADTArenaHordeChoiceEntry> _entries = new();
    private readonly List<ResPath> _playlist = new();

    private static readonly TimeSpan MusicGap = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan MusicRetry = TimeSpan.FromSeconds(5);

    private EntityUid? _music;
    private TimeSpan _musicNext;
    private ResPath? _lastTrack;

    private ADTArenaHordeOverlay _overlay = default!;
    private ADTArenaHordeChoiceControl? _choices;
    private EntityUid? _choicesOwner;
    private int _choicesVersion = -1;
    private int _pickedVersion = -1;

    private sealed class Visuals
    {
        public readonly List<EntityUid> Orbiters = new();
        public EntityUid? Aura;
        public float AuraRadius;
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaHordeEnemyComponent, AppearanceChangeEvent>(OnEnemyAppearance);
        SubscribeLocalEvent<ADTArenaHordeScaleComponent, ComponentStartup>(OnScaleStartup);
        SubscribeLocalEvent<ADTArenaHordeScaleComponent, AfterAutoHandleStateEvent>(OnScaleState);

        _overlay = new ADTArenaHordeOverlay(EntityManager, _player, _cache, _ui);
        _overlays.AddOverlay(_overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlays.RemoveOverlay(_overlay);
        HideChoices();
        StopMusic();

        foreach (var visuals in _visuals.Values)
        {
            Clear(visuals);
        }

        _visuals.Clear();
    }

    private void OnEnemyAppearance(Entity<ADTArenaHordeEnemyComponent> ent, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        var hit = _appearance.TryGetData<bool>(ent, ADTArenaHordeVisuals.Hit, out var value, args.Component) && value;
        _sprite.SetColor((ent.Owner, args.Sprite), hit ? HitColor : Color.White);
    }

    private void OnScaleStartup(Entity<ADTArenaHordeScaleComponent> ent, ref ComponentStartup args)
    {
        ApplyScale(ent);
    }

    private void OnScaleState(Entity<ADTArenaHordeScaleComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        ApplyScale(ent);
    }

    private void ApplyScale(Entity<ADTArenaHordeScaleComponent> ent)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.SetScale((ent.Owner, sprite), new Vector2(ent.Comp.Scale, ent.Comp.Scale));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        UpdateVisuals();
        UpdateChoices();
        UpdateMusic();
    }

    private void UpdateMusic()
    {
        if (_player.LocalEntity is not { } local || !TryComp<ADTArenaHordeSurvivorComponent>(local, out var comp))
        {
            StopMusic();
            return;
        }

        var now = _timing.CurTime;

        if (now < _musicNext)
            return;

        if (!_prototypes.TryIndex(comp.Music, out var collection) || collection.PickFiles.Count == 0)
        {
            _musicNext = now + MusicRetry;
            return;
        }

        if (_playlist.Count == 0)
        {
            _playlist.AddRange(collection.PickFiles);
            _random.Shuffle(_playlist);

            if (_playlist.Count > 1 && _playlist[^1] == _lastTrack)
                (_playlist[0], _playlist[^1]) = (_playlist[^1], _playlist[0]);
        }

        var track = _playlist[^1];
        _playlist.RemoveAt(_playlist.Count - 1);
        _lastTrack = track;

        StopMusic();

        var volume = comp.MusicVolume + SharedAudioSystem.GainToVolume(_config.GetCVar(CCVars.AmbientMusicVolume));
        var result = _audio.PlayGlobal(track.ToString(), Filter.Local(), false, AudioParams.Default.WithVolume(volume));

        if (result == null)
        {
            _musicNext = now + MusicRetry;
            return;
        }

        _music = result.Value.Entity;
        _musicNext = now + _audio.GetAudioLength(track.ToString()) + MusicGap;
    }

    private void StopMusic()
    {
        if (_music is { } music && Exists(music))
            _audio.Stop(music);

        _music = null;
        _musicNext = TimeSpan.Zero;
    }

    private void UpdateVisuals()
    {
        _seen.Clear();

        var seconds = _timing.CurTime.TotalSeconds;

        var query = EntityQueryEnumerator<ADTArenaHordeSurvivorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            _seen.Add(uid);

            if (!_visuals.TryGetValue(uid, out var visuals))
            {
                visuals = new Visuals();
                _visuals[uid] = visuals;
            }

            var active = !comp.Downed && xform.MapID != MapId.Nullspace;
            var orbitCount = active ? comp.OrbitCount : 0;

            while (visuals.Orbiters.Count < orbitCount)
            {
                visuals.Orbiters.Add(Spawn(comp.OrbitVisual, xform.Coordinates));
            }

            while (visuals.Orbiters.Count > orbitCount)
            {
                var last = visuals.Orbiters.Count - 1;
                Del(visuals.Orbiters[last]);
                visuals.Orbiters.RemoveAt(last);
            }

            if (orbitCount > 0)
            {
                var center = _transform.GetWorldPosition(xform);
                var phase = (float) (seconds * comp.OrbitSpeed % Math.Tau);

                for (var i = 0; i < orbitCount; i++)
                {
                    var angle = phase + MathF.Tau * i / orbitCount;
                    var orbiter = visuals.Orbiters[i];
                    _transform.SetWorldPosition(orbiter, center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * comp.OrbitRadius);
                    _transform.SetWorldRotation(orbiter, new Angle(angle * 2f));
                }
            }

            UpdateAura(uid, comp, visuals, active ? comp.AuraRadius : 0f);
        }

        _stale.Clear();

        foreach (var (uid, visuals) in _visuals)
        {
            if (_seen.Contains(uid))
                continue;

            Clear(visuals);
            _stale.Add(uid);
        }

        foreach (var uid in _stale)
        {
            _visuals.Remove(uid);
        }
    }

    private void UpdateAura(EntityUid owner, ADTArenaHordeSurvivorComponent comp, Visuals visuals, float radius)
    {
        if (radius <= 0f)
        {
            if (visuals.Aura is { } old)
                Del(old);

            visuals.Aura = null;
            visuals.AuraRadius = 0f;
            return;
        }

        if (visuals.Aura is not { } aura || TerminatingOrDeleted(aura))
        {
            aura = Spawn(comp.AuraVisual, new EntityCoordinates(owner, Vector2.Zero));
            visuals.Aura = aura;
            visuals.AuraRadius = 0f;
        }

        if (MathF.Abs(visuals.AuraRadius - radius) < 0.001f || !TryComp<SpriteComponent>(aura, out var sprite))
            return;

        visuals.AuraRadius = radius;

        var scale = radius / AuraSpriteRadius;
        _sprite.SetScale((aura, sprite), new Vector2(scale, scale));
    }

    private void Clear(Visuals visuals)
    {
        foreach (var orbiter in visuals.Orbiters)
        {
            Del(orbiter);
        }

        visuals.Orbiters.Clear();

        if (visuals.Aura is { } aura)
            Del(aura);

        visuals.Aura = null;
    }

    private void UpdateChoices()
    {
        if (_player.LocalEntity is not { } local
            || !TryComp<ADTArenaHordeSurvivorComponent>(local, out var comp)
            || comp.Choices.Count == 0)
        {
            HideChoices();
            return;
        }

        if (comp.ChoiceVersion == _pickedVersion)
        {
            HideChoices();
            return;
        }

        if (_choices?.Parent != null && _choicesOwner == local && _choicesVersion == comp.ChoiceVersion)
            return;

        ShowChoices(local, comp);
    }

    private void ShowChoices(EntityUid owner, ADTArenaHordeSurvivorComponent comp)
    {
        if (_choices == null)
        {
            _choices = new ADTArenaHordeChoiceControl(_cache);
            _choices.OnPick += OnChoicePicked;
        }

        if (_choices.Parent == null)
        {
            _ui.WindowRoot.AddChild(_choices);
            LayoutContainer.SetAnchorPreset(_choices, LayoutContainer.LayoutPreset.CenterTop);
            LayoutContainer.SetGrowHorizontal(_choices, LayoutContainer.GrowDirection.Both);
            LayoutContainer.SetMarginTop(_choices, ChoiceMargin);
        }

        _entries.Clear();

        foreach (var id in comp.Choices)
        {
            if (!_prototypes.TryIndex(id, out var upgrade))
                continue;

            var level = comp.Upgrades.GetValueOrDefault(id);
            var evolution = upgrade.EvolvesFrom != null;
            var levelText = evolution
                ? Loc.GetString("adt-arena-horde-evolution")
                : level == 0
                    ? Loc.GetString("adt-arena-horde-new")
                    : Loc.GetString("adt-arena-horde-next-level", ("level", level + 1));

            _entries.Add(new ADTArenaHordeChoiceEntry(
                _sprite.Frame0(upgrade.Icon),
                Loc.GetString(upgrade.Name),
                levelText,
                Loc.GetString(upgrade.Description),
                upgrade.Weapon != null,
                evolution));
        }

        var title = comp.PendingLevels > 1
            ? Loc.GetString("adt-arena-horde-choose-many", ("count", comp.PendingLevels - 1))
            : Loc.GetString("adt-arena-horde-choose");

        _choices.SetChoices(_entries, title);
        _choicesOwner = owner;
        _choicesVersion = comp.ChoiceVersion;
    }

    private void OnChoicePicked(int index)
    {
        RaiseNetworkEvent(new ADTArenaHordePickEvent(_choicesVersion, index));
        _pickedVersion = _choicesVersion;
        HideChoices();
    }

    private void HideChoices()
    {
        if (_choices?.Parent != null)
            _choices.Orphan();

        _choicesOwner = null;
        _choicesVersion = -1;
    }
}
