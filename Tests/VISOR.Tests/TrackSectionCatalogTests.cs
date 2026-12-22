using VISOR.TrackData;
using Xunit;

namespace VISOR.Tests
{
    public class TrackSectionCatalogTests
    {
        private static List<TrackSectionSet> Parse(string tracksJson) =>
            TrackSectionCatalog.Parse("{ \"tracks\": [" + tracksJson + "] }")!;

        private const string Venue = """
            { "track": "Venue", "match": ["venue"], "sections": [ { "pct": 0.0, "name": "Start" } ] }
            """;

        // --- The shipped catalog (Data/TrackSections.json, copied beside the test binaries) ---

        [Theory]
        [InlineData("roadatlanta full", "Road Atlanta", "Full Course", "Road Atlanta", 14)]
        [InlineData("silverstone 2019 gp", "Silverstone Circuit", "Arena Grand Prix", "Silverstone", 19)]
        public void ShippedCatalog_ResolvesKnownLayouts(string slug, string display, string config,
            string expectedTrack, int expectedSections)
        {
            var set = TrackSectionCatalog.Resolve(slug, display, config);

            Assert.NotNull(set);
            Assert.Equal(expectedTrack, set!.Track);
            Assert.Equal(expectedSections, set.Sections.Count);
        }

        [Fact]
        public void ShippedCatalog_LeavesUncataloguedLayoutsUnresolved()
        {
            // Oulton Park Fosters has no section data; it must not borrow another layout's.
            Assert.Null(TrackSectionCatalog.Resolve("oulton fosters", "Oulton Park Circuit", "Fosters"));
        }

        [Fact]
        public void ShippedCatalog_EveryEntrySurvivesLoading()
        {
            string json = System.IO.File.ReadAllText(
                System.IO.Path.Combine(System.AppContext.BaseDirectory, "Data", "TrackSections.json"));
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            int inFile = doc.RootElement.GetProperty("tracks").GetArrayLength();

            var tracks = TrackSectionCatalog.Parse(json)!;

            Assert.Equal(inFile, tracks.Count);
            Assert.All(tracks, t =>
            {
                Assert.NotEmpty(t.Match);
                Assert.Equal(0f, t.Sections[0].Pct);
                Assert.Equal(t.Sections.OrderBy(s => s.Pct).Select(s => s.Pct), t.Sections.Select(s => s.Pct));
                Assert.All(t.Sections, s => Assert.NotNull(s.End));
            });
        }

        [Theory]
        [InlineData("roadamerica full", "Road America", "Full Course", "Road America")]
        [InlineData("roadamerica 2026 full", "Road America", "Full Course", "Road America 2026 Full Course")]
        [InlineData("roadamerica 2026 bend", "Road America", "Bend", "Road America 2026 Bend")]
        [InlineData("lagunaseca", "WeatherTech Raceway Laguna Seca", "Full Course", "Laguna Seca")]
        [InlineData("lagunaseca 2026", "WeatherTech Raceway at Laguna Seca", "", "Laguna Seca 2026")]
        [InlineData("lagunaseca 2026", "WeatherTech Raceway at Laguna Seca", "Full Course", "Laguna Seca 2026")]
        public void ShippedCatalog_KeepsRescansApartFromTheOldScan(string slug, string display, string config,
            string expectedTrack)
        {
            Assert.Equal(expectedTrack, TrackSectionCatalog.Resolve(slug, display, config)!.Track);
        }

        // Halfway round corners that a slipped boundary would give a neighbour's name, and on
        // blank stretches between corners.
        [Theory]
        [InlineData("roadamerica 2026 full", 0.099f, "Turn 1")]
        [InlineData("roadamerica 2026 full", 0.135f, null)]
        [InlineData("roadamerica 2026 full", 0.172f, "Turn 3")]
        [InlineData("roadamerica 2026 full", 0.352f, "Turn 5")]
        [InlineData("roadamerica 2026 full", 0.402f, "Turn 6")]
        [InlineData("roadamerica 2026 full", 0.440f, "Turn 7")]
        [InlineData("roadamerica full", 0.172f, "Turn 3")]
        [InlineData("roadatlanta full", 0.175f, "Turn 2")]
        [InlineData("roadatlanta full", 0.204f, "Turn 3")]
        [InlineData("roadatlanta full", 0.231f, "Turn 4")]
        [InlineData("roadatlanta full", 0.420f, null)]
        [InlineData("roadatlanta full", 0.925f, "Turn 11")]
        [InlineData("lagunaseca 2026", 0.690f, "The Corkscrew")]
        [InlineData("lagunaseca 2026", 0.360f, null)]
        public void ShippedCatalog_NamesTheRightCorner(string slug, float pct, string? expected)
        {
            string display = slug.StartsWith("roadamerica") ? "Road America" : slug.StartsWith("roadatlanta") ? "Road Atlanta" : "";
            var set = TrackSectionCatalog.Resolve(slug, display, "")!;

            int i = set.IndexAt(pct);

            Assert.Equal(expected, i >= 0 ? set.Sections[i].Name : null);
        }

        // --- Loading rules ---

        [Fact]
        public void Parse_SkipsMalformedEntries_AndKeepsTheRest()
        {
            var tracks = Parse(Venue + """
                , { "track": "Broken", "match": "not-an-array", "sections": [] }
                , { "track": "NoSections", "match": ["nosections"], "sections": [] }
                , { "track": "NoKeys", "match": [], "sections": [ { "pct": 0.0, "name": "Start" } ] }
                """);

            Assert.Equal(new[] { "Venue" }, tracks.Select(t => t.Track));
        }

        [Fact]
        public void Parse_DropsBlankKeys_AndUnusableSections()
        {
            var tracks = Parse("""
                { "track": "Venue", "match": ["", "  ", "=", "VENUE"], "configs": ["", "GP"],
                  "sections": [
                    { "pct": 0.5, "name": "Back" },
                    { "pct": 0.0, "name": "Start" },
                    { "pct": 1.5, "name": "Off the lap" },
                    { "pct": 0.7, "name": "  " }
                  ] }
                """);

            var t = Assert.Single(tracks);
            Assert.Equal(new[] { "venue" }, t.Match);
            Assert.Equal(new[] { "gp" }, t.Configs);
            Assert.Equal(new[] { "Start", "Back" }, t.Sections.Select(s => s.Name));
        }

        [Fact]
        public void Parse_IgnoresAnEndThatIsNotAfterTheStartAndOnTheLap()
        {
            var t = Assert.Single(Parse("""
                { "track": "Venue", "match": ["venue"], "sections": [
                    { "pct": 0.0, "end": 0.1, "name": "Good" },
                    { "pct": 0.2, "end": 0.2, "name": "Empty" },
                    { "pct": 0.4, "end": 0.3, "name": "Backwards" },
                    { "pct": 0.5, "end": 1.2, "name": "Off the lap" },
                    { "pct": 0.6, "name": "None" }
                  ] }
                """));

            Assert.Equal(new float?[] { 0.1f, null, null, null, null }, t.Sections.Select(s => s.End));
        }

        [Fact]
        public void Parse_ReturnsNull_WithoutATracksArray()
        {
            Assert.Null(TrackSectionCatalog.Parse("{ \"something\": [] }"));
        }

        // --- Resolve rules ---

        [Fact]
        public void Resolve_PrefersAConfigSpecificEntry_OverAVenueWideOne()
        {
            var tracks = Parse("""
                { "track": "Venue (any)", "match": ["venue"], "sections": [ { "pct": 0.0, "name": "A" } ] },
                { "track": "Venue GP", "match": ["venue"], "configs": ["gp"], "sections": [ { "pct": 0.0, "name": "B" } ] }
                """);

            Assert.Equal("Venue GP", TrackSectionCatalog.Resolve(tracks, "venue gp", "Venue", "")!.Track);
            Assert.Equal("Venue (any)", TrackSectionCatalog.Resolve(tracks, "venue national", "Venue", "National")!.Track);
        }

        [Fact]
        public void Resolve_ConfigKeysMatchWholeWordsOnly()
        {
            var tracks = Parse("""
                { "track": "Venue GP", "match": ["venue"], "configs": ["gp"], "sections": [ { "pct": 0.0, "name": "A" } ] }
                """);

            Assert.NotNull(TrackSectionCatalog.Resolve(tracks, "venue gp", "Venue", ""));
            // "gpshort" is a different layout: it must not inherit the GP percentages.
            Assert.Null(TrackSectionCatalog.Resolve(tracks, "venue gpshort", "Venue", ""));
        }

        [Fact]
        public void Resolve_ExactSlugKeys_DoNotMatchLongerSlugs()
        {
            var tracks = Parse("""
                { "track": "Laguna Seca", "match": ["=lagunaseca"], "sections": [ { "pct": 0.0, "name": "A" } ] }
                """);

            Assert.NotNull(TrackSectionCatalog.Resolve(tracks, "lagunaseca", "WeatherTech Raceway Laguna Seca", ""));
            Assert.Null(TrackSectionCatalog.Resolve(tracks, "lagunaseca school", "WeatherTech Raceway Laguna Seca", ""));
        }

        [Fact]
        public void Resolve_PrefersAnExactSlug_OverAVenueAndConfigMatch()
        {
            var tracks = Parse("""
                { "track": "Venue", "match": ["venue"], "configs": ["full"], "sections": [ { "pct": 0.0, "name": "A" } ] },
                { "track": "Venue 2026", "match": ["=venue 2026 full"], "sections": [ { "pct": 0.0, "name": "B" } ] }
                """);

            Assert.Equal("Venue 2026", TrackSectionCatalog.Resolve(tracks, "venue 2026 full", "Venue", "Full")!.Track);
            Assert.Equal("Venue", TrackSectionCatalog.Resolve(tracks, "venue full", "Venue", "Full")!.Track);
        }

        [Fact]
        public void Resolve_VenueKeysMatchTheDisplayNameToo()
        {
            var tracks = Parse(Venue);

            Assert.NotNull(TrackSectionCatalog.Resolve(tracks, "vn 2024", "The Venue Circuit", ""));
            Assert.Null(TrackSectionCatalog.Resolve(tracks, "elsewhere", "Another Circuit", ""));
        }
    }
}
