using Content.Shared.Chat;
using Robust.Shared.Prototypes;

namespace Content.Shared.Speech.EntitySystems;

public sealed partial class EmotesMenuSystem : EntitySystem
{
    public static readonly EntProtoId EmoteBindActionProtoId = "ADTActionEmoteBindBase"; // ADT-Tweak

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<PlayEmoteMessage>(OnPlayEmote); // ADT-Tweak
    }

    private void OnPlayEmote(PlayEmoteMessage msg, EntitySessionEventArgs args)
    {
        var player = args.SenderSession.AttachedEntity;
        if (!player.HasValue)
            return;

        if (!ProtoMan.Resolve(msg.ProtoId, out var proto) || proto.ChatTriggers.Count == 0)
            return;

        RaiseLocalEvent(player.Value, msg); // ADT-Tweak: share the social panel cooldown and availability checks.
    }
}
