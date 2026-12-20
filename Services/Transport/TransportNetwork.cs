using System.Text.Json;

namespace musafir.Services.Transport;

/// <summary>Loads the curated Pakistan network once. Edit the JSON file, restart the app.</summary>
public sealed class TransportNetwork
{
    public NetworkFile Data { get; }

    public TransportNetwork(IWebHostEnvironment env, ILogger<TransportNetwork> log)
        : this(Path.Combine(env.ContentRootPath, "Data", "Transport", "pakistan-network.json"))
    {
        log.LogInformation("Transport network loaded: {Count} services, reviewed {Date}", Data.Services.Count, Data.LastReviewed);
    }

    public TransportNetwork(string path)
    {
        var json = File.ReadAllText(path);
        Data = JsonSerializer.Deserialize<NetworkFile>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidOperationException("pakistan-network.json is empty.");

        foreach (var s in Data.Services)
        {
            if (s.Fare.Length != 2 || s.Fare[0] > s.Fare[1] || s.Hours <= 0)
                throw new InvalidOperationException($"Bad service row {s.From} -> {s.To} ({s.Operator}): fare must be [min,max] and hours > 0.");
            s.Mode = s.Mode.Trim().ToLowerInvariant();
        }
    }
}
