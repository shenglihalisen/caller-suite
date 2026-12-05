using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Controls;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.MqttCaller.Models;
using ClassIsland.MqttCaller.Services;
using ClassIsland.Shared.Helpers;
using System.IO;

namespace ClassIsland.MqttCaller.Views;

[SettingsPageInfo("classisland.mqttcaller.settings", "MQTT 喊人",
    SettingsPageCategory.External)]
public partial class SettingsPage : SettingsPageBase
{
    private readonly PluginSettings _settings;
    private readonly MqttCallService _mqtt;
    private readonly ReceiveLog _receiveLog;
    private readonly string _configFolder;

    public SettingsPage(PluginSettings settings, MqttCallService mqtt, PluginContext context, ReceiveLog receiveLog)
    {
        _settings = settings;
        _mqtt = mqtt;
        _receiveLog = receiveLog;
        _configFolder = context.ConfigFolder;
        InitializeComponent();

        BrokerBox.Text = _settings.Broker;
        PortBox.Value = _settings.Port;
        TlsCheck.IsChecked = _settings.UseTls;
        UserBox.Text = _settings.User;
        PasswordBox.Text = _settings.Password;
        ProjectBox.Text = _settings.Project;
        TopicBox.Text = _settings.Topic;
        SpeechCheck.IsChecked = _settings.SpeechEnabled;
        RepeatSlider.Value = Math.Clamp(_settings.DefaultRepeat, 1, 10);
        DurationSlider.Value = Math.Clamp(_settings.DisplaySeconds, 3, 180);
        OpacitySlider.Value = Math.Clamp(_settings.Opacity, 0.3, 1.0);
        CornerSlider.Value = Math.Clamp(_settings.CornerRadius, 0, 32);
        AckCheck.IsChecked = _settings.AckEnabled;
        AckTopicBox.Text = _settings.AckTopic;
        UpdateFullTopicHint();
        UpdateStatus();
        LoadReceiveLog();

        // Live preview: every slider move updates the sample card and its label.
        OpacitySlider.ValueChanged += (_, _) => UpdatePreview();
        CornerSlider.ValueChanged += (_, _) => UpdatePreview();
        DurationSlider.ValueChanged += (_, _) => UpdatePreview();
        RepeatSlider.ValueChanged += (_, _) => UpdatePreview();
        UpdatePreview();

        TopicBox.TextChanged += (_, _) => UpdateFullTopicHint();
        if (AckTopicBox is not null)
            AckTopicBox.TextChanged += (_, _) => UpdateFullTopicHint();
        UserBox.TextChanged += (_, _) => UpdateFullTopicHint();
        ProjectBox.TextChanged += (_, _) => UpdateFullTopicHint();
        _mqtt.StatusChanged += (_, _) => Dispatcher.UIThread.Post(UpdateStatus);
    }

    private void UpdateFullTopicHint()
    {
        var user = UserBox.Text?.Trim() ?? "";
        var project = ProjectBox.Text?.Trim() ?? "";
        var topic = TopicBox.Text?.Trim() ?? "";
        FullTopicHint.Text = !string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(project)
            ? $"完整主题：{user}/{project}/{topic}"
            : $"完整主题：{topic}（填写账号和项目名后自动拼接）";

        if (AckHint is not null)
        {
            var callTopic = !string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(project)
                ? $"{user}/{project}/{topic}"
                : topic;
            var ack = AckTopicBox?.Text?.Trim() ?? "";
            AckHint.Text = $"回执将发布到：{(ack.Length > 0 ? ack : callTopic + "_ack")}";
        }
    }

    /// <summary>
    /// Reflect the current slider values in the preview card and value labels.
    /// Opacity is applied to the card background only, matching the real popup.
    /// </summary>
    private void UpdatePreview()
    {
        if (PreviewCard is null) return;

        var op = Math.Clamp(OpacitySlider.Value, 0.3, 1.0);
        var radius = Math.Clamp(CornerSlider.Value, 0, 32);

        PreviewCard.Background = new Avalonia.Media.SolidColorBrush(
            Avalonia.Media.Color.Parse("#FFFFFF"), op);
        PreviewCard.BorderBrush = new Avalonia.Media.SolidColorBrush(
            Avalonia.Media.Color.Parse("#FFFFFF"), op * 0.45);
        PreviewCard.CornerRadius = new Avalonia.CornerRadius(radius);

        OpacityValue.Text = $"{op:0.00}";
        CornerValue.Text = $"{radius:0}";
        DurationValue.Text = $"{(int)DurationSlider.Value} 秒";
        RepeatValue.Text = $"{(int)RepeatSlider.Value} 次";
    }

    private void UpdateStatus() => StatusText.Text = _mqtt.Status;

    /// <summary>Populate the local receive archive list.</summary>
    private void LoadReceiveLog()
    {
        if (LogList is null) return;
        var entries = _receiveLog.LoadRecent(20);
        LogList.ItemsSource = entries;
        LogSummary.Text = entries.Count == 0
            ? "暂无记录。收到喊话后会自动存档到本地。"
            : $"共 {_receiveLog.Count()} 条 · 存档位置：{_receiveLog.FilePath}";
    }

    private void RefreshLog_OnClick(object? sender, RoutedEventArgs e) => LoadReceiveLog();

    private void SaveButton_OnClick(object? sender, RoutedEventArgs e)
    {
        _settings.Broker = BrokerBox.Text?.Trim() ?? "mixio.mixly.cn";
        _settings.Port = (int)(PortBox.Value ?? 1883);
        _settings.UseTls = TlsCheck.IsChecked ?? false;
        _settings.User = UserBox.Text?.Trim() ?? "";
        _settings.Password = PasswordBox.Text ?? "";
        _settings.Project = ProjectBox.Text?.Trim() ?? "";
        _settings.Topic = TopicBox.Text?.Trim() ?? "call";
        _settings.SpeechEnabled = SpeechCheck.IsChecked ?? true;
        _settings.DefaultRepeat = Math.Clamp((int)RepeatSlider.Value, 1, 10);
        _settings.DisplaySeconds = Math.Clamp((int)DurationSlider.Value, 3, 180);
        _settings.Opacity = Math.Clamp(OpacitySlider.Value, 0.3, 1.0);
        _settings.CornerRadius = Math.Clamp((int)CornerSlider.Value, 0, 32);
        _settings.AckEnabled = AckCheck.IsChecked ?? true;
        _settings.AckTopic = AckTopicBox.Text?.Trim() ?? "";

        var path = Path.Combine(_configFolder, "Settings.json");
        ConfigureFileHelper.SaveConfig(path, _settings);
        _ = CommonTaskDialogs.ShowDialog("MQTT 喊人", "设置已保存，正在重连 MQTT…");

        _ = _mqtt.RestartAsync();
    }
}
