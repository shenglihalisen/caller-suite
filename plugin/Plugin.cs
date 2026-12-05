using ClassIsland.Core;
using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.MqttCaller.Models;
using ClassIsland.MqttCaller.Services;
using ClassIsland.MqttCaller.Views;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.IO;

namespace ClassIsland.MqttCaller;

[PluginEntrance]
public class Plugin : PluginBase
{
    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        // Plugin-scoped context (config folder is only known at runtime).
        var ctx = new PluginContext { ConfigFolder = PluginConfigFolder };
        services.AddSingleton(ctx);

        // Load persisted settings (or defaults).
        var settingsPath = Path.Combine(PluginConfigFolder, "Settings.json");
        var settings = File.Exists(settingsPath)
            ? ConfigureFileHelper.LoadConfig<PluginSettings>(settingsPath)
            : new PluginSettings();
        settings.PropertyChanged += (_, _) =>
            ConfigureFileHelper.SaveConfig(settingsPath, settings);
        services.AddSingleton(settings);

        // Core services.
        // Windows SAPI speech (uses SpeakCompleted for accurate auto-close).
        services.AddSingleton<CallSpeechService>();
        services.AddSingleton<CallPopupService>();
        services.AddSingleton(sp => new ReceiveLog(ctx.ConfigFolder));
        services.AddSingleton<MqttCallService>();

        // UI: settings page.
        services.AddSettingsPage<SettingsPage>();

        // Start MQTT once the app host is up.
        AppBase.Current.AppStarted += async (_, _) =>
        {
            var mqtt = IAppHost.GetService<MqttCallService>();
            await mqtt.StartAsync();
        };
    }

}
