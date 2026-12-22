using musafir.Models;
using musafir.Services;

namespace musafir.Tests;

public class ItineraryValidatorTests
{
    private static SaveTripRequest Request(int origin = 1, int destination = 2, string? stops = null, int travellers = 1) =>
        new() { OriginCityId = origin, DestinationCityId = destination, StopCityIds = stops, Travellers = travellers };

    [Fact]
    public void ValidTrip_HasNoError()
    {
        var (error, stops) = ItineraryValidator.Validate(Request());
        Assert.Null(error);
        Assert.Empty(stops);
    }

    [Fact]
    public void ValidTrip_ReadsTheStopsInOrder_EvenWithSpaces()
    {
        var (error, stops) = ItineraryValidator.Validate(Request(stops: "3, 4 ,5"));
        Assert.Null(error);
        Assert.Equal(new[] { 3, 4, 5 }, stops);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(",,")]
    public void EmptyStopText_MeansNoStops(string? stops)
    {
        var (error, list) = ItineraryValidator.Validate(Request(stops: stops));
        Assert.Null(error);
        Assert.Empty(list);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    [InlineData(-5, 2)]
    public void MissingStartOrDestination_IsRejected(int origin, int destination)
    {
        var (error, _) = ItineraryValidator.Validate(Request(origin, destination));
        Assert.Equal("Choose a starting city and a destination.", error);
    }

    [Fact]
    public void SameStartAndDestination_IsRejected()
    {
        var (error, _) = ItineraryValidator.Validate(Request(origin: 7, destination: 7));
        Assert.Equal("The destination must be a different city.", error);
    }

    [Fact]
    public void FourStops_IsOneTooMany()
    {
        var (error, _) = ItineraryValidator.Validate(Request(stops: "3,4,5,6"));
        Assert.Equal("You can add up to three intermediate stops.", error);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("3,x")]
    [InlineData("0")]
    [InlineData("-4")]
    public void BadStopValue_IsRejected(string stops)
    {
        var (error, _) = ItineraryValidator.Validate(Request(stops: stops));
        Assert.Equal("Choose a valid city for every intermediate stop.", error);
    }

    [Fact]
    public void RepeatedStop_IsRejected()
    {
        var (error, _) = ItineraryValidator.Validate(Request(stops: "3,3"));
        Assert.Equal("A city can only appear once in the itinerary.", error);
    }

    [Theory]
    [InlineData("1")]   // the start city
    [InlineData("2")]   // the destination
    public void StopThatIsTheStartOrDestination_IsRejected(string stops)
    {
        var (error, _) = ItineraryValidator.Validate(Request(stops: stops));
        Assert.Equal("A stop cannot be the same as the start or the destination.", error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public void TravellersOutsideOneToTwelve_AreRejected(int travellers)
    {
        var (error, _) = ItineraryValidator.Validate(Request(travellers: travellers));
        Assert.Equal("Travellers must be between 1 and 12.", error);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public void TravellersAtTheLimits_AreAccepted(int travellers)
    {
        var (error, _) = ItineraryValidator.Validate(Request(travellers: travellers));
        Assert.Null(error);
    }

    [Fact]
    public void ThreeStops_IsTheMostAllowed()
    {
        var (error, stops) = ItineraryValidator.Validate(Request(stops: "3,4,5"));
        Assert.Null(error);
        Assert.Equal(3, stops.Count);
    }
}
