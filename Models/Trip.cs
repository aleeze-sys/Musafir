namespace musafir.Models
{
    public class Trip
    {
        public int Id { get; set; }
        public string UserId { get; set; } = "";
        public string Title { get; set; } = "";
        public int OriginCityId { get; set; }
        public string OriginName { get; set; } = "";
        public string OriginProvince { get; set; } = "";
        public double OriginLatitude { get; set; }
        public double OriginLongitude { get; set; }
        public int DestinationCityId { get; set; }
        public string DestinationName { get; set; } = "";
        public string DestinationProvince { get; set; } = "";
        public double DestinationLatitude { get; set; }
        public double DestinationLongitude { get; set; }
        public DateTime? TravelDate { get; set; }
        public int Travellers { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<TripStop> Stops { get; set; } = new();
    }
}
