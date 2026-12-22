namespace VISOR.ViewModels
{
    /// <summary>
    /// What the ⚙ gear symbol shows.
    /// </summary>
    public enum ShiftState
    {
        Normal,     // light gray
        Approach,   // solid amber: shift point coming up
        ShiftNow,   // flashing white/red: shift now
        Limiter     // solid red: at redline / on the rev limiter
    }

    /// <summary>
    /// Turns RPM into the gear symbol's state, frame by frame.
    ///
    /// The cue leads the shift point by a reaction time: the flash triggers when the RPM
    /// *projected* <see cref="ReactionLeadSeconds"/> ahead (from how fast RPM is climbing)
    /// reaches the shift point. In low gears, where RPM climbs fastest, that brings the cue
    /// noticeably earlier; in top gear it barely moves. The limiter state uses actual RPM.
    ///
    /// Amber is timed rather than a fixed RPM band: it comes on about
    /// <see cref="ApproachSeconds"/> before the flash at the current climb rate, so it warns for
    /// the same length of time in every gear and car and isn't left on just because an upshift
    /// landed close to the shift point.
    ///
    /// Plain numbers in, state out: no WPF or SDK dependency, so it's unit-tested directly.
    /// </summary>
    public sealed class ShiftCue
    {
        public const double ReactionLeadSeconds = 0.15;

        public const double ApproachSeconds = 0.5;

        // Amber is always on within this many RPM of the shift point, so it still shows when RPM
        // climbs slowly...
        public const int MinApproachRpm = 200;

        // ...and never further below it than this fraction, so a spike in the climb rate
        // (wheelspin, a kerb) can't turn most of the rev range amber.
        public const double MaxApproachFraction = 0.15;

        // Once a state is reached it holds until RPM falls this far below its threshold (or the
        // gear changes), so RPM hovering at a threshold can't flicker it.
        public const int HysteresisRpm = 150;

        private const double RateSmoothing = 0.3;   // exponential average weight per frame (~3-frame time constant at 60 Hz)
        private const double MaxFrameGap = 0.1;     // s; longer gaps (pauses, reconnects) restart the rate
        private const double StaleWindow = 1.0;     // s; a slightly older frame is stale, a much older one is a session reset

        private int _gear = int.MinValue;
        private double _lastTime = double.NaN;
        private float _lastRpm;
        private double _rate;
        private float _approachFromRpm;   // RPM where this gear left Normal

        public ShiftState State { get; private set; } = ShiftState.Normal;

        /// <summary>Smoothed RPM change per second in the current gear.</summary>
        public double RpmRate => _rate;

        /// <param name="sessionTime">This frame's SessionTime, in seconds.</param>
        /// <param name="gear">Current gear: -1 reverse, 0 neutral.</param>
        /// <param name="rpm">Engine RPM.</param>
        /// <param name="active">Indicator on and applicable (setting on, on track, not in pits or on the pit limiter).</param>
        /// <param name="revLimiterActive">The car reports its rev limiter is active (EngineWarnings).</param>
        /// <param name="redLine">The car's redline, in RPM.</param>
        /// <param name="shiftRpm">Shift point for this gear; 0 when there's nothing to shift to (top gear).</param>
        public ShiftState Update(double sessionTime, int gear, float rpm, bool active, bool revLimiterActive,
            float redLine, int shiftRpm)
        {
            // Frames reach the UI in order, but a frame no newer than the last one (a repeated
            // sample) is ignored rather than read as a zero-time step. A much older one means the
            // session clock restarted.
            if (!double.IsNaN(_lastTime) && sessionTime <= _lastTime && sessionTime > _lastTime - StaleWindow)
                return State;

            bool sameGear = gear == _gear;
            if (!sameGear || double.IsNaN(_lastTime))
            {
                _rate = 0;
            }
            else
            {
                double dt = sessionTime - _lastTime;
                if (dt > 0 && dt <= MaxFrameGap)
                    _rate += RateSmoothing * ((rpm - _lastRpm) / dt - _rate);
                else
                    _rate = 0;
            }

            _gear = gear;
            _lastTime = sessionTime;
            _lastRpm = rpm;

            var next = active && gear >= 1
                ? Compute(rpm, sameGear, revLimiterActive, redLine, shiftRpm)
                : ShiftState.Normal;
            if (next != ShiftState.Normal && (!sameGear || State == ShiftState.Normal))
                _approachFromRpm = rpm;
            State = next;
            return next;
        }

        public void Reset()
        {
            _gear = int.MinValue;
            _lastTime = double.NaN;
            _rate = 0;
            State = ShiftState.Normal;
        }

        private ShiftState Compute(float rpm, bool sameGear, bool revLimiterActive, float redLine, int shiftRpm)
        {
            // A state already showing in this gear stays until RPM drops past the hysteresis band.
            float Hold(ShiftState state) => sameGear && State >= state ? HysteresisRpm : 0;

            if (revLimiterActive || (redLine > 0 && rpm >= redLine - Hold(ShiftState.Limiter)))
                return ShiftState.Limiter;

            // Top gear (shift RPM 0) only ever shows the limiter state.
            if (shiftRpm <= 0) return ShiftState.Normal;

            double projected = rpm + Math.Max(_rate, 0) * ReactionLeadSeconds;

            if (projected >= shiftRpm - Hold(ShiftState.ShiftNow))
                return ShiftState.ShiftNow;

            // Amber holds on the RPM it came on at, not on the threshold: the threshold moves with
            // the climb rate, which drops on a bump or a brief lift.
            if (sameGear && State != ShiftState.Normal && rpm >= _approachFromRpm - HysteresisRpm)
                return ShiftState.Approach;

            bool soon = rpm + Math.Max(_rate, 0) * (ReactionLeadSeconds + ApproachSeconds) >= shiftRpm
                        && rpm >= shiftRpm * (1 - MaxApproachFraction);
            if (soon || rpm >= shiftRpm - MinApproachRpm)
                return ShiftState.Approach;

            return ShiftState.Normal;
        }
    }
}

namespace VISOR.ViewModels
{
    /// <summary>
    /// Tracks whether one gear's shift cue has stopped moving, for the calibration dot.
    ///
    /// The dot answers "is this gear's shift point still moving?", not "has the learner passed
    /// its full confidence check?". A gear can settle while the learner keeps refining it in the
    /// background (e.g. 1st gear stepping up on a track with little hard acceleration low in
    /// 2nd): what matters to the driver is that the cue has stopped changing.
    ///
    /// Settled once the cue has stayed within <see cref="StableBandRpm"/> of where it settled
    /// for <see cref="SettleSeconds"/> of actual driving. A cue that's just the car's own light
    /// (nothing learned yet) never counts as settled, so "nothing is happening" can't show green.
    /// </summary>
    public sealed class CueStability
    {
        public const int StableBandRpm = 100;
        public const double SettleSeconds = 180;

        private int _anchor;
        private double _stableFor;

        public bool Settled => _anchor > 0 && _stableFor >= SettleSeconds;

        /// <param name="cueRpm">The cue currently in effect for this gear.</param>
        /// <param name="fromLearning">True if the cue comes from learning (learned or stepping up), false if it's the car's light.</param>
        /// <param name="drivingSeconds">Time spent actually driving (on track, eligible) since the last call.</param>
        public void Observe(int cueRpm, bool fromLearning, double drivingSeconds)
        {
            if (!fromLearning || cueRpm <= 0)
            {
                Reset();
                return;
            }
            if (_anchor == 0 || Math.Abs(cueRpm - _anchor) > StableBandRpm)
            {
                _anchor = cueRpm;      // moved: start timing again from here
                _stableFor = 0;
                return;
            }
            _stableFor += Math.Max(drivingSeconds, 0);
        }

        public void Reset()
        {
            _anchor = 0;
            _stableFor = 0;
        }
    }
}
