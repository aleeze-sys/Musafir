using musafir.Services.Transport;

namespace musafir.Tests;

public class TransportNetworkTests
{
    private static string WriteTempJson(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"network-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return path;
    }

    private static string OneServiceJson(string fare = "[1000, 2000]", string hours = "3", string mode = "bus") =>
        $$"""
        { "lastReviewed": "2026-01-01",
          "services": [ { "from": "Lahore", "to": "Islamabad", "mode": "{{mode}}", "operator": "Daewoo", "hours": {{hours}}, "fare": {{fare}} } ] }
        """;

    [Fact]
    public void Loads_AValidFile()
    {
        var path = WriteTempJson(OneServiceJson());
        try
        {
            var net = new TransportNetwork(path);
            Assert.Equal("2026-01-01", net.Data.LastReviewed);
            Assert.Single(net.Data.Services);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Loads_AndTidiesTheModeText()
    {
        var path = WriteTempJson(OneServiceJson(mode: " BUS "));
        try
        {
            var net = new TransportNetwork(path);
            Assert.Equal("bus", net.Data.Services[0].Mode);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Loads_EvenWithCommentsAndTrailingCommas()
    {
        var path = WriteTempJson("""
            { // a comment
              "services": [ { "from": "A", "to": "B", "mode": "bus", "operator": "X", "hours": 2, "fare": [1, 2], }, ] }
            """);
        try
        {
            Assert.Single(new TransportNetwork(path).Data.Services);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("[3000, 1000]", "3")]   // min bigger than max
    [InlineData("[1000]", "3")]         // only one number
    [InlineData("[1000, 2000]", "0")]   // zero hours
    [InlineData("[1000, 2000]", "-2")]  // negative hours
    public void Rejects_BadServiceRows(string fare, string hours)
    {
        var path = WriteTempJson(OneServiceJson(fare, hours));
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => new TransportNetwork(path));
            Assert.Contains("Bad service row", ex.Message);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Rejects_AnEmptyFile()
    {
        var path = WriteTempJson("null");
        try
        {
            Assert.Throws<InvalidOperationException>(() => new TransportNetwork(path));
        }
        finally { File.Delete(path); }
    }

    // ---------- guards the real data file against typos ----------

    private static string RealNetworkPath()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "Data", "Transport", "pakistan-network.json");
                if (File.Exists(candidate)) return candidate;
            }
        }
        throw new FileNotFoundException("Could not find Data/Transport/pakistan-network.json above the test folder.");
    }

    [Fact]
    public void RealDataFile_LoadsAndPassesItsOwnChecks()
    {
        var net = new TransportNetwork(RealNetworkPath());
        Assert.NotEmpty(net.Data.Services);
        Assert.False(string.IsNullOrWhiteSpace(net.Data.LastReviewed));
    }

    [Fact]
    public void RealDataFile_UsesOnlyKnownModes()
    {
        var net = new TransportNetwork(RealNetworkPath());
        var allowed = new[] { "bus", "train", "flight", "local" };
        Assert.All(net.Data.Services, s => Assert.Contains(s.Mode, allowed));
    }

    [Fact]
    public void RealDataFile_EveryProviderNameExists()
    {
        var net = new TransportNetwork(RealNetworkPath());
        var missing = net.Data.Services
            .Where(s => !string.IsNullOrWhiteSpace(s.Provider) && !net.Data.Providers.ContainsKey(s.Provider))
            .Select(s => s.Provider).Distinct().ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void RealDataFile_EveryFlightEndsAtACityWithAnAirport()
    {
        var net = new TransportNetwork(RealNetworkPath());
        var missing = net.Data.Services.Where(s => s.Mode == "flight")
            .SelectMany(s => new[] { s.From, s.To })
            .Where(city => !net.Data.Airports.ContainsKey(city)).Distinct().ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void RealDataFile_SeasonMonthsAreBetweenOneAndTwelve()
    {
        var net = new TransportNetwork(RealNetworkPath());
        Assert.All(net.Data.Services.Where(s => s.Months != null), s => Assert.All(s.Months!, m => Assert.InRange(m, 1, 12)));
    }
}
