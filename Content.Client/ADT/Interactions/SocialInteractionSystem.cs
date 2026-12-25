using System.Linq;
using Content.Client.ADT.UserData;
using Content.Client.Lobby;
using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Chat;
using Content.Shared.ADT.Components.PickupHumans;
using Content.Shared.ADT.Interactions;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Input;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Verbs;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Utility;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Content.Client.ADT.Interactions;

public sealed partial class SocialInteractionSystem : EntitySystem
{
    [Dependency] private IClientPreferencesManager _preferences = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SocialSoundSystem _sounds = default!;
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private IResourceCache _cache = default!;

    private ResPath _path;
    private ResPath BackupPath => _path.WithExtension("yml.bak");
    private EntityUid? _user;
    private readonly Dictionary<string, Texture> _glyphIcons = new();
    private readonly Dictionary<string, Texture> _emoteIcons = new();
    public IPrototypeManager Prototypes => ProtoMan;
    public SocialPanelPrototype Rules => ProtoMan.Index(SocialPanelPrototype.Default);
    public SocialSoundSystem Sounds => _sounds;
    public SocialPanelSettings Settings { get; private set; } = new();
    public int Slot { get; private set; }
    public List<CustomInteraction> Actions { get; private set; } = new();
    public Dictionary<string, SocialActionOverride> Overrides { get; private set; } = new();
    public int Limit { get; private set; }
    public event Action? Changed;

    public override void Initialize()
    {
        base.Initialize();
        Subs.CVar(_config, ADTCCVars.CustomInteractionLimit, OnLimitChanged, true);
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnAttached);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnDetached);
        SubscribeLocalEvent<MobStateComponent, GetVerbsEvent<ExamineVerb>>(OnExamine);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        _preferences.OnServerDataLoaded += Load;
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.OpenSocialPanel, new PointerInputCmdHandler(OnClick, outsidePrediction: true))
            .Register<SocialInteractionSystem>();
    }

    public override void Shutdown()
    {
        _preferences.OnServerDataLoaded -= Load;
        CommandBinds.Unregister<SocialInteractionSystem>();
        base.Shutdown();
    }

    private void OnAttached(LocalPlayerAttachedEvent args)
    {
        _user = args.Entity;
        Load();
    }

    private void OnDetached(LocalPlayerDetachedEvent args)
    {
        _user = null;
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<EmotePrototype>())
            _emoteIcons.Clear();
    }

    private void OnLimitChanged(int value)
    {
        Limit = Math.Max(0, value);
        if (_user is not { } user || !HasComp<MobStateComponent>(user) || _preferences.Preferences == null)
            return;

        Sync(user);
        Changed?.Invoke();
    }

    private bool OnClick(in PointerInputCmdHandler.PointerInputCmdArgs args)
    {
        if (args.State == BoundKeyState.Down)
            OpenPanel(args.EntityUid);
        return true;
    }

    public void OpenSelfPanel()
    {
        if (_user is { } user)
            OpenPanel(user);
    }

    private void OpenPanel(EntityUid target)
    {
        if (CanOpen(target))
            RaiseNetworkEvent(new OpenSocialPanelEvent(GetNetEntity(target)));
    }

    public Texture Icon(string name)
    {
        if (_glyphIcons.TryGetValue(name, out var texture))
            return texture;

        texture = _cache.GetResource<TextureResource>(SocialPanelState.IconPath(name)).Texture;
        _glyphIcons[name] = texture;
        return texture;
    }

    public Texture EmoteIcon(EmotePrototype emote)
    {
        if (_emoteIcons.TryGetValue(emote.ID, out var texture))
            return texture;

        texture = _sprites.Frame0(emote.Icon);
        _emoteIcons[emote.ID] = texture;
        return texture;
    }

    public void ToggleEmoteBind(string key, bool visibilityOnly = false) =>
        RaiseNetworkEvent(new RequestBindEmoteMessage(key, Settings.Hidden.Contains(key), visibilityOnly));

    public void UnbindEmote(EntityUid action) => RaiseNetworkEvent(new UnbindEmoteMessage(GetNetEntity(action)));

    public string EmoteTemplate(EmotePrototype emote)
    {
        string Text(string key) => _user is { } user && Loc.TryGetString(key, out var text, ("entity", user)) ? text : key;
        return emote.ChatMessages.Count == 0 ? $"{CustomInteraction.UserToken} {Text(emote.Name)}" :
            string.Join(" / ", emote.ChatMessages.Select(key => $"{CustomInteraction.UserToken} {Text(key)}"));
    }

    private bool CanOpen(EntityUid target) => _user is { } user && HasComp<MobStateComponent>(user) &&
        _mobs.IsAlive(user) && TryComp<MobStateComponent>(target, out var mob) &&
        (!_mobs.IsDead(target, mob) || HasComp<PickupHumansComponent>(target));

    private void OnExamine(Entity<MobStateComponent> ent, ref GetVerbsEvent<ExamineVerb> args)
    {
        if (!CanOpen(ent))
            return;

        args.Verbs.Add(new ExamineVerb
        {
            Text = Loc.GetString("adt-social-hint", ("key", _input.GetKeyFunctionButtonString(ContentKeyFunctions.OpenSocialPanel))),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/examine-star.png")),
            ClientExclusive = true,
            Act = () => OpenPanel(ent.Owner),
        });
    }

    private void Load()
    {
        if (_user is not { } user || !HasComp<MobStateComponent>(user) || _player.LocalSession is not { } session ||
            _preferences.Preferences is not { } preferences)
            return;

        _path = ADTUserData.Root / $"interactions_{session.UserId}.yml";
        Settings = new SocialPanelSettings();
        var files = _resources.UserData;
        var path = files.Exists(_path) ? _path : BackupPath;
        if (files.Exists(path))
        {
            try
            {
                using var reader = files.OpenText(path);
                var yaml = new YamlStream();
                yaml.Load(reader);
                Settings = _serialization.Read<SocialPanelSettings>(yaml.Documents[0].RootNode.ToDataNode(),
                    notNullableOverride: true);
            }
            catch (Exception e)
            {
                Log.Error($"Failed to read social preferences: {e}");
            }
        }

        Slot = preferences.SelectedCharacterIndex;
        Actions = Settings.Slots.GetValueOrDefault(Slot, [])
            .Where(a => a.Sanitize(_sounds)).DistinctBy(a => a.Id).ToList();
        Settings.Slots[Slot] = Actions;
        Overrides = Settings.Overrides.GetValueOrDefault(Slot, []);
        Settings.Overrides[Slot] = Overrides;
        Sync(user, true);
        Changed?.Invoke();
    }

    public bool Save(bool sync = false)
    {
        if (_user is not { } user || !WriteSettings())
            return false;

        if (sync)
            Sync(user);
        Changed?.Invoke();
        return true;
    }

    public bool SaveOverride(string key, SocialActionOverride? value)
    {
        if (_user is not { } user)
            return false;

        Overrides.Remove(key, out var previous);
        if (value != null)
            Overrides[key] = value;
        if (!Save())
        {
            Overrides.Remove(key);
            if (previous != null)
                Overrides[key] = previous;
            return false;
        }

        RaiseNetworkEvent(new SetSocialOverrideEvent(GetNetEntity(user), key, value));
        return true;
    }

    private bool WriteSettings()
    {
        try
        {
            var files = _resources.UserData;
            var temp = _path.WithExtension("yml.tmp");
            files.CreateDir(_path.Directory);
            var data = _serialization.WriteValue(Settings, notNullableOverride: true);
            var yaml = new YamlStream { new YamlDocument(data.ToYamlNode()) };
            using (var writer = files.OpenWriteText(temp))
            {
                yaml.Save(new YamlMappingFix(new Emitter(writer)), false);
            }

            var backup = BackupPath;
            if (files.Exists(_path))
            {
                if (files.Exists(backup) && !files.IsDir(backup))
                    files.Delete(backup);
                files.Rename(_path, backup);
            }

            try
            {
                files.Rename(temp, _path);
            }
            catch
            {
                if (!files.Exists(_path) && files.Exists(backup))
                    files.Rename(backup, _path);
                throw;
            }
        }
        catch (Exception e)
        {
            Log.Error($"Failed to save social preferences: {e}");
            return false;
        }

        return true;
    }

    private void Sync(EntityUid user, bool includeOverrides = false)
    {
        var preferences = new SocialPreferencesEvent(GetNetEntity(user), Settings.AllowCustom, Actions.Take(Limit).ToList())
        {
            Overrides = includeOverrides ? Overrides : null,
        };
        foreach (var (kind, slots) in Settings.ReactionSlots())
        {
            if (slots.TryGetValue(Slot, out var id))
                preferences.Reactions[kind] = new(id, Settings.Hidden.Contains(SocialPanelState.OwnPrefix + id));
        }
        RaiseNetworkEvent(preferences);
    }

    public void Preview(string id) => _audio.PlayGlobal(_sounds.GetSound(id), Filter.Local(), false);
}
