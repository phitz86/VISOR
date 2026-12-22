using VISOR.Diagnostics;
using VISOR.Settings;
using VISOR.Telemetry;
using VISOR.TrackData;

namespace VISOR.ViewModels
{
    /// <summary>
    /// Drives the Row 5 track-location readout: the name of the corner or section of the
    /// circuit the player is currently in ("Eau Rouge", "Kemmel Straight"), resolved from
    /// the static Data/TrackSections.json catalog by the player's LapDistPct. There is no
    /// sign hanging over the real track surface — this is that sign.
    ///
    /// Between corners, on a stretch with no name of its own, the readout is blank.
    /// <see cref="TrackSectionReadout"/> decides when a name appears and clears.
    ///
    /// On pit road the catalog's percentages describe the racing line the car is not on, so
    /// the readout says "Pit Lane" instead. Off-world (garage, towing: LapDistPct &lt; 0)
    /// the element hides entirely, as it does on any track the catalog doesn't know.
    /// </summary>
    public class TrackLocationViewModel : ObservableObject
    {
        private const string PitLaneLabel = "Pit Lane";

        private TrackSectionSet? _sectionSet;
        private string? _resolvedTrackKey;

        private readonly TrackSectionReadout _readout = new();

        private string _sectionName = string.Empty;
        private bool _locationVisible;

        public string SectionName { get => _sectionName; private set => Set(ref _sectionName, value); }
        public bool LocationVisible { get => _locationVisible; private set => Set(ref _locationVisible, value); }

        public void Update(SVappsLABSnapshot snapshot, SessionView dataProvider)
        {
            int playerIdx = snapshot.PlayerCarIdx;
            if (playerIdx < 0)
            {
                Hide();
                return;
            }

            ResolveTrackIfChanged(dataProvider);

            float pct = snapshot.CarIdxLapDistPct[playerIdx];
            bool onPitRoad = snapshot.CarIdxOnPitRoad[playerIdx];
            bool validPct = LapDistance.IsOnLap(pct);

            // Calibration aid: with Debug Mode on, show the live LapDistPct (and the
            // resolved section name, if any) on every track — including uncatalogued ones
            // and pit road — so true corner fractions can be read straight off a replay to
            // tune the catalog. Bypasses the dwell so the number tracks the car instantly.
            //
            // Note this is the user-facing Debug Mode setting, not a DEBUG build gate: it
            // ships, and anyone enabling verbose logging sees this too. The Config window's
            // Debug Settings hint says so, so keep the two in step if this changes.
            if (UserSettings.Instance.DebugModeEnabled && validPct)
            {
                string? label = ResolveSectionName(pct, onPitRoad);
                SectionName = label != null ? $"{label} · {pct:F3}" : $"{pct:F3}";
                LocationVisible = true;
                return;
            }

            if (_sectionSet == null)
            {
                Hide();
                return;
            }

            if (onPitRoad)
            {
                // Force a fresh section fix on pit exit rather than resuming a stale one.
                _readout.Reset();
                Show(PitLaneLabel);
                return;
            }

            if (!validPct)
            {
                Hide();
                return;
            }

            string? name = _readout.Update(_sectionSet, pct, snapshot.SessionTime);
            if (name == null)
            {
                LocationVisible = false; // between sections; not Hide(), which would forget the fix
                return;
            }

            Show(name);
        }

        /// <summary>
        /// The label for the current position without the dwell filter: "Pit Lane" on pit
        /// road, the catalog section name on track, or null between sections and on an
        /// uncatalogued track.
        /// Used only by the Debug-Mode readout.
        /// </summary>
        private string? ResolveSectionName(float pct, bool onPitRoad)
        {
            if (onPitRoad) return _sectionSet != null ? PitLaneLabel : null;
            if (_sectionSet == null) return null;
            int idx = _sectionSet.IndexAt(pct);
            return idx >= 0 ? _sectionSet.Sections[idx].Name : null;
        }

        private void ResolveTrackIfChanged(SessionView dataProvider)
        {
            // Track identity is from the session info, not telemetry: all three values from one view.
            var track = dataProvider.Track;
            string trackName = track.Name;
            string trackConfig = track.Config;
            string key = trackName + "|" + trackConfig;
            if (key == _resolvedTrackKey)
                return;

            _resolvedTrackKey = key;
            _readout.Reset();
            _sectionSet = TrackSectionCatalog.Resolve(
                trackName, track.DisplayName, trackConfig);

            Log.Info(_sectionSet != null
                ? $"[TrackLocation] '{trackName}' ({trackConfig}) -> {_sectionSet.Track}, {_sectionSet.Sections.Count} sections"
                : $"[TrackLocation] No section data for '{trackName}' ({trackConfig})");
        }

        private void Show(string name)
        {
            SectionName = name;
            LocationVisible = true;
        }

        private void Hide()
        {
            LocationVisible = false;
            _readout.Reset();
        }

        public void Reset()
        {
            _resolvedTrackKey = null;
            _sectionSet = null;
            SectionName = string.Empty;
            Hide();
        }
    }
}
