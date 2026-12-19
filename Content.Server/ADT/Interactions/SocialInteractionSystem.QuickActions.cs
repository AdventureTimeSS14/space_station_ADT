using System.Linq;
using Content.Shared.Actions;
using Content.Shared.ADT.Actions.Events;
using Content.Shared.ADT.Chat;
using Content.Shared.ADT.Interactions;
using Content.Shared.Chat;
using Content.Shared.Speech.EntitySystems;
using Robust.Shared.Utility;

namespace Content.Server.ADT.Interactions;

public sealed partial class SocialInteractionSystem
{
    [Dependency] private SharedActionsSystem _quickActions = default!;
    [Dependency] private MetaDataSystem _metadata = default!;

    private void InitializeQuickActions()
    {
        SubscribeNetworkEvent<RequestBindEmoteMessage>(OnBindEmote);
        SubscribeNetworkEvent<UnbindEmoteMessage>(OnUnbindEmote);
        SubscribeLocalEvent<SocialPanelComponent, PlayEmoteActionEvent>(OnQuickAction);
        SubscribeLocalEvent<SocialPanelComponent, PlayEmoteMessage>(OnMenuEmote);
    }

    private void OnMenuEmote(Entity<SocialPanelComponent> ent, ref PlayEmoteMessage msg) =>
        TryPerform(ent, ent.Owner, SocialPanelState.EmotePrefix + msg.ProtoId.Id, false);

    private static bool CanBind(in Selection selection) => selection.Emote != null ||
        selection.Action is { RequiresTarget: false } || selection.Custom is { Scope: not SocialScope.Others };

    private void OnBindEmote(RequestBindEmoteMessage msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user || !TryComp<SocialPanelComponent>(user, out var comp) ||
            string.IsNullOrEmpty(msg.Key) || msg.Key.Length > SocialPanelCommand.MaxKeyLength)
            return;

        if (comp.QuickActions.TryGetValue(msg.Key, out var existing) && !TerminatingOrDeleted(existing))
        {
            if (msg.VisibilityOnly)
            {
                if (_quickActions.GetEvent(existing) is PlayEmoteActionEvent bound)
                    bound.Hidden = msg.Hidden;
            }
            else
                Unbind((user, comp), msg.Key, existing);
            return;
        }

        if (msg.VisibilityOnly || !TryGetContext(user, user, out var context) ||
            !TrySelect(context, comp, msg.Key, out var selection) || !CanBind(selection))
            return;

        var name = selection.Custom?.Name ?? (selection.Emote is { } emote
            ? Loc.GetString(emote.Name) : Loc.GetString(selection.Action!.Name));
        var icon = selection.Emote?.Icon ?? new SpriteSpecifier.Texture(SocialPanelState.IconPath(selection.Action?.Icon ?? "custom"));
        EntityUid? action = null;
        if (!_quickActions.AddAction(user, ref action, EmotesMenuSystem.EmoteBindActionProtoId))
            return;

        comp.QuickActions[msg.Key] = action.Value;
        _metadata.SetEntityName(action.Value, name);
        _quickActions.SetIcon(action.Value, icon);
        _quickActions.SetEvent(action.Value, new PlayEmoteActionEvent { Key = msg.Key, Hidden = msg.Hidden });
        _quickActions.SetUseDelay(action.Value, Rules.ActionCooldown);
        if (_timing.CurTime < comp.NextAction)
            _quickActions.SetCooldown(action.Value, comp.NextAction - Rules.ActionCooldown, comp.NextAction);
        _popup.PopupEntity(Loc.GetString("emote-menu-bound", ("emote", name)), user, user);
    }

    private void OnUnbindEmote(UnbindEmoteMessage msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user || !TryComp<SocialPanelComponent>(user, out var comp) ||
            !TryGetEntity(msg.Action, out var action) || _quickActions.GetEvent(action.Value) is not PlayEmoteActionEvent bound ||
            !comp.QuickActions.TryGetValue(bound.Key, out var existing) || action.Value != existing)
            return;

        Unbind((user, comp), bound.Key, existing);
    }

    private void Unbind(Entity<SocialPanelComponent> ent, string key, EntityUid action)
    {
        ent.Comp.QuickActions.Remove(key);
        _popup.PopupEntity(Loc.GetString("emote-menu-already-bound", ("emote", Name(action))), ent, ent);
        _quickActions.RemoveAction(ent.Owner, action);
    }

    private void RefreshQuickActions(Entity<SocialPanelComponent> ent)
    {
        if (ent.Comp.QuickActions.Count == 0)
            return;

        foreach (var (key, action) in ent.Comp.QuickActions.ToArray())
        {
            if (!key.StartsWith(SocialPanelState.OwnPrefix, StringComparison.Ordinal))
                continue;

            if (ent.Comp.Actions.TryGetValue(key[SocialPanelState.OwnPrefix.Length..], out var custom) &&
                custom.Scope != SocialScope.Others)
                _metadata.SetEntityName(action, custom.Name);
            else
                Unbind(ent, key, action);
        }
    }

    private void OnQuickAction(Entity<SocialPanelComponent> ent, ref PlayEmoteActionEvent args)
    {
        if (args.Handled || args.Performer != ent.Owner || !ent.Comp.QuickActions.TryGetValue(args.Key, out var action) ||
            action != args.Action.Owner)
            return;

        args.Handled = TryPerform(ent, ent.Owner, args.Key, args.Hidden);
    }
}
