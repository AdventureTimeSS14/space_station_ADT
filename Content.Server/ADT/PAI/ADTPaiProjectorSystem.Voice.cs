using Content.Server.ADT.Chat;
using Content.Server.Chat.Systems;
using Content.Shared.ADT.CollectiveMind;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.PAI.Components;
using Content.Shared.ADT.TTS;
using Content.Shared.Chat;
using Content.Shared.Chat.TypingIndicator;
using Content.Shared.Radio.Components;
using Robust.Shared.Player;

namespace Content.Server.ADT.PAI;

public sealed partial class ADTPaiProjectorSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    private void InitializeVoice()
    {
        SubscribeLocalEvent<ADTPaiProjectorComponent, ADTRedirectChatSourceEvent>(OnRedirectChat);
        SubscribeLocalEvent<ADTPaiProjectorComponent, TypingIndicatorStateChangedEvent>(OnTypingChanged);
        SubscribeLocalEvent<ExpandICChatRecipientsEvent>(OnExpandChatRecipients);
    }

    private void OnRedirectChat(Entity<ADTPaiProjectorComponent> ent, ref ADTRedirectChatSourceEvent args)
    {
        if (ent.Comp.Hologram is not { } hologram || TerminatingOrDeleted(hologram))
            return;

        SyncVoice(ent, hologram);
        args.Source = hologram;
    }

    private void OnTypingChanged(Entity<ADTPaiProjectorComponent> ent, ref TypingIndicatorStateChangedEvent args)
    {
        if (ent.Comp.Hologram is { } hologram && !TerminatingOrDeleted(hologram))
            _appearance.SetData(hologram, TypingIndicatorVisuals.State, args.NewState);
    }

    private void OnExpandChatRecipients(ExpandICChatRecipientsEvent ev)
    {
        if (!TryComp(ev.Source, out TransformComponent? sourceXform))
            return;

        var whisper = Math.Abs(ev.VoiceRange - SharedChatSystem.WhisperMuffledRange) < 0.01f;

        var query = EntityQueryEnumerator<ADTPaiHologramComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var hologram, out var xform))
        {
            if (!TryGetProjector((uid, hologram), out var card) || !TryComp<ActorComponent>(card, out var actor))
                continue;

            if (!sourceXform.Coordinates.TryDistance(EntityManager, xform.Coordinates, out var distance) || distance >= ev.VoiceRange)
                continue;

            if (ev.Recipients.TryGetValue(actor.PlayerSession, out var heard) && heard.Range >= 0f && heard.Range <= distance)
                continue;

            var muffled = whisper && distance >= SharedChatSystem.WhisperClearRange;
            ev.Recipients[actor.PlayerSession] = new ChatSystem.ICChatRecipientData(distance, false, Muffled: muffled);
        }
    }

    private void SyncVoice(EntityUid card, EntityUid hologram)
    {
        if (TryComp<LanguageSpeakerComponent>(card, out var language))
        {
            var target = EnsureComp<LanguageSpeakerComponent>(hologram);
            target.CurrentLanguage = language.CurrentLanguage;
            target.Languages = new(language.Languages);
            Dirty(hologram, target);
        }

        if (TryComp<IntrinsicRadioTransmitterComponent>(card, out var radio))
            EnsureComp<IntrinsicRadioTransmitterComponent>(hologram).Channels = new(radio.Channels);

        if (TryComp<CollectiveMindRankComponent>(card, out var rank))
            EnsureComp<CollectiveMindRankComponent>(hologram).RankName = rank.RankName;

        if (TryComp<TTSComponent>(card, out var tts))
        {
            var target = EnsureComp<TTSComponent>(hologram);
            target.VoicePrototypeId = tts.VoicePrototypeId;
            target.Effect = tts.Effect;
        }
    }
}
