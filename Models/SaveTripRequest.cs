namespace musafir.Models
{
    public class SaveTripRequest
    {
        public int OriginCityId { get; set; }
        public int DestinationCityId { get; set; }
        public string? StopCityIds { get; set; }
        public DateTime? TravelDate { get; set; }
        public int Travellers { get; set; } = 1;
    }
}
