namespace musafir.Models
{
    public class FareQuote
    {
        public int Id { get; set; }
        public int TripId { get; set; }
        public string Mode { get; set; } = "";
        public decimal EstimatedFarePkr { get; set; }
        public decimal DurationHours { get; set; }
        public string Notes { get; set; } = "";
    }
}
