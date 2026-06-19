using System;
using System.Collections.Generic;
using GeoSim.Configuration;

namespace GeoSim.Core
{
    /// <summary>
    /// Owns the core services and lifecycle for one simulation run.
    /// </summary>
    public sealed class SimulationWorld : IDisposable
    {
        private readonly Dictionary<Type, IDisposable> _ownedServices = new Dictionary<Type, IDisposable>();
        private readonly List<IDisposable> _serviceDisposalOrder = new List<IDisposable>();
        private SimulationWorldState _state;

        internal SimulationWorld(
            GeoSimConfig config,
            ISimulationLogSink logSink)
        {
            SimulationClock clock = new SimulationClock(config.Simulation);
            Logger = new SimulationLogger(clock, logSink, ParseLogLevel(config.General.MinimumLogLevel));
            EventBus = new SimulationEventBus(Logger);
            EventIdGenerator = new SimulationEventIdGenerator();
            EntityIdGenerator = new EntityIdGenerator();
            EntityRegistry = new EntityRegistry();
            Random = new SeededRandom(config.General.MasterSeed);
            Context = new SimulationContext(
                clock,
                EventBus,
                EventIdGenerator,
                EntityIdGenerator,
                EntityRegistry,
                Random,
                Logger);
            Loop = new SimulationLoop(
                clock,
                EventBus,
                Logger,
                config.Simulation.MaximumTicksPerFrame,
                Fault);
            _state = SimulationWorldState.Ready;
        }

        /// <summary>Gets the current lifecycle state.</summary>
        public SimulationWorldState State
        {
            get { return _state; }
        }

        /// <summary>Gets the world clock.</summary>
        public SimulationClock Clock
        {
            get { return Context.Clock; }
        }

        /// <summary>Gets the world simulation loop.</summary>
        public SimulationLoop Loop { get; }

        /// <summary>Gets the world event bus.</summary>
        public SimulationEventBus EventBus { get; }

        /// <summary>Gets the event identifier generator.</summary>
        public SimulationEventIdGenerator EventIdGenerator { get; }

        /// <summary>Gets the entity identifier generator.</summary>
        public EntityIdGenerator EntityIdGenerator { get; }

        /// <summary>Gets the entity registry.</summary>
        public EntityRegistry EntityRegistry { get; }

        /// <summary>Gets the deterministic random service.</summary>
        public SeededRandom Random { get; }

        /// <summary>Gets the structured logger.</summary>
        public SimulationLogger Logger { get; }

        /// <summary>Gets the read-only service context for tick systems.</summary>
        public SimulationContext Context { get; }

        /// <summary>
        /// Registers a disposable service owned by this world before simulation starts.
        /// </summary>
        /// <typeparam name="TService">The service type used for lookup.</typeparam>
        /// <param name="service">The service whose lifetime transfers to this world.</param>
        /// <exception cref="ArgumentNullException">The service is null.</exception>
        /// <exception cref="InvalidOperationException">The world has started or the service type is already registered.</exception>
        public void RegisterService<TService>(TService service)
            where TService : class, IDisposable
        {
            EnsureNotDisposed();
            if (_state != SimulationWorldState.Ready)
            {
                throw new InvalidOperationException("World services can only be registered before the world starts.");
            }

            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            Type serviceType = typeof(TService);
            if (_ownedServices.ContainsKey(serviceType))
            {
                throw new InvalidOperationException("A service of this type is already registered.");
            }

            foreach (IDisposable ownedService in _serviceDisposalOrder)
            {
                if (ReferenceEquals(ownedService, service))
                {
                    throw new InvalidOperationException("The same service instance cannot be registered more than once.");
                }
            }

            _ownedServices.Add(serviceType, service);
            _serviceDisposalOrder.Add(service);
        }

        /// <summary>Attempts to retrieve a service registered under the requested type.</summary>
        /// <typeparam name="TService">The service type used during registration.</typeparam>
        /// <param name="service">The service when found; otherwise null.</param>
        /// <returns>True when a service of the requested type is registered.</returns>
        /// <exception cref="InvalidOperationException">The world has been disposed.</exception>
        public bool TryGetService<TService>(out TService service)
            where TService : class
        {
            EnsureNotDisposed();
            IDisposable registeredService;
            if (_ownedServices.TryGetValue(typeof(TService), out registeredService))
            {
                service = (TService)registeredService;
                return true;
            }

            service = null;
            return false;
        }

        /// <summary>Starts fixed-tick processing after world construction.</summary>
        public void Start()
        {
            EnsureNotDisposed();
            if (_state != SimulationWorldState.Ready)
            {
                throw new InvalidOperationException("Only a ready world can be started.");
            }

            Loop.Start();
            _state = Clock.IsPaused ? SimulationWorldState.Paused : SimulationWorldState.Running;
        }

        /// <summary>Pauses a running world.</summary>
        public void Pause()
        {
            EnsureNotDisposed();
            if (_state == SimulationWorldState.Paused)
            {
                return;
            }

            EnsureState(SimulationWorldState.Running);
            Clock.Pause();
            _state = SimulationWorldState.Paused;
        }

        /// <summary>Resumes a paused world.</summary>
        public void Resume()
        {
            EnsureNotDisposed();
            if (_state == SimulationWorldState.Running)
            {
                return;
            }

            EnsureState(SimulationWorldState.Paused);
            Clock.Resume();
            _state = SimulationWorldState.Running;
        }

        /// <summary>Executes exactly one tick when the world is paused.</summary>
        /// <returns>True when one tick was executed.</returns>
        public bool StepOnce()
        {
            EnsureNotDisposed();
            if (_state != SimulationWorldState.Paused)
            {
                return false;
            }

            bool stepped = Loop.StepOnce();
            if (_state == SimulationWorldState.Faulted)
            {
                return stepped;
            }

            return stepped;
        }

        /// <summary>Advances the world from one unscaled Unity frame delta.</summary>
        /// <param name="unscaledDeltaSeconds">Unscaled real frame duration in seconds.</param>
        /// <returns>The number of fixed ticks executed.</returns>
        public int AdvanceFrame(double unscaledDeltaSeconds)
        {
            EnsureNotDisposed();
            if (_state != SimulationWorldState.Running && _state != SimulationWorldState.Paused)
            {
                throw new InvalidOperationException("Only a running or paused world can advance.");
            }

            int ticks = Loop.AdvanceFrame(unscaledDeltaSeconds);
            return ticks;
        }

        /// <summary>Stops processing and releases all world-owned services.</summary>
        public void Dispose()
        {
            if (_state == SimulationWorldState.Disposed)
            {
                return;
            }

            Loop.Stop();
            var serviceDisposalFailures = new List<Exception>();
            for (int index = _serviceDisposalOrder.Count - 1; index >= 0; index--)
            {
                try
                {
                    _serviceDisposalOrder[index].Dispose();
                }
                catch (Exception exception)
                {
                    serviceDisposalFailures.Add(exception);
                }
            }

            _serviceDisposalOrder.Clear();
            _ownedServices.Clear();
            EventBus.Clear();
            EntityRegistry.Clear();
            _state = SimulationWorldState.Disposed;

            foreach (Exception exception in serviceDisposalFailures)
            {
                Logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.InitializationError,
                    nameof(SimulationWorld),
                    "world.service.dispose.failed",
                    "A world-owned service failed to dispose; cleanup continued.",
                    exception: exception);
            }

            if (serviceDisposalFailures.Count > 0)
            {
                throw new AggregateException("One or more world-owned services failed to dispose.", serviceDisposalFailures);
            }
        }

        internal void Fault(Exception exception)
        {
            if (_state == SimulationWorldState.Disposed)
            {
                return;
            }

            _state = SimulationWorldState.Faulted;
            Loop.Stop();
        }

        private void EnsureNotDisposed()
        {
            if (_state == SimulationWorldState.Disposed)
            {
                throw new InvalidOperationException("The simulation world has been disposed.");
            }
        }

        private void EnsureState(SimulationWorldState expected)
        {
            if (_state != expected)
            {
                throw new InvalidOperationException("The requested operation is not valid in the current world state.");
            }
        }

        private static SimulationLogLevel ParseLogLevel(string value)
        {
            switch (value)
            {
                case "Trace": return SimulationLogLevel.Trace;
                case "Debug": return SimulationLogLevel.Debug;
                case "Information": return SimulationLogLevel.Information;
                case "Warning": return SimulationLogLevel.Warning;
                case "Error": return SimulationLogLevel.Error;
                default: throw new ArgumentOutOfRangeException(nameof(value), "Unsupported minimum log level.");
            }
        }
    }
}
