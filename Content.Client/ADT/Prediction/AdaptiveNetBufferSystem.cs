using Content.Shared.ADT.CCVar;
using Content.Shared.ADT.Prediction;
using Robust.Client.GameStates;
using Robust.Client.Timing;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client.ADT.Prediction;

public sealed partial class AdaptiveNetBufferSystem : EntitySystem
{
    [Dependency] private IClientGameStateManager _stateManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IClientGameTiming _timing = default!;

    private const int MinBuffer = 0;
    private const int MaxBuffer = 4;
    private const int MinBias = 0;
    private const int MaxBias = 4;
    private const float StarveRatioToGrow = 0.02f;
    private const float LateRatioToGrow = 0.01f;
    private const int CalmWindowsToShrink = 3;
    private const int SpareStatesToShrink = 2;
    private const int SpareLeadToShrink = 2;

    private static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    private sealed class Knob(CVarDef<int> def)
    {
        public readonly CVarDef<int> Def = def;
        public bool Overridden;
        public bool Pinned;
        public bool Applying;
    }

    private readonly Knob _buffer = new(CVars.NetBufferSize);
    private readonly Knob _bias = new(CVars.NetPredictTickBias);

    private bool _enabled;

    private TimeSpan _windowEnd;
    private int _samples;
    private int _starved;
    private int _minSpare = int.MaxValue;
    private GameTick _lastRealTick;
    private int _calmBufferWindows;
    private int _calmBiasReports;
    private bool _bufferCooldown;
    private bool _biasCooldown;

    public bool BufferPinned => _buffer.Pinned;
    public bool BiasPinned => _bias.Pinned;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CVars.NetBufferSize, _ => OnKnobChanged(_buffer));
        Subs.CVar(_cfg, CVars.NetPredictTickBias, _ => OnKnobChanged(_bias));
        Subs.CVar(_cfg, ADTCCVars.AdaptiveNetBuffer, OnEnabledChanged, true);
        SubscribeNetworkEvent<NetBufferFeedbackEvent>(OnFeedback);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        Restore(_buffer);
        Restore(_bias);
    }

    private void OnKnobChanged(Knob knob)
    {
        if (knob.Applying || !_enabled)
            return;

        knob.Pinned = true;
        Restore(knob);
    }

    private void OnEnabledChanged(bool value)
    {
        _enabled = value;
        if (!value)
        {
            Restore(_buffer);
            Restore(_bias);
        }
        else
        {
            _buffer.Pinned = false;
            _bias.Pinned = false;
        }

        ResetWindow();
        _calmBufferWindows = 0;
        _calmBiasReports = 0;
    }

    private void Restore(Knob knob)
    {
        if (!knob.Overridden)
            return;

        knob.Applying = true;
        _cfg.OverrideDefault(knob.Def, knob.Def.DefaultValue);
        knob.Applying = false;
        knob.Overridden = false;
    }

    private bool TryApply(Knob knob, int value)
    {
        if (knob.Pinned || value == _cfg.GetCVar(knob.Def))
            return false;

        if (!knob.Overridden && _cfg.GetCVar(knob.Def) != knob.Def.DefaultValue)
        {
            knob.Pinned = true;
            return false;
        }

        knob.Applying = true;
        _cfg.OverrideDefault(knob.Def, value);
        knob.Applying = false;
        knob.Overridden = true;

        if (_cfg.GetCVar(knob.Def) == value)
            return true;

        knob.Pinned = true;
        Restore(knob);
        return false;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_enabled || !_timing.IsFirstTimePredicted)
            return;

        var realTick = _timing.LastRealTick;
        var spare = _stateManager.GetApplicableStateCount();
        _samples++;
        if (realTick == _lastRealTick)
            _starved++;

        _lastRealTick = realTick;

        if (spare < _minSpare)
            _minSpare = spare;

        if (_timing.CurTime < _windowEnd)
            return;

        EvaluateBuffer();
        ResetWindow();
    }

    private void ResetWindow()
    {
        _windowEnd = _timing.CurTime + Window;
        _samples = 0;
        _starved = 0;
        _minSpare = int.MaxValue;
    }

    private void EvaluateBuffer()
    {
        if (_samples == 0 || _buffer.Pinned)
            return;

        if (_bufferCooldown)
        {
            _bufferCooldown = false;
            return;
        }

        var buffer = _cfg.GetCVar(CVars.NetBufferSize);
        var starveRatio = (float) _starved / _samples;

        if (starveRatio > StarveRatioToGrow)
        {
            _calmBufferWindows = 0;
            SetBuffer(buffer + 1);
            return;
        }

        if (_starved > 0 || _minSpare < SpareStatesToShrink)
        {
            _calmBufferWindows = 0;
            return;
        }

        if (++_calmBufferWindows < CalmWindowsToShrink)
            return;

        _calmBufferWindows = 0;
        SetBuffer(buffer - 1);
    }

    private void OnFeedback(NetBufferFeedbackEvent ev)
    {
        if (!_enabled || _bias.Pinned || ev.Total == 0 || !_stateManager.IsPredictionEnabled)
            return;

        if (_biasCooldown)
        {
            _biasCooldown = false;
            return;
        }

        var bias = _cfg.GetCVar(CVars.NetPredictTickBias);
        var lateRatio = (float) ev.Late / ev.Total;

        if (lateRatio > LateRatioToGrow)
        {
            _calmBiasReports = 0;
            SetBias(bias + 1);
            return;
        }

        if (ev.Late > 0 || ev.MinLead < SpareLeadToShrink)
        {
            _calmBiasReports = 0;
            return;
        }

        if (++_calmBiasReports < CalmWindowsToShrink)
            return;

        _calmBiasReports = 0;
        SetBias(bias - 1);
    }

    private void SetBuffer(int value)
    {
        if (!TryApply(_buffer, Math.Clamp(value, MinBuffer, MaxBuffer)))
            return;

        _bufferCooldown = true;
        _biasCooldown = true;
    }

    private void SetBias(int value)
    {
        if (TryApply(_bias, Math.Clamp(value, MinBias, MaxBias)))
            _biasCooldown = true;
    }
}
