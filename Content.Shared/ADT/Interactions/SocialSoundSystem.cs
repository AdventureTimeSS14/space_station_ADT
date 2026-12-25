using System.Linq;
using Content.Shared.Chat.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Interactions;

public sealed partial class SocialSoundSystem : EntitySystem
{
    public sealed record Entry(string Id, LocId Name, LocId Category, LocId? Voice, int? Variant, SoundSpecifier Sound);

    private Dictionary<string, Entry>? _entries;
    public IReadOnlyDictionary<string, Entry> Entries => _entries ??= BuildCatalogue();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(_ => _entries = null);
    }

    public SoundSpecifier? GetSound(string id) => Entries.GetValueOrDefault(id)?.Sound;

    private Dictionary<string, Entry> BuildCatalogue()
    {
        var entries = new Dictionary<string, Entry>();
        var seen = new HashSet<(string, float)>();

        void Add(string id, LocId name, LocId category, LocId? voice, SoundSpecifier sound, AudioParams? parameters = null)
        {
            var audio = parameters ?? sound.Params;
            if (sound is SoundPathSpecifier path)
            {
                if (seen.Add((path.Path.ToString(), audio.Pitch)))
                    entries.Add(id, new Entry(id, name, category, voice, null, new SoundPathSpecifier(path.Path, audio)));
                return;
            }

            if (sound is not SoundCollectionSpecifier { Collection: { } collection } ||
                !ProtoMan.TryIndex(collection, out var pool) || pool.PickFiles.Count == 0 ||
                !seen.Add((collection.Id, audio.Pitch)))
                return;

            entries.Add(id, new Entry(id, name, category, voice, pool.PickFiles.Count > 1 ? 0 : null,
                new SoundCollectionSpecifier(collection.Id, audio)));
            for (var i = 0; i < pool.PickFiles.Count; i++)
            {
                var file = pool.PickFiles[i];
                if (!seen.Add((file.ToString(), audio.Pitch)) || pool.PickFiles.Count == 1)
                    continue;
                var key = $"{id}:{file.Filename}";
                entries.TryAdd(key, new Entry(key, name, category, voice, i + 1, new SoundPathSpecifier(file, audio)));
            }
        }

        foreach (var extra in ProtoMan.EnumeratePrototypes<SocialSoundPrototype>())
            Add(extra.ID, extra.Name, "adt-social-bank-basic", null, extra.Sound);

        var panel = ProtoMan.Index(SocialPanelPrototype.Default);
        foreach (var voice in ProtoMan.EnumeratePrototypes<EmoteSoundsPrototype>()
                     .OrderByDescending(v => panel.PreferredVoices.Contains(v.ID))
                     .ThenBy(v => v.ID, StringComparer.Ordinal))
        {
            LocId title = "adt-social-voice-" + voice.ID.ToLowerInvariant();
            if (voice.FallbackSound != null)
                Add($"voice:{voice.ID}", title, "adt-social-bank-creatures", null, voice.FallbackSound, voice.GeneralParams);

            foreach (var (id, sound) in voice.Sounds.OrderBy(pair => pair.Key.Id, StringComparer.Ordinal))
            {
                if (!ProtoMan.TryIndex(id, out var emote))
                    continue;
                var category = panel.SoundCategories.Find(c => c.Voices.Contains(voice.ID) || c.Emotes.Contains(id));
                Add($"voice:{voice.ID}:{id.Id}", emote.Name, category?.Name ?? "adt-social-bank-species", title, sound, voice.GeneralParams);
            }
        }
        return entries;
    }
}
