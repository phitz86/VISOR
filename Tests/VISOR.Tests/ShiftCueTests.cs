using VISOR.ViewModels;
using Xunit;

namespace VISOR.Tests
{
    public class ShiftCueTests
    {
        private const float RedLine = 7500;
        private const int Shift = 7000;
        private const double Dt = 1.0 / 60.0;

        // Climbs RPM at a steady rate in one gear, returning the RPM at which ShiftNow first shows.
        private static double FirstShiftNowRpm(double rpmPerSecond, double startRpm = 5000)
        {
            var cue = new ShiftCue();
            double t = 100, rpm = startRpm;
            while (rpm < RedLine)
            {
                var state = cue.Update(t, 2, (float)rpm, active: true, revLimiterActive: false, RedLine, Shift);
                if (state == ShiftState.ShiftNow) return rpm;
                t += Dt;
                rpm += rpmPerSecond * Dt;
            }
            return double.NaN;
        }

        [Fact]
        public void LeadsShiftPoint_ByReactionTime_WhenRpmClimbsFast()
        {
            // 3000 RPM/s (a low gear): cue should come ~0.15 s * 3000 = ~450 RPM early.
            double at = FirstShiftNowRpm(3000);
            Assert.InRange(at, Shift - 3000 * ShiftCue.ReactionLeadSeconds - 60, Shift - 3000 * ShiftCue.ReactionLeadSeconds + 60);
        }

        [Fact]
        public void BarelyLeads_WhenRpmClimbsSlowly()
        {
            // 200 RPM/s (top-gear-like): ~30 RPM early at most.
            double at = FirstShiftNowRpm(200);
            Assert.InRange(at, Shift - 40, Shift);
        }

        [Fact]
        public void NoLead_AtSteadyRpm()
        {
            var cue = new ShiftCue();
            for (int i = 0; i < 120; i++)
                Assert.NotEqual(ShiftState.ShiftNow, cue.Update(100 + i * Dt, 3, Shift - 20, true, false, RedLine, Shift));
        }

        // Climbs from startRpm and returns how long amber shows before the flash.
        private static double AmberSeconds(double rpmPerSecond, double startRpm = 4000)
        {
            var cue = new ShiftCue();
            double t = 100, rpm = startRpm, amber = 0;
            while (rpm < RedLine)
            {
                var state = cue.Update(t, 2, (float)rpm, true, false, RedLine, Shift);
                if (state == ShiftState.ShiftNow) break;
                if (state == ShiftState.Approach) amber += Dt;
                t += Dt;
                rpm += rpmPerSecond * Dt;
            }
            return amber;
        }

        [Theory]
        [InlineData(500)]
        [InlineData(1000)]
        [InlineData(1500)]
        public void Amber_LeadsFlash_ByTheSameTime(double rpmPerSecond)
        {
            Assert.InRange(AmberSeconds(rpmPerSecond), ShiftCue.ApproachSeconds - 0.08, ShiftCue.ApproachSeconds + 0.08);
        }

        [Fact]
        public void Amber_HasMinimumBand_AtSteadyRpm()
        {
            var cue = new ShiftCue();
            Assert.Equal(ShiftState.Normal, cue.Update(100, 3, Shift - ShiftCue.MinApproachRpm - 10, true, false, RedLine, Shift));
            Assert.Equal(ShiftState.Approach, cue.Update(101, 3, Shift - ShiftCue.MinApproachRpm, true, false, RedLine, Shift));
        }

        [Fact]
        public void Amber_IsCapped_WhenRpmSpikes()
        {
            var cue = new ShiftCue();
            double floor = Shift * (1 - ShiftCue.MaxApproachFraction);
            double t = 100;
            for (double rpm = 3000; rpm < floor - 50; rpm += 8000 * Dt, t += Dt)   // wheelspin-like climb
                Assert.Equal(ShiftState.Normal, cue.Update(t, 1, (float)rpm, true, false, RedLine, Shift));
        }

        [Fact]
        public void Amber_Holds_WhenClimbStalls_AndReleasesWhenRpmDrops()
        {
            var cue = new ShiftCue();
            double t = 100;
            float rpm = 5800;
            while (cue.Update(t += Dt, 2, rpm, true, false, RedLine, Shift) == ShiftState.Normal) rpm += 1500 * (float)Dt;
            // Climb stops (brief lift, bump): the threshold moves back up, amber stays.
            for (int i = 0; i < 60; i++)
                Assert.Equal(ShiftState.Approach, cue.Update(t += Dt, 2, rpm, true, false, RedLine, Shift));
            Assert.Equal(ShiftState.Normal, cue.Update(t += 1, 2, rpm - ShiftCue.HysteresisRpm - 50, true, false, RedLine, Shift));
        }

        [Fact]
        public void GearChange_ResetsRate()
        {
            var cue = new ShiftCue();
            double t = 100;
            for (int i = 0; i < 60; i++, t += Dt)
                cue.Update(t, 2, (float)(5000 + i * 50), true, false, RedLine, Shift);
            Assert.True(cue.RpmRate > 1000);

            cue.Update(t, 3, 5200, true, false, RedLine, Shift);
            Assert.Equal(0, cue.RpmRate);
        }

        [Fact]
        public void StaleFrame_IsIgnored()
        {
            var cue = new ShiftCue();
            cue.Update(100.0, 2, 6000, true, false, RedLine, Shift);
            cue.Update(100.1, 2, 6100, true, false, RedLine, Shift);
            double rate = cue.RpmRate;

            // An older frame arriving late must not disturb the rate or the state.
            var state = cue.Update(100.05, 2, 9000, true, false, RedLine, Shift);
            Assert.Equal(rate, cue.RpmRate);
            Assert.NotEqual(ShiftState.Limiter, state);
        }

        [Fact]
        public void LimiterTakesPriority_AndUsesActualRpm()
        {
            var cue = new ShiftCue();
            Assert.Equal(ShiftState.Limiter, cue.Update(100, 2, RedLine, true, false, RedLine, Shift));
            Assert.Equal(ShiftState.Limiter, cue.Update(101, 2, 5000, true, revLimiterActive: true, RedLine, Shift));
        }

        [Fact]
        public void TopGear_OnlyShowsLimiter()
        {
            var cue = new ShiftCue();
            Assert.Equal(ShiftState.Normal, cue.Update(100, 6, 7200, true, false, RedLine, shiftRpm: 0));
            Assert.Equal(ShiftState.Limiter, cue.Update(100.1, 6, RedLine, true, false, RedLine, 0));
        }

        [Fact]
        public void Hysteresis_HoldsState_ThenReleases()
        {
            var cue = new ShiftCue();
            double t = 100;
            Assert.Equal(ShiftState.ShiftNow, cue.Update(t += 1, 2, Shift, true, false, RedLine, Shift));
            // RPM dips a little: still ShiftNow (inside hysteresis band). Big frame gaps keep the rate at 0.
            Assert.Equal(ShiftState.ShiftNow, cue.Update(t += 1, 2, Shift - 100, true, false, RedLine, Shift));
            // Dips past the band: falls back to amber.
            Assert.Equal(ShiftState.Approach, cue.Update(t += 1, 2, Shift - 200, true, false, RedLine, Shift));
        }

        [Fact]
        public void Inactive_IsAlwaysNormal()
        {
            var cue = new ShiftCue();
            Assert.Equal(ShiftState.Normal, cue.Update(100, 2, RedLine, active: false, false, RedLine, Shift));
        }
    }
}
