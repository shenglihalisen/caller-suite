namespace ClassIsland.MqttCaller;

/// <summary>
/// Carries plugin-scoped context (config folder path) through DI.
/// </summary>
public class PluginContext
{
    public string ConfigFolder { get; init; } = "";
}
