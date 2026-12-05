using Avalonia;
using Avalonia.Threading;
using ClassIsland.Core;
using ClassIsland.MqttCaller.Models;
using ClassIsland.MqttCaller.Views;

namespace ClassIsland.MqttCaller.Services;

/// <summary>
/// Manages up to <see cref="MaxVisible"/> popups stacked below the main
/// floating window. A new call no longer replaces the previous one: cards are
/// laid out one under another and the oldest is dropped once the limit is hit.
/// Speech is queued so simultaneous announcements are all read out.
/// </summary>
public class CallPopupService
{
    private const int MaxVisible = 5;
    private const int SlideDurationMs = 200;

    private readonly CallSpeechService _speech;
    private readonly PluginSettings _settings;
    private readonly List<CallPopupWindow> _windows = new();

    // Slide state: an existing card glides to its slot, a new one is placed.
    private readonly HashSet<CallPopupWindow> _placed = new();
    private readonly Dictionary<CallPopupWindow, DispatcherTimer> _slides = new();
    private readonly Dictionary<CallPopupWindow, PixelPoint> _slideTargets = new();

    public CallPopupService(CallSpeechService speech, PluginSettings settings)
    {
        _speech = speech;
        _settings = settings;
    }

    /// <summary>
    /// Show a call popup. If repeat &gt; 0 the content is spoken that many
    /// times, then the card starts its countdown.
    /// </summary>
    public void Show(CallMessage message, int repeat)
    {
        Dispatcher.UIThread.Post(() => ShowCore(message, repeat));
    }

    private void ShowCore(CallMessage message, int repeat)
    {
        while (_windows.Count >= MaxVisible)
        {
            var oldest = _windows[0];
            _windows.RemoveAt(0);
            oldest.CloseSilently();
        }

        var win = new CallPopupWindow(_settings);
        win.SetContent(message.Content);
        win.Closed += (_, _) => OnWindowClosed(win);
        win.SizeChanged += (_, _) => Relayout();
        win.ReadyForLayout += (_, _) => Relayout();
        _windows.Add(win);
        win.Show();

        Dispatcher.UIThread.Post(Relayout, DispatcherPriority.Loaded);
        Dispatcher.UIThread.Post(Relayout, DispatcherPriority.Background);

        var cts = new CancellationTokenSource();
        win.Closed += (_, _) => cts.Cancel();

        var display = TimeSpan.FromSeconds(Math.Clamp(_settings.DisplaySeconds, 3, 180));
        void StartCountdown()
        {
            if (cts.IsCancellationRequested) return;
            win.StartCountdown(display);
        }

        if (repeat > 0)
            _speech.Speak(message.Content, repeat, () => Dispatcher.UIThread.Post(StartCountdown));
        else
            StartCountdown();
    }

    private void OnWindowClosed(CallPopupWindow win)
    {
        StopSlide(win);
        _placed.Remove(win);
        if (_windows.Remove(win))
            Relayout();
    }

    /// <summary>
    /// Move a card to its slot. Existing cards glide there with an ease-out
    /// curve so older entries visibly slide instead of teleporting.
    /// </summary>
    private void MoveTo(CallPopupWindow win, PixelPoint target)
    {
        var isNew = !_placed.Contains(win);
        _placed.Add(win);

        if (_slideTargets.TryGetValue(win, out var pending) && pending == target)
            return;

        if (isNew || win.Position == target)
        {
            StopSlide(win);
            win.Position = target;
            return;
        }

        StopSlide(win);

        var from = win.Position;
        var startedAt = DateTime.UtcNow;
        _slideTargets[win] = target;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        timer.Tick += (_, _) =>
        {
            var t = (DateTime.UtcNow - startedAt).TotalMilliseconds / SlideDurationMs;
            if (t >= 1)
            {
                win.Position = target;
                StopSlide(win);
                return;
            }

            var e = 1 - Math.Pow(1 - t, 3);   // ease-out cubic
            win.Position = new PixelPoint(
                (int)Math.Round(from.X + (target.X - from.X) * e),
                (int)Math.Round(from.Y + (target.Y - from.Y) * e));
        };

        _slides[win] = timer;
        timer.Start();
    }

    private void StopSlide(CallPopupWindow win)
    {
        if (_slides.Remove(win, out var timer))
            timer.Stop();
        _slideTargets.Remove(win);
    }

    /// <summary>
    /// Stack the cards below the main floating window, newest nearest the
    /// window. If the stack would run off-screen it is shifted upward.
    /// </summary>
    public void Relayout()
    {
        if (_windows.Count == 0) return;

        var screens = _windows[0].Screens;
        var main = AppBase.Current.MainWindow;
        var screen = (main is not null ? screens.ScreenFromWindow(main) : null)
                     ?? screens.Primary ?? screens.All.FirstOrDefault();
        if (screen is null) return;

        var wa = screen.WorkingArea;
        var scaling = screen.Scaling <= 0 ? 1.0 : screen.Scaling;
        var gap = (int)Math.Round(8 * scaling);
        var margin = (int)Math.Round(8 * scaling);

        // Measure first: heights vary with content.
        var heights = new int[_windows.Count];
        var widths = new int[_windows.Count];
        var totalH = 0;
        for (var i = 0; i < _windows.Count; i++)
        {
            var b = _windows[i].Bounds;
            heights[i] = b.Height > 0 ? (int)Math.Round(b.Height * scaling) : (int)Math.Round(180 * scaling);
            widths[i] = b.Width > 0 ? (int)Math.Round(b.Width * scaling) : (int)Math.Round(620 * scaling);
            totalH += heights[i];
        }
        totalH += gap * Math.Max(0, _windows.Count - 1);

        int x, startY;
        if (main is not null)
        {
            var mainW = (int)Math.Round(main.Bounds.Width * scaling);
            var mainH = (int)Math.Round(main.Bounds.Height * scaling);
            x = main.Position.X + (mainW - widths[0]) / 2;
            startY = main.Position.Y + mainH + margin;
        }
        else
        {
            x = wa.X + (wa.Width - widths[0]) / 2;
            startY = wa.Y + margin;
        }

        // Pull the whole stack up if it would overflow the bottom edge.
        if (startY + totalH > wa.Bottom - margin)
            startY = Math.Max(wa.Y + margin, wa.Bottom - margin - totalH);

        var y = startY;
        for (var i = 0; i < _windows.Count; i++)   // oldest first, newest at the bottom
        {
            var w = widths[i];
            var xi = main is not null ? x : wa.X + (wa.Width - w) / 2;
            MoveTo(_windows[i], new PixelPoint(xi, y));
            y += heights[i] + gap;
        }
    }

    /// <summary>Close every visible popup.</summary>
    public void CloseCurrent()
    {
        foreach (var w in _windows.ToList())
        {
            StopSlide(w);
            _placed.Remove(w);
            w.CloseSilently();
        }
        _windows.Clear();
        _speech.Cancel();
    }
}
