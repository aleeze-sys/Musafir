namespace musafir.Models
{
    public class TripStop
    {
        public int Id { get; set; }
        public int TripId { get; set; }
        public int CityId { get; set; }
        public int StopOrder { get; set; }
        public string CityName { get; set; } = "";
        public string Province { get; set; } = "";
        public double Latitude { get; set; }
        public double Longitude { get; set; }
    }
}
