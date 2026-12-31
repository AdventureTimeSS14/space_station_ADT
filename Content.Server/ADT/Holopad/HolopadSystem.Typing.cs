using Content.Shared.Chat.TypingIndicator;
using Content.Shared.Holopad;

namespace Content.Server.Holopad;

public sealed partial class HolopadSystem
{
    private void InitializeAdtTyping()
    {
        SubscribeLocalEvent<HolopadUserComponent, TypingIndicatorStateChangedEvent>(OnAdtTypingChanged);
    }

    private void OnAdtTypingChanged(EntityUid uid, HolopadUserComponent component, TypingIndicatorStateChangedEvent args)
    {
        foreach (var source in component.LinkedHolopads)
        {
            foreach (var receiver in GetLinkedHolopads(source))
            {
                if (receiver.Comp.Hologram is { } hologram)
                    _appearanceSystem.SetData(hologram, TypingIndicatorVisuals.State, args.NewState);
            }
        }
    }

    private void SyncAdtTyping(EntityUid hologram, EntityUid? user)
    {
        var state = TypingIndicatorState.None;
        if (user is { } uid)
            _appearanceSystem.TryGetData(uid, TypingIndicatorVisuals.State, out state);
        _appearanceSystem.SetData(hologram, TypingIndicatorVisuals.State, state);
    }
}
