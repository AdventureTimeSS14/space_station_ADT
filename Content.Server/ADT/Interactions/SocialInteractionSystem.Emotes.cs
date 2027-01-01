using Content.Server.Cluwne;
using Content.Server.Emoting.Components;
using Content.Server.Emoting.Systems;
using Content.Server.Zombies;
using Content.Shared.ADT.Chat;
using Content.Shared.ADT.Interactions;
using Content.Shared.ADT.PAI.Components;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Database;
using Content.Shared.Emoting;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Speech.Muting;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Interactions;

public sealed partial class SocialInteractionSystem
{
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private void InitializeEmotes()
    {
        SubscribeLocalEvent<SocialPanelComponent, GetEmoteTemplateEvent>(OnGetEmoteTemplate);
        SubscribeLocalEvent<ADTPaiHologramComponent, GetEmoteTemplateEvent>(OnGetEmoteTemplate);
        SubscribeLocalEvent<SocialPanelComponent, ManualEmoteAttemptEvent>(OnManualEmoteAttempt);
        SubscribeLocalEvent<ADTPaiHologramComponent, ManualEmoteAttemptEvent>(OnManualEmoteAttempt);
        SubscribeLocalEvent<ADTPaiHologramComponent, SpeechAllowedEmotesChangedEvent>(OnHologramSpeechChanged);
        SubscribeLocalEvent<SocialPanelComponent, EmoteEvent>(OnEmoteSound,
            after: [typeof(StatusEffectsSystem)],
            before: [typeof(VocalSystem), typeof(MumbleAccentSystem), typeof(BodyEmotesSystem), typeof(ZombieSystem), typeof(CluwneSystem)]);
        SubscribeLocalEvent<ADTPaiHologramComponent, EmoteEvent>(OnEmoteSound,
            after: [typeof(StatusEffectsSystem)],
            before: [typeof(VocalSystem), typeof(MumbleAccentSystem), typeof(BodyEmotesSystem), typeof(ZombieSystem), typeof(CluwneSystem)]);
    }

    private EntityUid GetEmoteSource(EntityUid user) =>
        TryComp<ADTPaiProjectorComponent>(user, out var projector) &&
        projector.Hologram is { } hologram && !TerminatingOrDeleted(hologram) ? hologram : user;

    private SocialPanelComponent? GetEmotePanel(EntityUid source)
    {
        if (TryComp<ADTPaiHologramComponent>(source, out var hologram) &&
            hologram.Card is { } card && GetEmoteSource(card) == source)
            source = card;

        return CompOrNull<SocialPanelComponent>(source);
    }

    private void OnHologramSpeechChanged(Entity<ADTPaiHologramComponent> ent, ref SpeechAllowedEmotesChangedEvent args)
    {
        if (ent.Comp.Card is { } card && GetEmoteSource(card) == ent.Owner)
            MarkEntityPanelsDirty(card, true);
    }

    private void OnManualEmoteAttempt<T>(Entity<T> ent, ref ManualEmoteAttemptEvent args) where T : IComponent
    {
        if (GetEmotePanel(ent.Owner) is not { } panel)
            return;

        if (_timing.CurTime < panel.NextAction)
            args.Cancelled = true;
        else if (!args.Cancelled)
            StartActionCooldown(panel);
    }

    private void OnGetEmoteTemplate<T>(Entity<T> ent, ref GetEmoteTemplateEvent args) where T : IComponent
    {
        if (GetEmotePanel(ent.Owner) is { } panel && panel.EmoteOverrides.TryGetValue(args.EmoteId, out var value))
            args.Template = PickText(value);
    }

    private void OnEmoteSound<T>(Entity<T> ent, ref EmoteEvent args) where T : IComponent
    {
        if (args.Handled || GetEmotePanel(ent.Owner) is not { } panel ||
            !panel.EmoteOverrides.TryGetValue(args.Emote.ID, out var value) ||
            !CanPlayEmoteSound(ent, args.Emote) || PickSound(value) is not { } sound)
            return;

        args.SoundOverridden = true;
        args.Handled = true;
        var parameters = args.Emote.Category.HasFlag(EmoteCategory.Vocal)
            ? CompOrNull<MumbleAccentComponent>(ent)?.EmoteAudioParams : null;
        _audio.PlayPvs(sound, ent.Owner, parameters);
    }

    private bool CanPlayEmoteSound(EntityUid user, EmotePrototype emote) =>
        emote.Category != EmoteCategory.Hands || HasHands(user);

    private bool TryPerformEmote(EntityUid user, EmotePrototype emote, string key, bool hidden)
    {
        var source = GetEmoteSource(user);
        if (!hidden)
        {
            if (!_chat.TryEmoteWithChat(source, emote))
                return false;

            if (emote.ChatMessages.Count == 0 &&
                Comp<SocialPanelComponent>(user).EmoteOverrides.GetValueOrDefault(emote.ID) is not { Message.Length: > 0 })
                LogSocial(user, user, key, false, Loc.GetString(emote.Name));
            return true;
        }

        if (!_blocker.CanEmote(source))
            return false;

        var before = new BeforeEmoteEvent(source, emote);
        RaiseLocalEvent(source, ref before);
        if (before.Cancelled)
        {
            _popup.PopupEntity(Loc.GetString("adt-social-unavailable"), user, user);
            return false;
        }

        var value = Comp<SocialPanelComponent>(user).EmoteOverrides.GetValueOrDefault(emote.ID);
        if (PickText(value) is { } template)
            Display(user, user, key, true, null, (from, _) => CustomInteraction.Format(template, from, from), source: source);
        else
        {
            var message = emote.ChatMessages.Count > 0 ? _random.Pick(emote.ChatMessages) : emote.Name;
            var text = Loc.TryGetString(message, out var localized, ("entity", source)) ? localized : message;
            Display(user, user, key, true, null, (from, _) => $"{from} {text}", source: source);
        }

        if (emote.Event != null && HasComp<AnimatedEmotesComponent>(source))
            RaiseNetworkEvent(new PrivateEmoteAnimationEvent(GetNetEntity(source), emote.ID), user);

        PlayPrivateEmoteSound(source, user, emote, PickSound(value));
        return true;
    }

    private void PlayPrivateEmoteSound(EntityUid source, EntityUid user, EmotePrototype emote, SoundSpecifier? replacement)
    {
        bool TryPlay(ProtoId<EmoteSoundsPrototype>? id, AudioParams? parameters = null)
        {
            if (!ProtoMan.TryIndex(id, out var bank) ||
                (bank.Sounds.GetValueOrDefault(emote.ID) ?? bank.FallbackSound) is not { } sound)
                return false;

            _audio.PlayGlobal(sound, user, parameters ?? bank.GeneralParams);
            return true;
        }

        var vocalEmote = emote.Category.HasFlag(EmoteCategory.Vocal);
        if (!CanPlayEmoteSound(source, emote) || vocalEmote && _statusEffects.HasEffectComp<MutedStatusEffectComponent>(source))
            return;
        if (replacement != null)
        {
            _audio.PlayGlobal(replacement, user, vocalEmote ? CompOrNull<MumbleAccentComponent>(source)?.EmoteAudioParams : null);
            return;
        }
        if (vocalEmote)
        {
            if (TryComp<VocalComponent>(source, out var vocal) &&
                TryPlay(vocal.EmoteSounds, CompOrNull<MumbleAccentComponent>(source)?.EmoteAudioParams))
                return;
        }

        if (emote.Category.HasFlag(EmoteCategory.Hands) && HasHands(source) &&
            TryComp<BodyEmotesComponent>(source, out var body))
            TryPlay(body.SoundsId);
    }
}
