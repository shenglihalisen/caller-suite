using System.Text;
using Avalonia.Threading;
using ClassIsland.MqttCaller.Models;
using ClassIsland.Shared.Helpers;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Client;

namespace ClassIsland.MqttCaller.Services;

/// <summary>
/// MQTT client for MixIO. Connects on app start, auto-reconnects, and dispatches
/// received call messages to <see cref="CallPopupService"/> on the UI thread.
/// </summary>
public class MqttCallService : IAsyncDisposable
{
    private readonly ILogger<MqttCallService> _logger;
    private readonly CallPopupService _popup;
    private readonly PluginSettings _settings;
    private IMqttClient? _client;
    private bool _disposed;
    private CancellationTokenSource? _reconnectCts;

    public bool IsConnected => _client?.IsConnected ?? false;
    public string Status { get; private set; } = "未连接";

    public event EventHandler<string>? StatusChanged;

    private readonly ReceiveLog _receiveLog;

    public MqttCallService(
        ILogger<MqttCallService> logger,
        CallPopupService popup,
        PluginSettings settings,
        ReceiveLog receiveLog)
    {
        _logger = logger;
        _popup = popup;
        _settings = settings;
        _receiveLog = receiveLog;
    }

    public async Task StartAsync()
    {
        await ConnectLoopAsync();
    }

    private async Task ConnectLoopAsync()
    {
        _reconnectCts = new CancellationTokenSource();
        var token = _reconnectCts.Token;

        while (!token.IsCancellationRequested && !_disposed)
        {
            var ok = await TryConnectOnceAsync();
            if (ok)
            {
                // Connected and subscribed; wait until connection drops.
                while (_client?.IsConnected == true && !token.IsCancellationRequested)
                {
                    try { await Task.Delay(1000, token); }
                    catch (TaskCanceledException) { return; }
                }
            }

            if (token.IsCancellationRequested) return;
            SetStatus("连接断开，5 秒后重连…");
            try { await Task.Delay(5000, token); }
            catch (TaskCanceledException) { return; }
        }
    }

    private async Task<bool> TryConnectOnceAsync()
    {
        if (string.IsNullOrWhiteSpace(_settings.User) || string.IsNullOrWhiteSpace(_settings.Password))
        {
            SetStatus("未配置账号或密钥");
            _logger.LogWarning("[MqttCaller] User/password not configured; MQTT disabled.");
            return false;
        }

        try
        {
            SetStatus("正在连接…");
            _client?.Dispose();
            _client = new MqttFactory().CreateMqttClient();

            var builder = new MqttClientOptionsBuilder()
                .WithTcpServer(_settings.Broker, _settings.Port)
                .WithCredentials(_settings.User, _settings.Password)
                .WithClientId($"classisland-mqttcaller-{Guid.NewGuid():N}")
                .WithCleanSession()
                .WithKeepAlivePeriod(TimeSpan.FromSeconds(30))
                .WithTimeout(TimeSpan.FromSeconds(15));

            if (_settings.UseTls)
                builder.WithTlsOptions(o => o.UseTls());

            _client.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;
            _client.DisconnectedAsync += _ =>
            {
                SetStatus("连接已断开");
                return Task.CompletedTask;
            };

            await _client.ConnectAsync(builder.Build());
            SetStatus("已连接");

            var topic = _settings.FullTopic;
            await _client.SubscribeAsync(topic, MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce);
            SetStatus($"已连接 · 订阅 {topic}");
            _logger.LogInformation("[MqttCaller] Connected & subscribed: {Topic}", topic);
            return true;
        }
        catch (Exception ex)
        {
            SetStatus($"连接失败：{ex.Message}");
            _logger.LogError(ex, "[MqttCaller] MQTT connect/subscribe failed");
            return false;
        }
    }

    private async Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        var raw = Encoding.UTF8.GetString(e.ApplicationMessage.PayloadSegment);
        var msg = CallMessageParser.Parse(raw);
        _logger.LogInformation("[MqttCaller] Received: {Content}", msg.Content);

        // Archive locally so history survives broker-side data loss.
        var willSpeak = _settings.SpeechEnabled && msg.Speech;
        _receiveLog.Append(msg, willSpeak, msg.Repeat);

        // Receipt first: the sender should learn about delivery even if the
        // popup later fails to render.
        await PublishAckAsync(msg);

        // UI work must run on the Avalonia UI thread.
        Dispatcher.UIThread.Post(() =>
        {
            if (_settings.SpeechEnabled && msg.Speech)
                _popup.Show(msg, msg.Repeat);
            else
                _popup.Show(msg, 0);
        });
    }

    /// <summary>
    /// Publish a receipt on the ack topic so the sender knows this device
    /// received the call: {"ack":true,"content":"...","ts":...,"source":"PC-NAME"}.
    /// </summary>
    private async Task PublishAckAsync(CallMessage msg)
    {
        if (!_settings.AckEnabled) return;
        if (_client is not { IsConnected: true }) return;

        try
        {
            var payload = System.Text.Json.JsonSerializer.Serialize(new
            {
                ack = true,
                content = msg.Content,
                ts = DateTimeOffset.Now.ToUnixTimeMilliseconds(),
                source = Environment.MachineName
            });

            var message = new MqttApplicationMessageBuilder()
                .WithTopic(_settings.FullAckTopic)
                .WithPayload(payload)
                .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce)
                .Build();

            await _client.PublishAsync(message);
            _logger.LogInformation("[MqttCaller] Ack sent → {Topic}", _settings.FullAckTopic);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[MqttCaller] Failed to publish ack");
        }
    }

    /// <summary>
    /// Re-connect with current settings (called after settings are saved).
    /// </summary>
    public async Task RestartAsync()
    {
        _reconnectCts?.Cancel();
        if (_client is { IsConnected: true })
            await _client.DisconnectAsync();
        await StartAsync();
    }

    private void SetStatus(string status)
    {
        Status = status;
        StatusChanged?.Invoke(this, status);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _reconnectCts?.Cancel();
        if (_client is { IsConnected: true })
            await _client.DisconnectAsync();
        _client?.Dispose();
        _reconnectCts?.Dispose();
    }
}
