namespace musafir.Models
{
    public class Place
    {
        public int Id { get; set; }
        public int CityId { get; set; }
        public string CityName { get; set; } = "";
        public string Province { get; set; } = "";
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public string Kind { get; set; } = "";
        public string Description { get; set; } = "";
    }
}
