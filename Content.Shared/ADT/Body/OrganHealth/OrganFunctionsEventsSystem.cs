using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Speech;
using Content.Shared.Speech.EntitySystems;

namespace Content.Shared.ADT.Body.OrganHealth;

public sealed class OrganFunctionsEventsSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OrganFunctionsComponent, CanSeeAttemptEvent>(OnCanSeeAttempt);
        SubscribeLocalEvent<OrganFunctionsComponent, GetBlurEvent>(OnGetBlur);
        SubscribeLocalEvent<OrganFunctionsComponent, SpeakAttemptEvent>(OnSpeakAttempt);
        SubscribeLocalEvent<OrganFunctionsComponent, EmoteEvent>(OnEmote, before: new[] { typeof(VocalSystem) });
        SubscribeLocalEvent<OrganFunctionsComponent, EmoteActionEvent>(OnEmoteAction, before: new[] { typeof(VocalSystem) });
        SubscribeLocalEvent<ADTHeartClusterComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    private void OnRefreshSpeed(Entity<ADTHeartClusterComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.SpeedModifier);
    }

    private void OnCanSeeAttempt(Entity<OrganFunctionsComponent> ent, ref CanSeeAttemptEvent args)
    {
        if (ent.Comp.Blind)
            args.Cancel();
    }

    private void OnGetBlur(Entity<OrganFunctionsComponent> ent, ref GetBlurEvent args)
    {
        args.Blur += ent.Comp.Blur;
    }

    private void OnSpeakAttempt(Entity<OrganFunctionsComponent> ent, ref SpeakAttemptEvent args)
    {
        if (ent.Comp.Mute)
            args.Cancel();
    }

    private void OnEmote(Entity<OrganFunctionsComponent> ent, ref EmoteEvent args)
    {
        if (!ent.Comp.Mute || args.Handled || !args.Emote.Category.HasFlag(EmoteCategory.Vocal))
            return;

        args.Handled = true;
    }

    private void OnEmoteAction(Entity<OrganFunctionsComponent> ent, ref EmoteActionEvent args)
    {
        if (!ent.Comp.Mute || args.Handled)
            return;

        _popup.PopupClient(Loc.GetString("adt-organ-mute-emote"), ent, ent);
        args.Handled = true;
    }
}
