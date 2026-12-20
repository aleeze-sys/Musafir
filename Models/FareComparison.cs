namespace musafir.Models
{
    public class RouteLeg
    {
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public double DistanceKm { get; set; }
        public double AirDistanceKm { get; set; }
        public double DurationHours { get; set; }
        public string RouteSource { get; set; } = "";
        public string MapUrl { get; set; } = "";
        public List<LegFareOption> Options { get; set; } = new();
        public string BestChoice { get; set; } = "";
        public decimal BestFarePkr { get; set; }
        public string BestChoiceReason { get; set; } = "";
    }

    public class LegFareOption
    {
        public string Mode { get; set; } = "";
        public decimal EstimatedFarePkr { get; set; }
        public decimal DurationHours { get; set; }
        public string Notes { get; set; } = "";
        public bool IsCheapest { get; set; }
        public bool IsFastest { get; set; }
    }

    public class FareComparison
    {
        public int TripId { get; set; }
        public string Origin { get; set; } = "";
        public string Destination { get; set; } = "";
        public int Travellers { get; set; }
        public double DistanceKm { get; set; }
        public List<RouteLeg> Legs { get; set; } = new();
        public List<FareQuote> Quotes { get; set; } = new();
    }
}
