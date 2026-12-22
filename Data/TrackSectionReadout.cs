namespace VISOR.TrackData
{
    /// <summary>
    /// Turns the player's lap position into the section name to show, frame by frame.
    ///
    /// Boundaries are never metre-accurate, so the name must not flap between two sections at
    /// one: a new section replaces the shown one only after it has held for a short dwell. Past
    /// the end of a corner, with no other section begun, the name stays for a moment and then
    /// clears; the next section cuts that short.
    /// </summary>
    public sealed class TrackSectionReadout
    {
        /// <summary>How long a new section must hold before its name shows.</summary>
        internal const double ConfirmDwellSec = 0.25;

        /// <summary>How long a corner's name stays after the car has left the corner.</summary>
        internal const double ClearDelaySec = 1.0;

        private const int NoFix = -2; // nothing shown yet: take the first section as it comes

        private int _shown = NoFix;
        private int _pending = NoFix;
        private double _pendingSince;

        /// <summary>
        /// The name to show at <paramref name="pct"/>, or null for none.
        /// <paramref name="now"/> is the session time in seconds.
        /// </summary>
        public string? Update(TrackSectionSet set, float pct, double now)
        {
            int current = set.IndexAt(pct);

            if (current == _shown || _shown == NoFix)
            {
                _shown = current;
                _pending = NoFix;
            }
            else if (current != _pending || now < _pendingSince)
            {
                // Newly entered, or the session clock went back (a replay was rewound).
                _pending = current;
                _pendingSince = now;
            }
            else if (now - _pendingSince >= (current == TrackSectionSet.NoSection ? ClearDelaySec : ConfirmDwellSec))
            {
                _shown = current;
                _pending = NoFix;
            }

            return _shown >= 0 ? set.Sections[_shown].Name : null;
        }

        /// <summary>Forget the shown section, so the next update takes a fresh fix.</summary>
        public void Reset()
        {
            _shown = NoFix;
            _pending = NoFix;
        }
    }
}
