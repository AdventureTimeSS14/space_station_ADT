using Content.Shared.Holopad;

namespace Content.Client.Chat.UI;

public abstract partial class SpeechBubble
{
    protected bool IsHolopad => _entityManager.HasComponent<HolopadComponent>(_senderEntity);
}
