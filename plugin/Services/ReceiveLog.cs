using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClassIsland.MqttCaller.Models;

namespace ClassIsland.MqttCaller.Services;

/// <summary>
/// Local archive of received calls (JSON Lines) stored in the plugin config
/// folder, so history survives broker-side data loss.
/// </summary>
public class ReceiveLog
{
    private const int MaxEntries = 500;

    // UTF-8 without BOM: a BOM would corrupt the first JSON line.
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
    private readonly object _gate = new();
    private int _writesSinceTrim;

    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string FilePath { get; }

    public ReceiveLog(string configFolder)
    {
        FilePath = Path.Combine(configFolder, "received.jsonl");
    }

    public sealed class Entry
    {
        [JsonPropertyName("time")] public string Time { get; set; } = "";
        [JsonPropertyName("content")] public string Content { get; set; } = "";
        [JsonPropertyName("speech")] public bool Speech { get; set; }
        [JsonPropertyName("repeat")] public int Repeat { get; set; }
    }

    public void Append(CallMessage message, bool speechPlayed, int repeat)
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

                var entry = new Entry
                {
                    Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    Content = message.Content,
                    Speech = speechPlayed,
                    Repeat = repeat
                };

                File.AppendAllText(FilePath,
                    JsonSerializer.Serialize(entry, Options) + Environment.NewLine,
                    Utf8NoBom);

                if (++_writesSinceTrim >= 25)
                {
                    _writesSinceTrim = 0;
                    TrimIfNeeded();
                }
            }
            catch
            {
                // Archiving must never break message handling.
            }
        }
    }

    private void TrimIfNeeded()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var lines = File.ReadAllLines(FilePath, Utf8NoBom);
            if (lines.Length <= MaxEntries) return;

            File.WriteAllLines(FilePath, lines.Skip(lines.Length - MaxEntries), Utf8NoBom);
        }
        catch { }
    }

    /// <summary>Most recent entries, newest first.</summary>
    public List<Entry> LoadRecent(int max = 200)
    {
        lock (_gate)
        {
            var list = new List<Entry>();
            try
            {
                if (!File.Exists(FilePath)) return list;

                foreach (var line in File.ReadLines(FilePath, Utf8NoBom))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try
                    {
                        var e = JsonSerializer.Deserialize<Entry>(line, Options);
                        if (e is not null) list.Add(e);
                    }
                    catch { }
                }

                if (list.Count > max)
                    list = list.Skip(list.Count - max).ToList();

                list.Reverse();
            }
            catch { }
            return list;
        }
    }

    public int Count()
    {
        try
        {
            return File.Exists(FilePath)
                ? File.ReadLines(FilePath, Utf8NoBom).Count(l => l.Trim().Length > 0)
                : 0;
        }
        catch { return 0; }
    }
}
