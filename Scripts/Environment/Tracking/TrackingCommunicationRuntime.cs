using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Environment.Communication;
using GeoSim.Geography;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Composes World-owned local tracking, central fusion, reporting, and communication services.</summary>
    public sealed class TrackingCommunicationRuntime : IDisposable
    {
        private readonly List<TrackManager> _managers;
        private readonly TrackIdGenerator _trackIdGenerator;
        private readonly CommunicationMessageIdGenerator _messageIdGenerator;
        private readonly TrackCapacityBudget _capacityBudget;
        private bool _disposed;

        /// <summary>Builds and registers tracking and communication systems on a ready World.</summary>
        public TrackingCommunicationRuntime(
            SimulationWorld world,
            GeoSimConfig config,
            EntityId centralFacilityId,
            IEnumerable<EntityId> facilityEndpoints,
            IEnumerable<CommunicationLinkBinding> links,
            IEnumerable<SensorTrackingBinding> sensorBindings,
            GeodesicCalculator geodesicCalculator)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!centralFacilityId.IsValid)
            {
                throw new ArgumentException("A valid central Facility identifier is required.", nameof(centralFacilityId));
            }

            if (facilityEndpoints == null)
            {
                throw new ArgumentNullException(nameof(facilityEndpoints));
            }

            if (links == null)
            {
                throw new ArgumentNullException(nameof(links));
            }

            if (sensorBindings == null)
            {
                throw new ArgumentNullException(nameof(sensorBindings));
            }

            if (geodesicCalculator == null)
            {
                throw new ArgumentNullException(nameof(geodesicCalculator));
            }

            var endpointList = new List<EntityId>(facilityEndpoints);
            if (!endpointList.Contains(centralFacilityId))
            {
                throw new ArgumentException("The central Facility must be registered as a communication endpoint.", nameof(facilityEndpoints));
            }

            var sensorBindingList = new List<SensorTrackingBinding>(sensorBindings);
            var managerByFacility = new SortedDictionary<EntityId, TrackManager>();
            _managers = new List<TrackManager>();
            _trackIdGenerator = new TrackIdGenerator();
            _messageIdGenerator = new CommunicationMessageIdGenerator();
            _capacityBudget = new TrackCapacityBudget(
                config.Tracking.GlobalTrackCapacity,
                config.Tracking.TotalObservationBufferCapacity);

            try
            {
                var facilityIds = new SortedSet<EntityId>();
                foreach (SensorTrackingBinding binding in sensorBindingList)
                {
                    if (binding == null)
                    {
                        throw new ArgumentException("Sensor tracking bindings cannot contain null entries.", nameof(sensorBindings));
                    }

                    facilityIds.Add(binding.FacilityId);
                }

                int executionOrder = 0;
                foreach (EntityId facilityId in facilityIds)
                {
                    var manager = new TrackManager(
                        facilityId,
                        config.Tracking,
                        _trackIdGenerator,
                        _capacityBudget,
                        world.EventBus,
                        world.EventIdGenerator,
                        world.Logger,
                        geodesicCalculator,
                        executionOrder++);
                    _managers.Add(manager);
                    managerByFacility.Add(facilityId, manager);
                }

                var network = new CommunicationNetwork(
                    config.Communication,
                    endpointList,
                    links,
                    world.Random,
                    new TrackReportJsonCodec(),
                    world.EventBus,
                    world.EventIdGenerator,
                    _messageIdGenerator,
                    world.Logger,
                    0);
                Network = network;
                FusionService = new TrackFusionService(
                    centralFacilityId,
                    config.Tracking,
                    config.Communication,
                    network,
                    _trackIdGenerator,
                    _capacityBudget,
                    world.EventBus,
                    world.EventIdGenerator,
                    world.Logger,
                    geodesicCalculator,
                    _managers.Count);
                ObservationRouter = new ObservationRouter(
                    world.EventBus,
                    world.Clock,
                    config.Tracking,
                    sensorBindingList,
                    managerByFacility);
                ReportPublisher = new TrackReportPublisher(
                    _managers,
                    network,
                    config.Communication,
                    _managers.Count + 1);

                foreach (TrackManager manager in _managers)
                {
                    world.Loop.RegisterSystem(manager);
                }

                world.Loop.RegisterSystem(FusionService);
                world.Loop.RegisterSystem(ReportPublisher);
                world.Loop.RegisterSystem(Network);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>Gets local Track managers ordered by Facility identifier.</summary>
        public IReadOnlyList<TrackManager> TrackManagers
        {
            get
            {
                EnsureActive();
                return _managers.AsReadOnly();
            }
        }

        /// <summary>Gets the central estimate-only Track feed.</summary>
        public TrackFusionService FusionService { get; }

        /// <summary>Gets the in-simulation directed communication network.</summary>
        public CommunicationNetwork Network { get; }

        /// <summary>Gets the sensor Observation EventBus router.</summary>
        public ObservationRouter ObservationRouter { get; }

        /// <summary>Gets the deterministic periodic report publisher.</summary>
        public TrackReportPublisher ReportPublisher { get; }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (ObservationRouter != null)
            {
                ObservationRouter.Dispose();
            }

            if (FusionService != null)
            {
                FusionService.Dispose();
            }

            if (Network != null)
            {
                Network.Dispose();
            }

            for (int index = _managers.Count - 1; index >= 0; index--)
            {
                _managers[index].Dispose();
            }

            _managers.Clear();
            if (_capacityBudget != null)
            {
                _capacityBudget.Dispose();
            }

            if (_trackIdGenerator != null)
            {
                _trackIdGenerator.Dispose();
            }

            if (_messageIdGenerator != null)
            {
                _messageIdGenerator.Dispose();
            }

            _disposed = true;
        }

        private void EnsureActive()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TrackingCommunicationRuntime));
            }
        }
    }
}
