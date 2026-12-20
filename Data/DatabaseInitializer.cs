using Dapper;

namespace musafir.Data
{
    public class DatabaseInitializer
    {
        private readonly ISqlConnectionFactory _connectionFactory;

        public DatabaseInitializer(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task EnsureCreatedAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            await connection.ExecuteAsync(SchemaSql);

            // Add newly supported Pakistani destinations without duplicating or overwriting existing city IDs.
            await connection.ExecuteAsync(
                """
                INSERT INTO Cities (Name, Province, Latitude, Longitude)
                SELECT @Name, @Province, @Latitude, @Longitude
                WHERE NOT EXISTS (SELECT 1 FROM Cities WHERE Name = @Name AND Province = @Province)
                """,
                Cities);

            var placeCount = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Places");
            if (placeCount == 0)
            {
                var cityIds = (await connection.QueryAsync<CityRow>("SELECT Id, Name FROM Cities"))
                    .ToDictionary(row => row.Name, row => row.Id, StringComparer.OrdinalIgnoreCase);

                var places = Places
                    .Where(place => cityIds.ContainsKey(place.City))
                    .Select(place => new
                    {
                        CityId = cityIds[place.City],
                        place.Name,
                        place.Category,
                        place.Kind,
                        place.Description
                    });

                await connection.ExecuteAsync(
                    """
                    INSERT INTO Places (CityId, Name, Category, Kind, Description)
                    VALUES (@CityId, @Name, @Category, @Kind, @Description)
                    """,
                    places);
            }
        }

        private const string SchemaSql = """
            IF OBJECT_ID(N'dbo.Cities', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Cities
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Cities PRIMARY KEY,
                    Name NVARCHAR(100) NOT NULL,
                    Province NVARCHAR(100) NOT NULL,
                    Latitude FLOAT NOT NULL,
                    Longitude FLOAT NOT NULL
                );
            END

            IF OBJECT_ID(N'dbo.Places', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Places
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Places PRIMARY KEY,
                    CityId INT NOT NULL,
                    Name NVARCHAR(200) NOT NULL,
                    Category NVARCHAR(80) NOT NULL,
                    Kind NVARCHAR(40) NOT NULL,
                    Description NVARCHAR(500) NOT NULL,
                    CONSTRAINT FK_Places_Cities FOREIGN KEY (CityId) REFERENCES dbo.Cities (Id)
                );
            END

            IF OBJECT_ID(N'dbo.Trips', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Trips
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Trips PRIMARY KEY,
                    UserId NVARCHAR(450) NOT NULL,
                    Title NVARCHAR(200) NOT NULL,
                    OriginCityId INT NOT NULL,
                    DestinationCityId INT NOT NULL,
                    TravelDate DATE NULL,
                    Travellers INT NOT NULL CONSTRAINT DF_Trips_Travellers DEFAULT (1),
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Trips_CreatedAt DEFAULT (SYSUTCDATETIME()),
                    CONSTRAINT FK_Trips_Origin FOREIGN KEY (OriginCityId) REFERENCES dbo.Cities (Id),
                    CONSTRAINT FK_Trips_Destination FOREIGN KEY (DestinationCityId) REFERENCES dbo.Cities (Id)
                );
                CREATE INDEX IX_Trips_UserId ON dbo.Trips (UserId);
            END

            IF OBJECT_ID(N'dbo.TripStops', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.TripStops
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_TripStops PRIMARY KEY,
                    TripId INT NOT NULL,
                    CityId INT NOT NULL,
                    StopOrder INT NOT NULL,
                    CONSTRAINT FK_TripStops_Trips FOREIGN KEY (TripId) REFERENCES dbo.Trips (Id),
                    CONSTRAINT FK_TripStops_Cities FOREIGN KEY (CityId) REFERENCES dbo.Cities (Id)
                );
            END

            IF OBJECT_ID(N'dbo.FareQuotes', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.FareQuotes
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_FareQuotes PRIMARY KEY,
                    TripId INT NOT NULL,
                    Mode NVARCHAR(40) NOT NULL,
                    EstimatedFarePkr DECIMAL(18,2) NOT NULL,
                    DurationHours DECIMAL(8,2) NOT NULL,
                    Notes NVARCHAR(300) NOT NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_FareQuotes_CreatedAt DEFAULT (SYSUTCDATETIME()),
                    CONSTRAINT FK_FareQuotes_Trips FOREIGN KEY (TripId) REFERENCES dbo.Trips (Id)
                );
            END
            """;

        private sealed class CityRow
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
        }

        private static readonly object[] Cities =
        {
            new { Name = "Karachi", Province = "Sindh", Latitude = 24.8607, Longitude = 67.0011 },
            new { Name = "Hyderabad", Province = "Sindh", Latitude = 25.3960, Longitude = 68.3578 },
            new { Name = "Lahore", Province = "Punjab", Latitude = 31.5204, Longitude = 74.3587 },
            new { Name = "Faisalabad", Province = "Punjab", Latitude = 31.4504, Longitude = 73.1350 },
            new { Name = "Multan", Province = "Punjab", Latitude = 30.1575, Longitude = 71.5249 },
            new { Name = "Rawalpindi", Province = "Punjab", Latitude = 33.5651, Longitude = 73.0169 },
            new { Name = "Murree", Province = "Punjab", Latitude = 33.9070, Longitude = 73.3943 },
            new { Name = "Islamabad", Province = "Islamabad Capital Territory", Latitude = 33.6844, Longitude = 73.0479 },
            new { Name = "Peshawar", Province = "Khyber Pakhtunkhwa", Latitude = 34.0151, Longitude = 71.5249 },
            new { Name = "Swat", Province = "Khyber Pakhtunkhwa", Latitude = 35.2227, Longitude = 72.4258 },
            new { Name = "Naran", Province = "Khyber Pakhtunkhwa", Latitude = 34.9066, Longitude = 73.6506 },
            new { Name = "Quetta", Province = "Balochistan", Latitude = 30.1798, Longitude = 66.9750 },
            new { Name = "Gwadar", Province = "Balochistan", Latitude = 25.1264, Longitude = 62.3225 },
            new { Name = "Gilgit", Province = "Gilgit-Baltistan", Latitude = 35.9208, Longitude = 74.3144 },
            new { Name = "Hunza", Province = "Gilgit-Baltistan", Latitude = 36.3167, Longitude = 74.6500 },
            new { Name = "Skardu", Province = "Gilgit-Baltistan", Latitude = 35.2971, Longitude = 75.6333 },
            new { Name = "Abbottabad", Province = "Khyber Pakhtunkhwa", Latitude = 34.1688, Longitude = 73.2215 },
            new { Name = "Bahawalpur", Province = "Punjab", Latitude = 29.3956, Longitude = 71.6836 },
            new { Name = "Sialkot", Province = "Punjab", Latitude = 32.4945, Longitude = 74.5229 },
            new { Name = "Sahiwal", Province = "Punjab", Latitude = 30.6682, Longitude = 73.1114 },
            new { Name = "Rahim Yar Khan", Province = "Punjab", Latitude = 28.4212, Longitude = 70.2989 },
            new { Name = "Dera Ghazi Khan", Province = "Punjab", Latitude = 30.0561, Longitude = 70.6348 },
            new { Name = "Chitral", Province = "Khyber Pakhtunkhwa", Latitude = 35.8518, Longitude = 71.7864 },
            new { Name = "Astore", Province = "Gilgit-Baltistan", Latitude = 35.3417, Longitude = 74.8560 },
            new { Name = "Khaplu", Province = "Gilgit-Baltistan", Latitude = 35.1510, Longitude = 76.3350 },
            new { Name = "Mingora", Province = "Khyber Pakhtunkhwa", Latitude = 34.7795, Longitude = 72.3626 },
            new { Name = "Taxila", Province = "Punjab", Latitude = 33.7463, Longitude = 72.8397 }
        };

        private static readonly (string City, string Name, string Category, string Kind, string Description)[] Places =
        {
            ("Karachi", "Mazar-e-Quaid", "monument", "attraction", "The mausoleum of Muhammad Ali Jinnah in central Karachi."),
            ("Karachi", "Clifton Beach", "beach", "attraction", "A long public beach used for evening walks and sea views."),
            ("Karachi", "Empress Market", "market", "attraction", "A historic covered market in Saddar."),
            ("Karachi", "Karachi Cantonment bus terminal", "bus terminal", "service", "A main coach stop for intercity buses leaving the city."),
            ("Lahore", "Badshahi Mosque", "mosque", "attraction", "The Mughal congregational mosque beside Lahore Fort."),
            ("Lahore", "Lahore Fort", "fort", "attraction", "A walled Mughal complex in the old city."),
            ("Lahore", "Shalimar Gardens", "garden", "attraction", "A terraced Mughal garden in east Lahore."),
            ("Lahore", "Daewoo express terminal", "bus terminal", "service", "A major coach terminal for Punjab and northern routes."),
            ("Islamabad", "Faisal Mosque", "mosque", "attraction", "The large modern mosque at the foot of the Margalla Hills."),
            ("Islamabad", "Pakistan Monument", "monument", "attraction", "A hilltop monument overlooking Shakarparian."),
            ("Islamabad", "Daman-e-Koh", "viewpoint", "attraction", "A viewpoint on the Margalla ridge above the city."),
            ("Islamabad", "Islamabad bus terminal", "bus terminal", "service", "Intercity coaches towards Punjab and Khyber Pakhtunkhwa."),
            ("Rawalpindi", "Raja Bazaar", "bazaar", "attraction", "A dense old-city market for cloth, spices and food."),
            ("Rawalpindi", "Rawalpindi railway station", "rail", "service", "The main rail stop linking the twin cities with the rest of the country."),
            ("Faisalabad", "Clock Tower", "landmark", "attraction", "The eight-bazaar clock tower at the centre of the old city."),
            ("Faisalabad", "Lyallpur Galleria", "market", "service", "A central market area for shopping before the onward journey."),
            ("Multan", "Shah Rukn-e-Alam shrine", "shrine", "attraction", "The tiled Sufi shrine and a landmark of the old city."),
            ("Multan", "Multan Fort", "fort", "attraction", "The historic fort above the old city."),
            ("Murree", "Mall Road", "promenade", "attraction", "The main ridge walk with shops, cafes and valley views."),
            ("Murree", "Pindi Point", "viewpoint", "attraction", "A lookout used for sunset views over the hills."),
            ("Peshawar", "Qissa Khwani Bazaar", "bazaar", "attraction", "The old storytellers' market in the walled city."),
            ("Peshawar", "Peshawar Museum", "museum", "attraction", "A museum of Gandharan sculpture beside the old city."),
            ("Peshawar", "General bus stand", "bus terminal", "service", "Coaches towards Islamabad, Swat and the northern valleys."),
            ("Swat", "Malam Jabba", "viewpoint", "attraction", "A mountain resort above the Swat valley."),
            ("Swat", "Fizagat Park", "park", "attraction", "A riverside park on the edge of Mingora."),
            ("Naran", "Saif-ul-Malook", "lake", "attraction", "The alpine lake above Naran, reached by a mountain road."),
            ("Naran", "Naran bazaar", "bazaar", "service", "Shops for supplies before the lake or Babusar road."),
            ("Quetta", "Hanna Lake", "lake", "attraction", "A lake in the hills east of the city."),
            ("Quetta", "Quetta bazaar", "bazaar", "service", "Markets for fruit, dry fruit and handicrafts."),
            ("Gwadar", "Hammerhead", "viewpoint", "attraction", "The rocky headland west of Gwadar town."),
            ("Gwadar", "Gwadar beach", "beach", "attraction", "The town beach along the Arabian Sea."),
            ("Gilgit", "Kargah Buddha", "historic", "attraction", "A rock-carved Buddha in the Kargah valley."),
            ("Gilgit", "Gilgit bazaar", "bazaar", "service", "The town market for supplies on the Karakoram road."),
            ("Hunza", "Baltit Fort", "fort", "attraction", "The historic fort above Karimabad."),
            ("Hunza", "Attabad Lake", "lake", "attraction", "The turquoise lake on the Karakoram Highway."),
            ("Hunza", "Eagle's Nest", "viewpoint", "attraction", "A high viewpoint over the Hunza valley."),
            ("Skardu", "Shangrila Resort", "lake", "attraction", "The lower Kachura lake and its resort shore."),
            ("Skardu", "Deosai viewpoint", "viewpoint", "attraction", "A gateway view towards the Deosai plains."),
            ("Skardu", "Skardu bazaar", "bazaar", "service", "Shops and jeeps for onward valley travel.")
        };
    }
}
