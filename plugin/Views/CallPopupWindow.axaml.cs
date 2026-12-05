using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ClassIsland.Core;
using ClassIsland.MqttCaller.Models;

namespace ClassIsland.MqttCaller.Views;

/// <summary>
/// A call notification popup positioned right below ClassIsland's main floating window.
/// Shows a ClassIsland-style countdown bar and auto-closes when time runs out.
/// </summary>
public partial class CallPopupWindow : Window
{
    private DispatcherTimer? _countdownTimer;
    private DispatcherTimer? _marqueeTimer;
    private Action? _onClosed;
    private DateTime _deadline;
    private TimeSpan _total;
    private readonly PluginSettings _settings;

    // Marquee state
    private double _marqueeOffset;
    private double _marqueeMax;

    public CallPopupWindow(PluginSettings settings)
    {
        _settings = settings;
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>
    /// Raised once the window has a real size, so the service can stack it
    /// accurately instead of guessing its height.
    /// </summary>
    public event EventHandler? ReadyForLayout;

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        ApplyAppearance();
        PositionBelowMainWindow();
        Dispatcher.UIThread.Post(SetupMarquee, DispatcherPriority.Background);

        // Report the measured size so stacking uses real heights, not estimates.
        Dispatcher.UIThread.Post(() => ReadyForLayout?.Invoke(this, EventArgs.Empty),
            DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Close without running the countdown callback. Used when a popup is
    /// evicted from the stack or the app exits.
    /// </summary>
    public void CloseSilently()
    {
        _countdownTimer?.Stop();
        _marqueeTimer?.Stop();
        _onClosed = null;
        Close();
    }

    /// <summary>
    /// Apply user-configured opacity and corner radius.
    /// </summary>
    private void ApplyAppearance()
    {
        Opacity = Math.Clamp(_settings.Opacity, 0.3, 1.0);
        var radius = Math.Clamp(_settings.CornerRadius, 0, 32);
        RootBorder.CornerRadius = new Avalonia.CornerRadius(radius);
        IconBorder.CornerRadius = new Avalonia.CornerRadius(Math.Max(4, radius - 2));
    }

    /// <summary>
    /// Place this popup just below the main floating window, horizontally centered.
    /// Avalonia Position uses physical screen pixels; Bounds uses logical units.
    /// </summary>
    private void PositionBelowMainWindow()
    {
        var main = AppBase.Current.MainWindow;
        if (main is null)
        {
            Position = new PixelPoint(100, 100);
            return;
        }

        var screen = Screens.ScreenFromWindow(main) ?? Screens.Primary;
        if (screen is null)
            return;

        var scaling = screen.Scaling;
        var mainX = main.Position.X;
        var mainY = main.Position.Y;
        var mainW = (int)Math.Round(main.Bounds.Width * scaling);
        var mainH = (int)Math.Round(main.Bounds.Height * scaling);
        var popupW = (int)Math.Round(Bounds.Width * scaling);

        var gap = (int)Math.Round(8 * scaling);
        var x = mainX + (mainW - popupW) / 2;
        var y = mainY + mainH + gap;

        // Keep inside the working area vertically.
        var maxY = screen.WorkingArea.Bottom - (int)Math.Round(Bounds.Height * scaling) - gap;
        if (y > maxY && maxY > screen.WorkingArea.Y)
            y = maxY;

        Position = new PixelPoint(Math.Max(screen.WorkingArea.X, x), Math.Max(screen.WorkingArea.Y, y));
    }

    public void SetContent(string text)
    {
        ContentText.Text = text;
        // Layout not done yet; SetupMarquee runs from OnLoaded's deferred callback.
    }

    /// <summary>
    /// Start horizontal marquee only when the text is wider than its viewport.
    /// Slides left then right, pausing briefly at each end.
    /// </summary>
    private void SetupMarquee()
    {
        _marqueeTimer?.Stop();
        _marqueeOffset = 0;
        MarqueeViewport.Offset = new Vector(0, 0);

        // Estimate from character count - layout measurement is unreliable here
        // (both DesiredSize and Bounds can equal the stretched viewport width).
        var s = ContentText.Text ?? "";
        var textW = s.Sum(c => c > 0x7F ? 24.0 : 13.0);
        var viewW = MarqueeViewport.Bounds.Width;
        if (viewW <= 1) viewW = 400;

        _marqueeMax = Math.Max(0, textW - viewW);
        if (_marqueeMax <= 2) return; // fits, no scrolling

        _marqueeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        _marqueeTimer.Tick += (_, _) =>
        {
            // One-way loop: scroll to the end, then jump back to the start and continue.
            _marqueeOffset += 1.5;
            if (_marqueeOffset >= _marqueeMax) _marqueeOffset = 0;
            MarqueeViewport.Offset = new Vector(_marqueeOffset, 0);
        };
        _marqueeTimer.Start();
    }

    /// <summary>
    /// Start the countdown. The bar shrinks from 100 to 0 over the given duration,
    /// then the window closes and invokes onClosed.
    /// </summary>
    public void StartCountdown(TimeSpan duration, Action? onClosed = null)
    {
        _onClosed = onClosed;
        _total = duration <= TimeSpan.Zero ? TimeSpan.FromSeconds(1) : duration;
        _deadline = DateTime.Now + _total;

        _countdownTimer?.Stop();
        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _countdownTimer.Tick += OnCountdownTick;
        CountdownBar.Value = 100;
        _countdownTimer.Start();
    }

    private void OnCountdownTick(object? sender, EventArgs e)
    {
        var remaining = _deadline - DateTime.Now;
        if (remaining <= TimeSpan.Zero)
        {
            CloseNow();
            return;
        }
        CountdownBar.Value = 100.0 * remaining.TotalMilliseconds / _total.TotalMilliseconds;
    }

    private void CloseButton_OnClick(object? sender, RoutedEventArgs e) => CloseNow();

    private void CloseNow()
    {
        _countdownTimer?.Stop();
        _marqueeTimer?.Stop();
        var callback = _onClosed;
        _onClosed = null;
        callback?.Invoke();
        Close();
    }
}
