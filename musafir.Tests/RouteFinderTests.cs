using musafir.Services.Transport;

namespace musafir.Tests;

public class RouteFinderTests
{
    private readonly RouteFinder _finder = new(TestData.Network());
    private readonly Dictionary<string, CityPoint> _cities = TestData.Cities();

    private RouteSection Find(CityPoint from, CityPoint to, int travellers = 1, DateTime? date = null, RoadInfo? drive = null) =>
        _finder.Find(from, to, _cities, travellers, date, drive);

    // ---------- the simple helpers ----------

    [Fact]
    public void KnowsCity_IgnoresUpperAndLowerCase()
    {
        Assert.True(_finder.KnowsCity("lahore"));
        Assert.True(_finder.KnowsCity("SKARDU"));
        Assert.False(_finder.KnowsCity("Atlantis"));
    }

    [Theory]
    [InlineData(0.5, "30 min")]
    [InlineData(2, "2 h")]
    [InlineData(2.5, "2 h 30 min")]
    [InlineData(1.25, "1 h 15 min")]
    public void FormatHours_WritesMinutesAndHoursInPlainWords(double hours, string expected)
    {
        Assert.Equal(expected, RouteFinder.FormatHours(hours));
    }

    [Fact]
    public void Haversine_SameCityIsZero()
    {
        Assert.Equal(0, RouteFinder.Haversine(TestData.Lahore, TestData.Lahore), 6);
    }

    [Fact]
    public void Haversine_IsTheSameBothWays()
    {
        var there = RouteFinder.Haversine(TestData.Lahore, TestData.Islamabad);
        var back = RouteFinder.Haversine(TestData.Islamabad, TestData.Lahore);
        Assert.Equal(there, back, 6);
    }

    [Fact]
    public void Haversine_LahoreToIslamabadIsAboutTwoHundredSeventyKm()
    {
        var km = RouteFinder.Haversine(TestData.Lahore, TestData.Islamabad);
        Assert.InRange(km, 250, 290);
    }

    // ---------- finding routes ----------

    [Fact]
    public void Find_DirectRoute_GroupsTwoBusCompaniesIntoOneOption()
    {
        var section = Find(TestData.Lahore, TestData.Islamabad);

        var option = Assert.Single(section.Options);
        var step = Assert.Single(option.Steps);
        Assert.Equal("bus", step.Kind);
        Assert.Equal("Daewoo / Faisal Movers", step.Operator);
        Assert.Equal(4, step.Hours);                 // the faster company sets the time
        Assert.Equal(1400, step.FareMin);            // cheapest low fare of both
        Assert.Equal(2500, step.FareMax);            // highest high fare of both
        Assert.Equal("Bus to Islamabad", option.Title);
    }

    [Fact]
    public void Find_RoutesWorkInBothDirections()
    {
        var section = Find(TestData.Islamabad, TestData.Lahore);
        Assert.NotEmpty(section.Options);
    }

    [Fact]
    public void Find_MixedModes_BusThenFlight_IsOffered()
    {
        var section = Find(TestData.Lahore, TestData.Skardu);

        Assert.Contains(section.Options, o => o.Title == "Bus to Islamabad, fly to Skardu");
        Assert.Contains(section.Options, o => o.Title == "Bus to Islamabad, bus to Skardu");
    }

    [Fact]
    public void Find_FlightOption_AddsTaxiStepsAndAirportTime()
    {
        var section = Find(TestData.Lahore, TestData.Skardu);
        var flight = section.Options.Single(o => o.Title.Contains("fly", StringComparison.OrdinalIgnoreCase));

        // bus, taxi to airport, flight, taxi into city
        Assert.Equal(new[] { "bus", "taxi", "flight", "taxi" }, flight.Steps.Select(s => s.Kind));
        var flightStep = flight.Steps.Single(s => s.Kind == "flight");
        Assert.Equal(1.25 + 2.0, flightStep.Hours, 6);   // time in the air + 2 h at the airport
    }

    [Fact]
    public void Find_SecondBusLeg_AddsOneHourConnectionBuffer()
    {
        var section = Find(TestData.Lahore, TestData.Skardu);
        var busBus = section.Options.Single(o => o.Title == "Bus to Islamabad, bus to Skardu");

        Assert.Equal(4, busBus.Steps[0].Hours);
        Assert.Equal(23, busBus.Steps[1].Hours);          // 22 h + 1 h waiting
        Assert.Equal(27, busBus.Hours);
        Assert.Equal(new[] { "Lahore", "Islamabad", "Skardu" }, busBus.Cities);
    }

    [Fact]
    public void Find_NoServiceAtAll_ReturnsAFriendlyMessageAndNoOptions()
    {
        var section = Find(TestData.Lahore, TestData.Karachi);

        Assert.Empty(section.Options);
        Assert.Contains("could not find", section.Message);
    }

    // ---------- seasons ----------

    [Fact]
    public void Find_SummerOnlyBus_IsHiddenInWinter()
    {
        var section = Find(TestData.Lahore, TestData.Skardu, date: new DateTime(2027, 1, 15));

        Assert.DoesNotContain(section.Options, o => o.Title == "Bus to Islamabad, bus to Skardu");
        Assert.Contains(section.Options, o => o.Title == "Bus to Islamabad, fly to Skardu");
    }

    [Fact]
    public void Find_SummerOnlyBus_IsShownInJuly()
    {
        var section = Find(TestData.Lahore, TestData.Skardu, date: new DateTime(2027, 7, 15));

        Assert.Contains(section.Options, o => o.Title == "Bus to Islamabad, bus to Skardu");
    }

    [Fact]
    public void Find_NoDateGiven_SeasonalBusIsShownWithAWarningNote()
    {
        var section = Find(TestData.Islamabad, TestData.Skardu, date: null);
        var bus = section.Options.Single(o => o.Modes.Contains("bus"));

        Assert.Contains("Seasonal service", bus.Steps[0].Note);
    }

    // ---------- tags and ranking ----------

    [Fact]
    public void Find_TagsExactlyOneBest_AndMarksCheapestAndFastest()
    {
        var section = Find(TestData.Lahore, TestData.Skardu);

        Assert.Single(section.Options, o => o.Tags.Contains("BEST"));
        var cheapest = section.Options.Single(o => o.Tags.Contains("CHEAPEST"));
        var fastest = section.Options.Single(o => o.Tags.Contains("FASTEST"));

        Assert.Equal("Bus to Islamabad, bus to Skardu", cheapest.Title);   // PKR 5,900 - 9,000
        Assert.Equal("Bus to Islamabad, fly to Skardu", fastest.Title);    // 8.25 h instead of 27 h
    }

    [Fact]
    public void Find_OptionsAreSortedBestFirst()
    {
        var section = Find(TestData.Lahore, TestData.Skardu);

        var scores = section.Options.Select(o => o.Score).ToList();
        Assert.Equal(scores.OrderBy(s => s), scores);
        Assert.Contains("BEST", section.Options[0].Tags);
    }

    // ---------- driving ----------

    [Fact]
    public void Find_DriveOption_IsHiddenWhenABusIsFasterAndCheaper()
    {
        var section = Find(TestData.Lahore, TestData.Islamabad, drive: new RoadInfo(380, 5.5, true));

        Assert.DoesNotContain(section.Options, o => o.IsDrive);
    }

    [Fact]
    public void Find_DriveOption_NotAddedWhenTheRouteIsOnlyAnEstimate()
    {
        var section = Find(TestData.Lahore, TestData.Karachi, drive: new RoadInfo(1200, 14, false));

        Assert.Empty(section.Options);
    }

    [Fact]
    public void Find_DriveIsTheOnlyOption_WhenNoPublicServiceExists()
    {
        var section = Find(TestData.Lahore, TestData.Karachi, drive: new RoadInfo(1200, 14, true));

        var drive = Assert.Single(section.Options);
        Assert.True(drive.IsDrive);
        Assert.Equal("Drive to Karachi", drive.Title);
        Assert.Contains("BEST", drive.Tags);
        Assert.Contains("CHEAPEST", drive.Tags);
        Assert.Null(section.Message);
    }

    [Fact]
    public void Find_DriveCost_IsSharedBetweenTravellersInTheSameCar()
    {
        var alone = Find(TestData.Lahore, TestData.Karachi, travellers: 1, drive: new RoadInfo(1200, 14, true)).Options[0];
        var four = Find(TestData.Lahore, TestData.Karachi, travellers: 4, drive: new RoadInfo(1200, 14, true)).Options[0];

        Assert.Equal(Math.Round(alone.FareMin / 4), four.FareMin);
        Assert.Equal(alone.FareMax / 4, four.FareMax);
        Assert.Equal(alone.Hours, four.Hours);
    }

    [Fact]
    public void Find_DriveHours_AddRestStopsToTheRoadTime()
    {
        var drive = Find(TestData.Lahore, TestData.Karachi, drive: new RoadInfo(1200, 14, true)).Options[0];

        // 14 h * 1.15 + floor(14 / 4) * 0.5 = 16.1 + 1.5
        Assert.Equal(17.6, drive.Hours, 2);
    }
}
