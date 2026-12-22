using musafir.Models;

namespace musafir.Services;

/// <summary>
/// Server-side rules for a trip request (start, destination, up to 3 stops, 1-12 travellers).
/// Pulled out of TripsController so it can be unit tested without a web server.
/// </summary>
public static class ItineraryValidator
{
    public static (string? Error, List<int> StopIds) Validate(SaveTripRequest request)
    {
        var stopIds = new List<int>();
        if (request.OriginCityId <= 0 || request.DestinationCityId <= 0)
            return ("Choose a starting city and a destination.", stopIds);
        if (request.OriginCityId == request.DestinationCityId)
            return ("The destination must be a different city.", stopIds);

        var stopValues = (request.StopCityIds ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (stopValues.Length > 3)
            return ("You can add up to three intermediate stops.", stopIds);

        foreach (var value in stopValues)
        {
            if (!int.TryParse(value, out var id) || id <= 0)
                return ("Choose a valid city for every intermediate stop.", stopIds);
            stopIds.Add(id);
        }
        if (stopIds.Distinct().Count() != stopIds.Count)
            return ("A city can only appear once in the itinerary.", stopIds);
        if (request.Travellers < 1 || request.Travellers > 12)
            return ("Travellers must be between 1 and 12.", stopIds);
        if (stopIds.Contains(request.OriginCityId) || stopIds.Contains(request.DestinationCityId))
            return ("A stop cannot be the same as the start or the destination.", stopIds);
        return (null, stopIds);
    }
}
