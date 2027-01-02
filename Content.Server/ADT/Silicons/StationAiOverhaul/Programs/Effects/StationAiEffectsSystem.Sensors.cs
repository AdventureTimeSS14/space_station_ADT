using Content.Server.ADT.Language;
using Content.Server.Chat.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.ADT.Holopad;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.Silicons.StationAiOverhaul;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiEffectsSystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedLanguageSystem _languages = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;

    private void InitializeSensors()
    {
        SubscribeLocalEvent<StationAiProjectsComponent, HolopadBroadcastStartedEvent>(OnHolopadBroadcast);
    }

    private void OnHolopadBroadcast(Entity<StationAiProjectsComponent> ent, ref HolopadBroadcastStartedEvent args)
    {
        args.Cooldown *= 1f - Math.Clamp(_projects.Modifier(ent, AiModifier.HolopadBroadcastCooldownReduction), 0f, 1f);
        args.ControlLockout += TimeSpan.FromSeconds(_projects.Modifier(ent, AiModifier.BroadcastDuration));
        if (_projects.Modifier(ent, AiModifier.DeliveryReceipt) > 0)
            _popup.PopupEntity(Loc.GetString("adt-ai-delivered", ("count", args.Receivers)), ent, ent);
    }

    internal LanguagePrototype? BroadcastLanguage(EntityUid brain)
    {
        var current = _languages.GetCurrentLanguage(brain);
        if (current.Vocal && current.LanguageType is Generic)
            return current;

        if (_languages.GetLanguagesKnowledged(brain, LanguageKnowledge.Speak, out var known, out _))
        {
            foreach (var id in known.Keys)
            {
                var language = _languages.GetLanguage(id);
                if (language.Vocal && language.LanguageType is Generic)
                    return language;
            }
        }
        return null;
    }
}
