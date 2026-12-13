using System.Linq;
using Content.Shared.Chat.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.Speech
{
    public sealed partial class SpeechSystem : EntitySystem
    {
        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<SpeakAttemptEvent>(OnSpeakAttempt);
        }

        public void SetSpeech(EntityUid uid, bool value, SpeechComponent? component = null)
        {
            if (value && !Resolve(uid, ref component))
                return;

            component = EnsureComp<SpeechComponent>(uid);

            if (component.Enabled == value)
                return;

            component.Enabled = value;

            Dirty(uid, component);
        }

        // ADT-Tweak start
        public void SetAllowedEmotes(EntityUid uid, List<ProtoId<EmotePrototype>> allowedEmotes)
        {
            if (!TryComp(uid, out SpeechComponent? component) || component.AllowedEmotes.SequenceEqual(allowedEmotes))
                return;

            component.AllowedEmotes = allowedEmotes.ToList();
            Dirty(uid, component);
            var ev = new SpeechAllowedEmotesChangedEvent();
            RaiseLocalEvent(uid, ref ev);
        }
        // ADT-Tweak end

        private void OnSpeakAttempt(SpeakAttemptEvent args)
        {
            if (!TryComp(args.Uid, out SpeechComponent? speech) || !speech.Enabled)
                args.Cancel();
        }
    }

    // ADT-Tweak start
    [ByRefEvent]
    public record struct SpeechAllowedEmotesChangedEvent;
    // ADT-Tweak end
}
