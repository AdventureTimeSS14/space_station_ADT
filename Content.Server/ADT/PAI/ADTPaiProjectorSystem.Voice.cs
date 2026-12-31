using Content.Server.ADT.Chat;
using Content.Shared.ADT.CollectiveMind;
using Content.Shared.ADT.Language;
using Content.Shared.ADT.PAI.Components;
using Content.Shared.ADT.TTS;
using Content.Shared.Chat.TypingIndicator;
using Content.Shared.Radio.Components;

namespace Content.Server.ADT.PAI;

public sealed partial class ADTPaiProjectorSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    private void InitializeVoice()
    {
        SubscribeLocalEvent<ADTPaiProjectorComponent, ADTRedirectChatSourceEvent>(OnRedirectChat);
        SubscribeLocalEvent<ADTPaiProjectorComponent, TypingIndicatorStateChangedEvent>(OnTypingChanged);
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
