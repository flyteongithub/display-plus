using System.Windows.Threading;
using DisplayPlus.App.Mvvm;
using DisplayPlus.App.Services;
using DisplayPlus.Core;
using DisplayPlus.Core.Ddc;
using DisplayPlus.Core.Models;

namespace DisplayPlus.App.ViewModels;

/// <summary>Brightness, contrast and input for the selected display, over DDC/CI.</summary>
internal sealed class MonitorControlsViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly DispatcherTimer _sendTimer;
    private readonly Dictionary<byte, uint> _pending = [];
    private DisplayInfo? _display;
    private int _loadVersion;
    private bool _isLoading;
    private bool _isSupported;
    private bool _hasBrightness;
    private bool _hasContrast;
    private double _brightness;
    private double _brightnessMax = 100;
    private double _contrast;
    private double _contrastMax = 100;
    private IReadOnlyList<InputChoice> _inputs = [];
    private InputChoice? _selectedInput;
    private string _message = "";
    private bool _suppress;

    public MonitorControlsViewModel(AppHost host)
    {
        _host = host;

        // Sliders fire constantly while dragging. Send the latest value a few times a second at most.
        _sendTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        _sendTimer.Tick += async (_, _) => await FlushAsync();
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool IsSupported
    {
        get => _isSupported;
        private set => SetProperty(ref _isSupported, value);
    }

    public string Message
    {
        get => _message;
        private set => SetProperty(ref _message, value);
    }

    public bool HasBrightness
    {
        get => _hasBrightness;
        private set => SetProperty(ref _hasBrightness, value);
    }

    public bool HasContrast
    {
        get => _hasContrast;
        private set => SetProperty(ref _hasContrast, value);
    }

    public bool HasInputs => Inputs.Count > 1;

    public double Brightness
    {
        get => _brightness;
        set
        {
            if (SetProperty(ref _brightness, Math.Round(value)))
            {
                OnPropertyChanged(nameof(BrightnessText));
                Queue(VcpCode.Brightness, (uint)_brightness);
            }
        }
    }

    public double BrightnessMax
    {
        get => _brightnessMax;
        private set => SetProperty(ref _brightnessMax, value);
    }

    public string BrightnessText => $"{_brightness:0}";

    public double Contrast
    {
        get => _contrast;
        set
        {
            if (SetProperty(ref _contrast, Math.Round(value)))
            {
                OnPropertyChanged(nameof(ContrastText));
                Queue(VcpCode.Contrast, (uint)_contrast);
            }
        }
    }

    public double ContrastMax
    {
        get => _contrastMax;
        private set => SetProperty(ref _contrastMax, value);
    }

    public string ContrastText => $"{_contrast:0}";

    public IReadOnlyList<InputChoice> Inputs
    {
        get => _inputs;
        private set
        {
            SetProperty(ref _inputs, value);
            OnPropertyChanged(nameof(HasInputs));
        }
    }

    public InputChoice? SelectedInput
    {
        get => _selectedInput;
        set
        {
            if (SetProperty(ref _selectedInput, value) && value is not null && !_suppress && _display is { } display)
            {
                _ = _host.Monitors.SetAsync(display, VcpCode.InputSource, (uint)value.Value);
            }
        }
    }

    public async Task LoadAsync(DisplayInfo? display)
    {
        await FlushAsync();
        _display = display;
        var version = ++_loadVersion;

        IsSupported = false;
        if (display is not { IsActive: true })
        {
            IsLoading = false;
            Message = display is null ? "" : "Turn this display on to change its brightness or input.";
            return;
        }

        IsLoading = true;
        Message = "Asking the display for its settings...";
        MonitorControls? controls;
        try
        {
            controls = await _host.Monitors.ReadAsync(display);
        }
        catch (Exception)
        {
            controls = null;
        }

        // Someone picked another display while this one was answering.
        if (version != _loadVersion)
        {
            return;
        }

        IsLoading = false;
        if (controls is null)
        {
            Message = "This display doesn't answer DDC/CI, so its brightness and input can't be changed from here. Most TVs don't, and some monitors have it turned off in their own menu.";
            return;
        }

        _suppress = true;
        try
        {
            HasBrightness = controls.Brightness is not null;
            if (controls.Brightness is { } b)
            {
                BrightnessMax = Math.Max(1, b.Maximum);
                _brightness = b.Current;
                OnPropertyChanged(nameof(Brightness));
                OnPropertyChanged(nameof(BrightnessText));
            }

            HasContrast = controls.Contrast is not null;
            if (controls.Contrast is { } c)
            {
                ContrastMax = Math.Max(1, c.Maximum);
                _contrast = c.Current;
                OnPropertyChanged(nameof(Contrast));
                OnPropertyChanged(nameof(ContrastText));
            }

            var inputs = controls.Inputs.ToList();
            if (controls.Input is { } current && !inputs.Contains(current))
            {
                inputs.Insert(0, current);
            }

            Inputs = inputs.Select(v => new InputChoice(v)).ToList();
            SelectedInput = controls.Input is { } now ? new InputChoice(now) : null;
            _pending.Clear();
        }
        finally
        {
            _suppress = false;
        }

        IsSupported = true;
        Message = "";
    }

    private void Queue(byte code, uint value)
    {
        if (_suppress)
        {
            return;
        }

        _pending[code] = value;
        if (!_sendTimer.IsEnabled)
        {
            _sendTimer.Start();
        }
    }

    private async Task FlushAsync()
    {
        _sendTimer.Stop();
        if (_display is not { } display || _pending.Count == 0)
        {
            return;
        }

        var batch = _pending.ToList();
        _pending.Clear();
        foreach (var (code, value) in batch)
        {
            await _host.Monitors.SetAsync(display, code, value);
        }
    }
}
