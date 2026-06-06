using System;
using System.Collections.Generic;

namespace GeoSim.Core
{
    /// <summary>
    /// Advances a fixed-tick clock and executes systems in stable stage order.
    /// </summary>
    public sealed class SimulationLoop
    {
        private readonly SimulationClock _clock;
        private readonly SimulationEventBus _eventBus;
        private readonly SimulationLogger _logger;
        private readonly int _maximumTicksPerFrame;
        private readonly Action<Exception> _faultWorld;
        private readonly List<ISimulationTickSystem> _systems = new List<ISimulationTickSystem>();
        private bool _started;

        internal SimulationLoop(
            SimulationClock clock,
            SimulationEventBus eventBus,
            SimulationLogger logger,
            int maximumTicksPerFrame,
            Action<Exception> faultWorld)
        {
            _clock = clock;
            _eventBus = eventBus;
            _logger = logger;
            _maximumTicksPerFrame = maximumTicksPerFrame;
            _faultWorld = faultWorld;
        }

        /// <summary>Registers a system before the loop starts.</summary>
        /// <param name="system">System to register.</param>
        /// <exception cref="ArgumentNullException">The system is null.</exception>
        /// <exception cref="InvalidOperationException">The loop has started or the stage/order pair is duplicated.</exception>
        public void RegisterSystem(ISimulationTickSystem system)
        {
            if (system == null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (_started)
            {
                throw new InvalidOperationException("Systems may only be registered before the loop starts.");
            }

            if (!Enum.IsDefined(typeof(SimulationStage), system.Stage))
            {
                throw new ArgumentOutOfRangeException(nameof(system), "System stage is not defined.");
            }

            foreach (ISimulationTickSystem existing in _systems)
            {
                if (existing.Stage == system.Stage && existing.ExecutionOrder == system.ExecutionOrder)
                {
                    throw new InvalidOperationException("Execution order must be unique within each stage.");
                }
            }

            _systems.Add(system);
        }

        /// <summary>Sorts the registered systems and starts the loop.</summary>
        public void Start()
        {
            if (_started)
            {
                throw new InvalidOperationException("The simulation loop has already started.");
            }

            _systems.Sort((left, right) =>
            {
                int stageOrder = left.Stage.CompareTo(right.Stage);
                return stageOrder != 0 ? stageOrder : left.ExecutionOrder.CompareTo(right.ExecutionOrder);
            });
            _started = true;
        }

        /// <summary>Stops automatic and stepped tick processing.</summary>
        public void Stop()
        {
            _started = false;
        }

        /// <summary>Accumulates frame time and processes up to the configured tick limit.</summary>
        /// <param name="unscaledDeltaSeconds">Unscaled frame duration in seconds.</param>
        /// <returns>The number of fixed ticks executed.</returns>
        public int AdvanceFrame(double unscaledDeltaSeconds)
        {
            EnsureStarted();
            _clock.AccumulateRealTime(unscaledDeltaSeconds);
            int ticksExecuted = 0;
            while (_started && ticksExecuted < _maximumTicksPerFrame && _clock.TryConsumeAutomaticTick())
            {
                ExecuteTick();
                ticksExecuted++;
            }

            return ticksExecuted;
        }

        /// <summary>Executes exactly one tick when the clock is paused.</summary>
        /// <returns>True when a tick was executed.</returns>
        public bool StepOnce()
        {
            EnsureStarted();
            if (!_clock.TryConsumeStepTick())
            {
                return false;
            }

            ExecuteTick();
            return true;
        }

        private void ExecuteTick()
        {
            var context = new SimulationTickContext(
                _clock.TickIndex,
                _clock.SimulationTimeSeconds,
                _clock.FixedTickSeconds);

            for (int stageIndex = 0; stageIndex <= (int)SimulationStage.Diagnostics; stageIndex++)
            {
                SimulationStage stage = (SimulationStage)stageIndex;
                try
                {
                    foreach (ISimulationTickSystem system in _systems)
                    {
                        if (system.Stage == stage)
                        {
                            system.Tick(context);
                        }
                    }

                    if (stage == SimulationStage.ClockAdvance)
                    {
                        _eventBus.DispatchPending();
                    }
                }
                catch (Exception exception)
                {
                    _logger.Log(
                        SimulationLogLevel.Error,
                        SimulationLogCategory.CoreError,
                        nameof(SimulationLoop),
                        "core.tick.failed",
                        "A tick system failed; the world was faulted and remaining stages were skipped.",
                        exception: exception);
                    _started = false;
                    _faultWorld(exception);
                    return;
                }
            }
        }

        private void EnsureStarted()
        {
            if (!_started)
            {
                throw new InvalidOperationException("The simulation loop is not running.");
            }
        }
    }
}
