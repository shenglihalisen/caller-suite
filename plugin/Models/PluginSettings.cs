using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ClassIsland.MqttCaller.Models;

/// <summary>
/// Persisted plugin settings. Credentials are never baked into the package;
/// the user fills them in the settings page.
/// Implements INotifyPropertyChanged directly to avoid any CommunityToolkit
/// version conflicts with the ClassIsland host.
/// </summary>
public class PluginSettings : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    private string _broker = "mixio.mixly.cn";
    public string Broker
    {
        get => _broker;
        set => SetProperty(ref _broker, value);
    }

    private int _port = 1883;
    public int Port
    {
        get => _port;
        set => SetProperty(ref _port, value);
    }

    private bool _useTls;
    public bool UseTls
    {
        get => _useTls;
        set => SetProperty(ref _useTls, value);
    }

    private string _user = "";
    public string User
    {
        get => _user;
        set => SetProperty(ref _user, value);
    }

    private string _password = "";
    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    private string _project = "";
    public string Project
    {
        get => _project;
        set => SetProperty(ref _project, value);
    }

    private string _topic = "call";
    public string Topic
    {
        get => _topic;
        set => SetProperty(ref _topic, value);
    }

    private bool _speechEnabled = true;
    public bool SpeechEnabled
    {
        get => _speechEnabled;
        set => SetProperty(ref _speechEnabled, value);
    }

    private int _defaultRepeat = 1;
    public int DefaultRepeat
    {
        get => _defaultRepeat;
        set => SetProperty(ref _defaultRepeat, value);
    }

    private int _displaySeconds = 15;
    public int DisplaySeconds
    {
        get => _displaySeconds;
        set => SetProperty(ref _displaySeconds, value);
    }

    private double _opacity = 1.0;
    public double Opacity
    {
        get => _opacity;
        set => SetProperty(ref _opacity, value);
    }

    private int _cornerRadius = 18;
    public int CornerRadius
    {
        get => _cornerRadius;
        set => SetProperty(ref _cornerRadius, value);
    }

    private bool _ackEnabled = true;
    public bool AckEnabled
    {
        get => _ackEnabled;
        set => SetProperty(ref _ackEnabled, value);
    }

    private string _ackTopic = "";
    public string AckTopic
    {
        get => _ackTopic;
        set => SetProperty(ref _ackTopic, value);
    }

    /// <summary>
    /// Topic receipts are published to. Defaults to the call topic plus "_ack".
    /// </summary>
    public string FullAckTopic =>
        string.IsNullOrWhiteSpace(AckTopic) ? FullTopic + "_ack" : AckTopic.Trim();

    /// <summary>
    /// Full MQTT topic in MixIO convention: user/project/topic.
    /// </summary>
    public string FullTopic =>
        string.IsNullOrWhiteSpace(User) || string.IsNullOrWhiteSpace(Project)
            ? Topic
            : $"{User}/{Project}/{Topic}";
}
