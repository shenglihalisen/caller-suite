using System.Speech.Synthesis;
using Microsoft.Extensions.Logging;

namespace ClassIsland.MqttCaller.Services;

/// <summary>
/// Speaks messages using Windows SAPI. Calls are queued so that several
/// announcements arriving at once are all read out instead of cutting each
/// other off. ClassIsland's own ISpeechService has no completion event, which
/// is why SAPI is used directly.
/// </summary>
public class CallSpeechService : IDisposable
{
    private readonly ILogger<CallSpeechService> _logger;
    private readonly SpeechSynthesizer _synth;
    private readonly Queue<Item> _queue = new();

    private int _remaining;
    private string _currentText = "";
    private Action? _onCurrentDone;
    private bool _busy;

    private readonly record struct Item(string Text, int Times, Action? OnDone);

    public CallSpeechService(ILogger<CallSpeechService> logger)
    {
        _logger = logger;
        _synth = new SpeechSynthesizer();
        try { _synth.SetOutputToDefaultAudioDevice(); } catch { /* no audio output */ }
        _synth.SpeakCompleted += OnSpeakCompleted;
    }

    /// <summary>
    /// Queue text to be spoken <paramref name="times"/> times, then invoke
    /// <paramref name="onDone"/>.
    /// </summary>
    public void Speak(string text, int times, Action? onDone)
    {
        if (string.IsNullOrWhiteSpace(text) || times <= 0)
        {
            onDone?.Invoke();
            return;
        }

        _queue.Enqueue(new Item(text, times, onDone));
        _logger.LogInformation("[MqttCaller] Queued speech x{Times}: {Text} (queue={Count})",
            times, text, _queue.Count);

        if (!_busy) StartNext();
    }

    private void StartNext()
    {
        if (_queue.Count == 0)
        {
            _busy = false;
            return;
        }

        var item = _queue.Dequeue();
        _busy = true;
        _currentText = item.Text;
        _remaining = item.Times;
        _onCurrentDone = item.OnDone;

        try { _synth.SpeakAsync(item.Text); }
        catch
        {
            // Synthesis unavailable: still honour the callback.
            FinishCurrent();
        }
    }

    private void OnSpeakCompleted(object? sender, SpeakCompletedEventArgs e)
    {
        if (!_busy) return;

        _remaining--;
        if (_remaining > 0)
        {
            try { _synth.SpeakAsync(_currentText); }
            catch { FinishCurrent(); }
        }
        else
        {
            FinishCurrent();
        }
    }

    private void FinishCurrent()
    {
        var done = _onCurrentDone;
        _onCurrentDone = null;
        _remaining = 0;
        done?.Invoke();
        StartNext();
    }

    /// <summary>Drop everything queued and stop the current utterance.</summary>
    public void Cancel()
    {
        _queue.Clear();
        _busy = false;
        _remaining = 0;
        _onCurrentDone = null;
        try { _synth.SpeakAsyncCancelAll(); } catch { }
    }

    public void SetVolume(int volume) => _synth.Volume = Math.Clamp(volume, 0, 100);

    public void Dispose()
    {
        Cancel();
        _synth.SpeakCompleted -= OnSpeakCompleted;
        _synth.Dispose();
    }
}
