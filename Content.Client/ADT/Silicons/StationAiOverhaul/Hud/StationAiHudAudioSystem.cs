using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.CCVar;
using Robust.Client.Audio;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Silicons.StationAiOverhaul.Hud;

public sealed partial class StationAiHudAudioSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;

    private static readonly Dictionary<Sound, string> Sounds = new()
    {
        [Sound.Click] = "/Audio/ADT/StationAi/ui/ai_ui_camera_switch.ogg",
        [Sound.Camera] = "/Audio/ADT/StationAi/ui/ai_ui_camera_switch.ogg",
        [Sound.Send] = "/Audio/ADT/StationAi/ui/ai_ui_send.ogg",
        [Sound.Alert] = "/Audio/ADT/StationAi/ui/ai_ui_alert.ogg",
        [Sound.Error] = "/Audio/ADT/StationAi/ui/ai_ui_error.ogg",
    };
    private readonly Dictionary<EntityUid, float> _playing = [];
    private bool _attached;
    private TimeSpan _nextCamera;
    private float _volume;

    private const float UiGain = .55f;
    private static readonly TimeSpan CameraSoundInterval = TimeSpan.FromSeconds(.25);

    private enum Sound : byte { Click, Camera, Send, Alert, Error }

    public override void Initialize()
    {
        base.Initialize();
        Subs.CVar(_cfg, CCVars.InterfaceVolume, SetVolume, true);
        SubscribeNetworkEvent<StationAiHudSoundEvent>(OnHudSound);
        EntityManager.EntityDeleted += OnEntityDeleted;
    }

    public void Attach()
    {
        if (_attached)
            return;
        _attached = true;
        _nextCamera = _timing.RealTime;
    }

    public void Detach()
    {
        _attached = false;
        foreach (var entity in _playing.Keys)
        {
            _audio.Stop(entity);
        }
        _playing.Clear();
    }

    private void OnEntityDeleted(Entity<MetaDataComponent> ent)
    {
        _playing.Remove(ent.Owner);
    }

    public void PlayClick()
    {
        if (_attached)
            Play(Sound.Click);
    }

    public void PlayCamera()
    {
        if (!_attached || _timing.RealTime < _nextCamera)
            return;
        _nextCamera = _timing.RealTime + CameraSoundInterval;
        Play(Sound.Camera);
    }

    public void PlaySend()
    {
        if (!_attached)
            return;
        Play(Sound.Send);
    }

    public void PlayAlert()
    {
        if (!_attached)
            return;
        Play(Sound.Alert);
    }

    public void PlayError()
    {
        if (_attached)
            Play(Sound.Error);
    }

    private void OnHudSound(StationAiHudSoundEvent args)
    {
        if (!_attached || !TryGetEntity(args.Brain, out var brain) || brain != _player.LocalEntity)
            return;
        switch (args.Kind)
        {
            case StationAiHudSoundKind.Send:
                PlaySend();
                break;
            case StationAiHudSoundKind.Alert:
                PlayAlert();
                break;
        }
    }

    private EntityUid? Play(Sound sound, float gain = UiGain)
    {
        if (!Sounds.TryGetValue(sound, out var resourcePath))
            return null;

        var audioParams = AudioParams.Default.WithVolume(SharedAudioSystem.GainToVolume(gain * _volume));
        if (_audio.PlayGlobal(new SoundPathSpecifier(resourcePath), Filter.Local(), false, audioParams) is not { } playing)
            return null;

        _playing.Add(playing.Entity, gain);
        return playing.Entity;
    }

    private void SetVolume(float value)
    {
        _volume = float.IsFinite(value) ? Math.Max(value, 0f) : 0f;
        foreach (var (entity, gain) in _playing)
        {
            _audio.SetGain(entity, gain * _volume);
        }
    }

    public override void Shutdown()
    {
        EntityManager.EntityDeleted -= OnEntityDeleted;
        Detach();
        base.Shutdown();
    }
}
