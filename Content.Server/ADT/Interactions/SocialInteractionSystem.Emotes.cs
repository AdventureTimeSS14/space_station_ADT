using Content.Server.Cluwne;
using Content.Server.Emoting.Components;
using Content.Server.Emoting.Systems;
using Content.Server.Zombies;
using Content.Shared.ADT.Chat;
using Content.Shared.ADT.Interactions;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Database;
using Content.Shared.Emoting;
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
        SubscribeLocalEvent<SocialPanelComponent, ManualEmoteAttemptEvent>(OnManualEmoteAttempt);
        SubscribeLocalEvent<SocialPanelComponent, EmoteEvent>(OnEmoteSound,
            after: [typeof(StatusEffectsSystem)],
            before: [typeof(VocalSystem), typeof(MumbleAccentSystem), typeof(BodyEmotesSystem), typeof(ZombieSystem), typeof(CluwneSystem)]);
    }

    private void OnManualEmoteAttempt(Entity<SocialPanelComponent> ent, ref ManualEmoteAttemptEvent args)
    {
        if (_timing.CurTime < ent.Comp.NextAction)
            args.Cancelled = true;
        else if (!args.Cancelled)
            StartActionCooldown(ent.Comp);
    }

    private void OnGetEmoteTemplate(Entity<SocialPanelComponent> ent, ref GetEmoteTemplateEvent args)
    {
        if (ent.Comp.EmoteOverrides.TryGetValue(args.EmoteId, out var value))
            args.Template = PickText(value);
    }

    private void OnEmoteSound(Entity<SocialPanelComponent> ent, ref EmoteEvent args)
    {
        if (args.Handled || !ent.Comp.EmoteOverrides.TryGetValue(args.Emote.ID, out var value) ||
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
        if (!hidden)
        {
            if (!_chat.TryEmoteWithChat(user, emote))
                return false;

            if (emote.ChatMessages.Count == 0 &&
                Comp<SocialPanelComponent>(user).EmoteOverrides.GetValueOrDefault(emote.ID) is not { Message.Length: > 0 })
                LogSocial(user, user, key, false, Loc.GetString(emote.Name));
            return true;
        }

        var before = new BeforeEmoteEvent(user, emote);
        RaiseLocalEvent(user, ref before);
        if (before.Cancelled)
        {
            _popup.PopupEntity(Loc.GetString("adt-social-unavailable"), user, user);
            return false;
        }

        var value = Comp<SocialPanelComponent>(user).EmoteOverrides.GetValueOrDefault(emote.ID);
        if (PickText(value) is { } template)
            Display(user, user, key, true, null, (from, _) => CustomInteraction.Format(template, from, from));
        else
        {
            var message = emote.ChatMessages.Count > 0 ? _random.Pick(emote.ChatMessages) : emote.Name;
            var text = Loc.TryGetString(message, out var localized, ("entity", user)) ? localized : message;
            Display(user, user, key, true, null, (from, _) => $"{from} {text}");
        }

        if (emote.Event != null && HasComp<AnimatedEmotesComponent>(user))
            RaiseNetworkEvent(new PrivateEmoteAnimationEvent(GetNetEntity(user), emote.ID), user);

        PlayPrivateEmoteSound(user, emote, PickSound(value));
        return true;
    }

    private void PlayPrivateEmoteSound(EntityUid user, EmotePrototype emote, SoundSpecifier? replacement)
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
        if (!CanPlayEmoteSound(user, emote) || vocalEmote && _statusEffects.HasEffectComp<MutedStatusEffectComponent>(user))
            return;
        if (replacement != null)
        {
            _audio.PlayGlobal(replacement, user, vocalEmote ? CompOrNull<MumbleAccentComponent>(user)?.EmoteAudioParams : null);
            return;
        }
        if (vocalEmote)
        {
            if (TryComp<VocalComponent>(user, out var vocal) &&
                TryPlay(vocal.EmoteSounds, CompOrNull<MumbleAccentComponent>(user)?.EmoteAudioParams))
                return;
        }

        if (emote.Category.HasFlag(EmoteCategory.Hands) && HasHands(user) &&
            TryComp<BodyEmotesComponent>(user, out var body))
            TryPlay(body.SoundsId);
    }
}
