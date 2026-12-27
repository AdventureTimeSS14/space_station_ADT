using Content.Client.ADT.Instruments.UI;
using Content.Shared.ADT.CCVar;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;

namespace Content.Client.Instruments.UI;

public sealed partial class InstrumentBoundUserInterface
{
    [Dependency] private IConfigurationManager _adtCfg = default!;

    private LegacyInstrumentMenu? _legacyMenu;
    private LegacyBandMenu? _legacyBandMenu;
    private LegacyChannelsMenu? _legacyChannelsMenu;

    private bool TryOpenLegacyMenu()
    {
        if (!_adtCfg.GetCVar(ADTCCVars.LegacyMidiMenu) ||
            !EntMan.TryGetComponent<InstrumentComponent>(Owner, out var instrument))
        {
            return false;
        }

        _legacyMenu = this.CreateWindow<LegacyInstrumentMenu>();
        _legacyMenu.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _legacyMenu.PlayCheck = PlayCheck;
        _legacyMenu.OnOpenBand += OpenLegacyBandMenu;
        _legacyMenu.OnCloseBands += CloseLegacyBandMenu;
        _legacyMenu.OnOpenChannels += OpenLegacyChannelsMenu;
        _legacyMenu.OnCloseChannels += CloseLegacyChannelsMenu;
        _legacyMenu.SetMidiAvailability(_midiManager.IsAvailable);
        _legacyMenu.SetInstrument((Owner, instrument));

        _instruments.OnChannelsUpdated += UpdateLegacyChannels;
        return true;
    }

    private void DisposeLegacyMenu()
    {
        if (_legacyMenu == null)
            return;

        _instruments.OnChannelsUpdated -= UpdateLegacyChannels;

        if (EntMan.TryGetComponent<InstrumentComponent>(Owner, out var instrument))
            _legacyMenu.RemoveInstrument(instrument);

        CloseLegacyBandMenu();
        CloseLegacyChannelsMenu();
        _legacyMenu = null;
    }

    private void OpenLegacyBandMenu()
    {
        if (_legacyBandMenu == null)
        {
            _legacyBandMenu = new LegacyBandMenu();
            _legacyBandMenu.OnRefresh += OnRefreshBandsRequest;
            _legacyBandMenu.OnMasterSelected += OnSetBandMasterRequest;
        }

        if (EntMan.TryGetComponent<InstrumentComponent>(Owner, out var instrument))
            _legacyBandMenu.Master = instrument.Master;

        OnRefreshBandsRequest();
        _legacyBandMenu.OpenCenteredLeft();
    }

    private void CloseLegacyBandMenu()
    {
        if (_legacyBandMenu?.IsOpen == true)
            _legacyBandMenu.Close();
    }

    private void OpenLegacyChannelsMenu()
    {
        if (_legacyChannelsMenu == null)
        {
            _legacyChannelsMenu = new LegacyChannelsMenu();
            _legacyChannelsMenu.OnRefresh += UpdateLegacyChannels;
            _legacyChannelsMenu.OnChannelToggled += OnSwitchFilteredChannel;
        }

        _legacyChannelsMenu.OpenCenteredRight();
        UpdateLegacyChannels();
    }

    private void CloseLegacyChannelsMenu()
    {
        if (_legacyChannelsMenu?.IsOpen == true)
            _legacyChannelsMenu.Close();
    }

    private void UpdateLegacyChannels()
    {
        if (_legacyChannelsMenu?.IsOpen != true ||
            !EntMan.TryGetComponent<InstrumentComponent>(Owner, out var instrument))
        {
            return;
        }

        _legacyChannelsMenu.Populate(instrument.FilteredChannels, ResolveActiveInstrument(instrument)?.Tracks ?? []);
    }
}
