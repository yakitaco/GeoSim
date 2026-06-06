using System;
using GeoSim.Configuration;

namespace GeoSim.Core
{
    /// <summary>
    /// Tracks fixed simulation time independently from Unity frame time.
    /// </summary>
    public sealed class SimulationClock
    {
        private readonly double _minimumTimeScale;
        private readonly double _maximumTimeScale;
        private double _accumulatorSeconds;

        /// <summary>Initializes a clock from validated simulation configuration.</summary>
        /// <param name="config">Fixed tick, scale bounds, and initial pause settings.</param>
        public SimulationClock(SimulationConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            FixedTickSeconds = config.FixedTickSeconds;
            _minimumTimeScale = config.MinimumTimeScale;
            _maximumTimeScale = config.MaximumTimeScale;
            TimeScale = config.InitialTimeScale;
            IsPaused = config.StartPaused;
        }

        /// <summary>Gets the number of completed fixed ticks.</summary>
        public long TickIndex { get; private set; }

        /// <summary>Gets the current simulation time in seconds.</summary>
        public double SimulationTimeSeconds
        {
            get { return TickIndex * FixedTickSeconds; }
        }

        /// <summary>Gets the immutable duration of one simulation tick in seconds.</summary>
        public double FixedTickSeconds { get; }

        /// <summary>Gets the real-time accumulator multiplier.</summary>
        public double TimeScale { get; private set; }

        /// <summary>Gets whether automatic tick advancement is paused.</summary>
        public bool IsPaused { get; private set; }

        internal double AccumulatorSeconds
        {
            get { return _accumulatorSeconds; }
        }

        /// <summary>Pauses automatic tick advancement while retaining fractional backlog.</summary>
        public void Pause()
        {
            IsPaused = true;
        }

        /// <summary>Resumes automatic tick advancement.</summary>
        public void Resume()
        {
            IsPaused = false;
        }

        /// <summary>Changes the real-time accumulation multiplier.</summary>
        /// <param name="timeScale">Finite multiplier within the configured bounds.</param>
        /// <exception cref="ArgumentOutOfRangeException">The multiplier is non-finite or out of range.</exception>
        public void SetTimeScale(double timeScale)
        {
            if (double.IsNaN(timeScale) || double.IsInfinity(timeScale)
                || timeScale < _minimumTimeScale || timeScale > _maximumTimeScale)
            {
                throw new ArgumentOutOfRangeException(nameof(timeScale), "Time scale is outside the configured finite range.");
            }

            TimeScale = timeScale;
        }

        /// <summary>Adds unscaled real time to the automatic tick accumulator.</summary>
        /// <param name="unscaledDeltaSeconds">Non-negative finite frame duration in seconds.</param>
        /// <exception cref="ArgumentOutOfRangeException">The delta is negative, non-finite, or overflows the accumulator.</exception>
        public void AccumulateRealTime(double unscaledDeltaSeconds)
        {
            if (double.IsNaN(unscaledDeltaSeconds) || double.IsInfinity(unscaledDeltaSeconds) || unscaledDeltaSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(unscaledDeltaSeconds), "Frame delta must be finite and non-negative.");
            }

            if (IsPaused || unscaledDeltaSeconds == 0.0)
            {
                return;
            }

            double accumulated = _accumulatorSeconds + unscaledDeltaSeconds * TimeScale;
            if (double.IsNaN(accumulated) || double.IsInfinity(accumulated))
            {
                throw new ArgumentOutOfRangeException(nameof(unscaledDeltaSeconds), "Frame delta would overflow the simulation accumulator.");
            }

            _accumulatorSeconds = accumulated;
        }

        /// <summary>Consumes one automatic tick when enough accumulated time is available.</summary>
        /// <returns>True when a tick was consumed.</returns>
        public bool TryConsumeAutomaticTick()
        {
            if (IsPaused || _accumulatorSeconds < FixedTickSeconds)
            {
                return false;
            }

            _accumulatorSeconds -= FixedTickSeconds;
            AdvanceOneTick();
            return true;
        }

        /// <summary>Consumes exactly one tick only while the clock is paused.</summary>
        /// <returns>True when a paused step was consumed.</returns>
        public bool TryConsumeStepTick()
        {
            if (!IsPaused)
            {
                return false;
            }

            AdvanceOneTick();
            return true;
        }

        private void AdvanceOneTick()
        {
            if (TickIndex == long.MaxValue)
            {
                throw new OverflowException("Simulation tick index is exhausted.");
            }

            TickIndex++;
        }
    }
}
