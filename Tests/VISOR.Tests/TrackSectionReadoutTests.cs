using VISOR.TrackData;
using Xunit;

namespace VISOR.Tests
{
    public class TrackSectionReadoutTests
    {
        // Turn 1, a stretch with no name, Turn 2 running straight into Turn 3, then nothing.
        private static readonly TrackSectionSet Lap = Set("""
            { "pct": 0.10, "end": 0.20, "name": "Turn 1" },
            { "pct": 0.50, "end": 0.60, "name": "Turn 2" },
            { "pct": 0.60, "end": 0.70, "name": "Turn 3" }
            """);

        private readonly TrackSectionReadout _readout = new();

        private static TrackSectionSet Set(string sections) => Assert.Single(TrackSectionCatalog.Parse(
            """{ "tracks": [ { "track": "T", "match": ["t"], "sections": [""" + sections + "] } ] }")!);

        [Fact]
        public void ClearsTheName_AMomentAfterTheCornerExit()
        {
            Assert.Equal("Turn 1", _readout.Update(Lap, 0.19f, 10.0));
            Assert.Equal("Turn 1", _readout.Update(Lap, 0.21f, 10.1));
            Assert.Equal("Turn 1", _readout.Update(Lap, 0.22f, 11.0));
            Assert.Null(_readout.Update(Lap, 0.23f, 11.2));
            Assert.Null(_readout.Update(Lap, 0.40f, 14.0));
        }

        [Fact]
        public void NameIsGoneWithinTwoSecondsOfTheExit_At60Hz()
        {
            _readout.Update(Lap, 0.15f, 0.0);
            double clearedAt = double.NaN;
            for (int frame = 0; double.IsNaN(clearedAt) && frame < 600; frame++)
            {
                double t = frame / 60.0;
                if (_readout.Update(Lap, 0.2001f + (float)t * 0.01f, t) == null)
                    clearedAt = t;
            }

            Assert.InRange(clearedAt, 0.5, 2.0);
        }

        [Fact]
        public void TheNextCorner_DoesNotWaitForTheLastNameToClear()
        {
            Assert.Equal("Turn 2", _readout.Update(Lap, 0.59f, 10.0));
            Assert.Equal("Turn 2", _readout.Update(Lap, 0.61f, 10.1));
            Assert.Equal("Turn 3", _readout.Update(Lap, 0.62f, 10.4));
        }

        [Fact]
        public void DoesNotFlap_OnABoundary()
        {
            _readout.Update(Lap, 0.599f, 10.0);
            for (int i = 1; i <= 30; i++)
                Assert.Equal("Turn 2", _readout.Update(Lap, i % 2 == 0 ? 0.599f : 0.601f, 10.0 + i * 0.1));
        }

        [Fact]
        public void StartsAtOnce_OnTheFirstFixAndAfterAReset()
        {
            Assert.Null(_readout.Update(Lap, 0.30f, 5.0));
            _readout.Reset();
            Assert.Equal("Turn 2", _readout.Update(Lap, 0.55f, 5.1));
        }

        [Fact]
        public void RestartsTheWait_WhenTheClockGoesBack()
        {
            _readout.Update(Lap, 0.19f, 100.0);
            _readout.Update(Lap, 0.21f, 100.1);
            Assert.Equal("Turn 1", _readout.Update(Lap, 0.21f, 20.0));
            Assert.Null(_readout.Update(Lap, 0.21f, 21.1));
        }

        [Fact]
        public void WithoutEnds_EachSectionRunsToTheNext_AndTheLastAcrossTheLine()
        {
            var set = Set("""{ "pct": 0.1, "name": "A" }, { "pct": 0.5, "name": "B" }""");

            Assert.Equal("A", set.Sections[set.IndexAt(0.45f)].Name);
            Assert.Equal("B", set.Sections[set.IndexAt(0.99f)].Name);
            Assert.Equal("B", set.Sections[set.IndexAt(0.05f)].Name);
        }

        [Fact]
        public void AheadOfTheFirstSection_IsBlank_WhenTheLastOneHasEnded()
        {
            Assert.Equal(TrackSectionSet.NoSection, Lap.IndexAt(0.05f));
        }
    }
}
