using Content.Server.Administration.Logs;
using Content.Shared.ADT.Silicons.StationAiOverhaul;
using Content.Shared.Database;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Silicons.StationAiOverhaul;

public sealed partial class StationAiExtensionSystem : EntitySystem
{
    [Dependency] private StationAiProjectsSystem _projects = default!;
    [Dependency] private StationAiEffectsSystem _effects = default!;
    [Dependency] private SharedStationAiSystem _ai = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StationAiBrainComponent, StationAiExtensionActionEvent>(OnAction);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiExtensionTargetEvent>(OnTarget);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiExtensionWorldEvent>(OnWorld);
        SubscribeLocalEvent<StationAiBrainComponent, StationAiExtensionMessage>(OnMessage);
        SubscribeLocalEvent<StationAiExtensionComponent, ComponentShutdown>(OnShutdown);
        InitializeCore();
        InitializeSensors();
        InitializeStation();
    }

    private void OnShutdown(Entity<StationAiExtensionComponent> ent, ref ComponentShutdown args)
    {
        RestoreCore(ent.Comp);
        ClearMonitoringSubscriptions(ent, ent.Comp);
    }

    internal void RefreshExtensions()
    {
        _effects.UpdateIntercomLinks();
        _effects.UpdatePerimeter();
        UpdateStationEffects();
        var brains = EntityQueryEnumerator<StationAiExtensionComponent, StationAiProjectsComponent>();
        while (brains.MoveNext(out var brain, out var data, out var projects))
        {
            UpdateSensors(brain, data, projects);
            if (_ui.IsUiOpen(brain, StationAiExtensionUiKey.Key, brain))
                SendState(brain, data, projects);
        }
    }

    private void OnAction(Entity<StationAiBrainComponent> ent, ref StationAiExtensionActionEvent args)
    {
        if (args.Handled)
            return;
        var data = EnsureComp<StationAiExtensionComponent>(ent);
        if (args.Project == AiProjectId.Dormancy && data.Dormant)
        {
            SetDormant(ent, data, false);
            args.Handled = true;
            return;
        }
        if (args.Project is AiProjectId.CoreOverdrive or AiProjectId.Dormancy)
        {
            if (!_projects.TryConsumeCharge(ent, args.Project))
                return;
            if (args.Project == AiProjectId.CoreOverdrive)
            {
                var duration = Comp<StationAiProjectsComponent>(ent).Modifier(AiModifier.OverdriveDuration);
                data.OverdriveUntil = _timing.CurTime + TimeSpan.FromSeconds(duration);
            }
            else
                SetDormant(ent, data, true);
            args.Handled = true;
            _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent)} activated {args.Project}");
            return;
        }
        if (!_projects.IsRunning(ent, args.Project) || args.Project is not (AiProjectId.ComputeBank or AiProjectId.LawHistory))
            return;
        args.Handled = OpenProgramUi(ent, data, args.Project);
    }

    private void OnTarget(Entity<StationAiBrainComponent> ent, ref StationAiExtensionTargetEvent args)
    {
        if (args.Handled || !_projects.IsRunning(ent, args.Project) || !_effects.Visible(ent, args.Target))
            return;
        var data = EnsureComp<StationAiExtensionComponent>(ent);
        switch (args.Project)
        {
            case AiProjectId.MotionTracking:
                args.Handled = ToggleTracking(ent, data, args.Target);
                break;
            case AiProjectId.MedicalWatch:
                args.Handled = TogglePatient(ent, data, args.Target);
                break;
        }
    }

    private void OnWorld(Entity<StationAiBrainComponent> ent, ref StationAiExtensionWorldEvent args)
    {
        if (args.Handled)
            return;
        if (!_ai.TryGetCore(ent, out var core) || core.Comp?.RemoteEntity is not { } eye ||
            Transform(eye).GridUid != Transform(ent).GridUid || !_ai.IsOnCamera(ent, eye))
            return;
        var target = args.Target;
        if (args.Project == AiProjectId.EmergencyLighting)
        {
            args.Handled = LightRoom(ent, target);
            return;
        }
        if (_transform.GetGrid(target) != Transform(ent).GridUid || !_ai.IsOnCamera(ent, target))
            return;
        if (args.Project == AiProjectId.CameraSpeech && _projects.IsRunning(ent, args.Project))
        {
            if (FindSpeaker(ent, target, args.Radius) is not { } camera)
                return;
            var data = EnsureComp<StationAiExtensionComponent>(ent);
            data.SpeechCamera = camera;
            args.Handled = OpenProgramUi(ent, data, args.Project);
        }
        else if (args.Project == AiProjectId.DispatchBot && _projects.CanUseAbility(ent, args.Project))
        {
            var data = EnsureComp<StationAiExtensionComponent>(ent);
            data.BotDestination = target;
            args.Handled = OpenProgramUi(ent, data, args.Project);
        }
    }

    private void OnMessage(Entity<StationAiBrainComponent> ent, ref StationAiExtensionMessage msg)
    {
        if (msg.Actor != ent.Owner || msg.UiKey is not StationAiExtensionUiKey.Key ||
            !_ui.IsUiOpen(ent.Owner, StationAiExtensionUiKey.Key, ent.Owner))
            return;
        var data = EnsureComp<StationAiExtensionComponent>(ent);
        switch (msg.Command)
        {
            case StationAiExtensionCommand.Spend:
                SpendReserve(ent, msg.Project);
                break;
            case StationAiExtensionCommand.Speak:
                SpeakThroughCamera(ent, msg.Text);
                break;
            case StationAiExtensionCommand.Dispatch when msg.Target is { } target && TryGetEntity(target, out var bot):
                Dispatch(ent, bot.Value);
                break;
            case StationAiExtensionCommand.Wake when data.Dormant:
                SetDormant(ent, data, false);
                break;
        }
        SendState(ent, data);
    }

    private bool OpenProgramUi(EntityUid brain, StationAiExtensionComponent data, AiProjectId page)
    {
        data.RequestedPage = page;
        data.UiRevision++;
        if (!_ui.TryOpenUi(brain, StationAiExtensionUiKey.Key, brain) && !_ui.IsUiOpen(brain, StationAiExtensionUiKey.Key, brain))
            return false;
        SendState(brain, data);
        return true;
    }

    private void SendState(EntityUid brain, StationAiExtensionComponent data, StationAiProjectsComponent? projects = null)
    {
        if (!Resolve(brain, ref projects))
            return;

        var online = projects.Connected && projects.ExtensionCpuFactor > 0 && _projects.TryGetGrid(brain, out _);
        var canBank = online && projects.Projects[AiProjectId.ComputeBank].Running;
        var state = new StationAiExtensionState
        {
            RequestedPage = data.RequestedPage,
            UiRevision = data.UiRevision,
            Reserve = canBank ? data.Reserve : 0,
            Dormant = data.Dormant,
            CanSpeak = online && projects.Projects[AiProjectId.CameraSpeech].Running &&
                       data.SpeechCamera is { } camera && IsActiveSpeaker(brain, camera),
            CanBank = canBank,
            CanReadLaws = online && projects.Projects[AiProjectId.LawHistory].Running,
            SelectingBot = data.BotDestination != null,
        };
        if (state.CanReadLaws)
            state.Laws.AddRange(data.LawHistory);
        if (canBank)
            state.Jobs = _projects.GetReserveJobs(projects);
        if (online && data.BotDestination != null && StationAiProjectsSystem.HasCharge(projects, AiProjectId.DispatchBot))
            GetAvailableBots(brain, state.Bots);
        _ui.SetUiState(brain, StationAiExtensionUiKey.Key, state);
    }
}
