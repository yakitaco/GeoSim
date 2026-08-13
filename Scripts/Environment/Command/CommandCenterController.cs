using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Launcher;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Command
{
    /// <summary>Queues, validates, and records explicit game Orders using immutable estimate views only.</summary>
    public sealed class CommandCenterController : ISimulationTickSystem, ICommandCenterView, ICommandCenterCommands, IDisposable
    {
        private readonly SimulationWorld _world;
        private readonly EntityId _commandCenterId;
        private readonly ITrackFeed _trackFeed;
        private readonly IInterceptorMissionService _missions;
        private readonly CommandConfig _commandConfig;
        private readonly LauncherConfig _launcherConfig;
        private readonly MissionConfig _missionConfig;
        private readonly EngagementDecisionService _decisionService;
        private readonly EngagementResolver _resolver;
        private readonly OrderManager _orderManager;
        private readonly OrderRequestIdGenerator _requestIds = new OrderRequestIdGenerator();
        private readonly EngagementOrderIdGenerator _orderIds = new EngagementOrderIdGenerator();
        private readonly Dictionary<EntityId, LauncherController> _launchers = new Dictionary<EntityId, LauncherController>();
        private readonly Dictionary<EntityId, LauncherStatus> _lastLauncherStatuses = new Dictionary<EntityId, LauncherStatus>();
        private readonly Dictionary<TrackId, TrackCacheEntry> _tracks = new Dictionary<TrackId, TrackCacheEntry>();
        private readonly List<OrderRequest> _requestQueue = new List<OrderRequest>();
        private readonly Dictionary<OrderRequestId, RequestDedupEntry> _requestDedup = new Dictionary<OrderRequestId, RequestDedupEntry>();
        private readonly List<CancellationRequest> _cancellationQueue = new List<CancellationRequest>();
        private readonly List<PendingResolution> _pendingResolutions = new List<PendingResolution>();
        private readonly Dictionary<EngagementOrderId, LaunchRecord> _launchRecords = new Dictionary<EngagementOrderId, LaunchRecord>();
        private readonly List<ScheduledRefill> _scheduledRefills = new List<ScheduledRefill>();
        private readonly List<EngagementResult> _results = new List<EngagementResult>();
        private readonly int _resultHistoryCapacity;
        private long _nextRefillSequence;
        private bool _disposed;

        /// <summary>Initializes the Command Center with its own Facility and configured game services.</summary>
        public CommandCenterController(
            SimulationWorld world,
            CommandCenterFacility commandCenter,
            ITrackFeed trackFeed,
            IEnumerable<LauncherController> launchers,
            IInterceptorMissionService missions,
            CommandConfig commandConfig,
            LauncherConfig launcherConfig,
            MissionConfig missionConfig,
            EngagementResolver resolver,
            int resultHistoryCapacity)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            if (commandCenter == null)
            {
                throw new ArgumentNullException(nameof(commandCenter));
            }

            if (commandCenter.LifecycleState != EntityLifecycleState.Active)
            {
                throw new ArgumentException("The bound Command Center must be active.", nameof(commandCenter));
            }

            _commandCenterId = commandCenter.Id;
            _trackFeed = trackFeed ?? throw new ArgumentNullException(nameof(trackFeed));
            _missions = missions ?? throw new ArgumentNullException(nameof(missions));
            _commandConfig = (commandConfig ?? throw new ArgumentNullException(nameof(commandConfig))).Copy();
            _launcherConfig = (launcherConfig ?? throw new ArgumentNullException(nameof(launcherConfig))).Copy();
            _missionConfig = (missionConfig ?? throw new ArgumentNullException(nameof(missionConfig))).Copy();
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
            if (resultHistoryCapacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(resultHistoryCapacity));
            }

            _resultHistoryCapacity = resultHistoryCapacity;
            _decisionService = new EngagementDecisionService(_commandConfig);
            _orderManager = new OrderManager(
                _commandConfig.ActiveOrderCapacity,
                _commandConfig.OrderHistoryCapacity);
            if (launchers == null)
            {
                throw new ArgumentNullException(nameof(launchers));
            }

            foreach (LauncherController launcher in launchers)
            {
                if (launcher == null || _launchers.ContainsKey(launcher.LauncherId))
                {
                    throw new ArgumentException("Launcher bindings must be non-null and unique.", nameof(launchers));
                }

                _launchers.Add(launcher.LauncherId, launcher);
            }

            _trackFeed.TrackUpdated += OnTrackUpdated;
            _missions.MissionSignaled += OnMissionSignaled;
            ResolutionSystem = new EngagementResolutionTickSystem(this);
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.CommandRules; } }
        /// <inheritdoc />
        public int ExecutionOrder { get { return 0; } }

        /// <summary>Gets the Stage K result processing system paired with this controller.</summary>
        public ISimulationTickSystem ResolutionSystem { get; }

        /// <inheritdoc />
        public OrderRequestId CreateRequestId()
        {
            EnsureNotDisposed();
            return _requestIds.NextId();
        }

        /// <inheritdoc />
        public OrderCommandResult SubmitOrder(OrderRequest request)
        {
            if (_disposed)
            {
                return new OrderCommandResult(OrderSubmissionStatus.Disposed, default(EngagementOrderId));
            }

            if (request == null || !IsValidRequest(request))
            {
                return new OrderCommandResult(OrderSubmissionStatus.InvalidRequest, default(EngagementOrderId));
            }

            PruneRequestDedup();
            RequestDedupEntry existing;
            if (_requestDedup.TryGetValue(request.RequestId, out existing))
            {
                return new OrderCommandResult(OrderSubmissionStatus.DuplicateRequest, existing.OrderId);
            }

            if (_requestQueue.Count >= _commandConfig.RequestQueueCapacity
                || _requestDedup.Count >= _commandConfig.RequestDedupCapacity)
            {
                return new OrderCommandResult(OrderSubmissionStatus.QueueFull, default(EngagementOrderId));
            }

            OrderRequest stamped = request.WithSubmissionTime(
                _world.Clock.TickIndex,
                _world.Clock.SimulationTimeSeconds);
            _requestQueue.Add(stamped);
            _requestDedup.Add(request.RequestId, new RequestDedupEntry(stamped.RequestTickIndex));
            return new OrderCommandResult(OrderSubmissionStatus.AcceptedPending, default(EngagementOrderId));
        }

        /// <inheritdoc />
        public OrderCancellationResult CancelOrder(EngagementOrderId orderId, EngagementResultReason reason)
        {
            if (_disposed)
            {
                return new OrderCancellationResult(OrderCancellationStatus.Disposed);
            }

            if (!orderId.IsValid || !_orderManager.TryGet(orderId, out EngagementOrder order))
            {
                return new OrderCancellationResult(OrderCancellationStatus.UnknownOrder);
            }

            if (reason != EngagementResultReason.PlayerCancelled
                && reason != EngagementResultReason.ScenarioCancelled)
            {
                return new OrderCancellationResult(OrderCancellationStatus.InvalidReason);
            }

            if (IsTerminal(order.State))
            {
                return new OrderCancellationResult(OrderCancellationStatus.UnknownOrder);
            }

            _cancellationQueue.Add(new CancellationRequest(orderId, reason));
            return new OrderCancellationResult(OrderCancellationStatus.Queued);
        }

        /// <inheritdoc />
        public CommandCenterSnapshot GetSnapshot()
        {
            EnsureNotDisposed();
            RefreshTrackCache();

            var tracks = new List<TrackCommandSnapshot>();
            foreach (TrackCacheEntry track in _tracks.Values)
            {
                tracks.Add(new TrackCommandSnapshot(track.View, track.Version));
            }

            tracks.Sort((left, right) => left.View.TrackId.CompareTo(right.View.TrackId));
            var launchers = new List<LauncherSummary>();
            foreach (LauncherController launcher in _launchers.Values)
            {
                launchers.Add(launcher.GetSummary());
            }

            launchers.Sort((left, right) => left.LauncherId.CompareTo(right.LauncherId));
            return new CommandCenterSnapshot(
                tracks,
                _orderManager.GetSnapshot(),
                launchers,
                new List<EngagementResult>(_results));
        }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            EnsureNotDisposed();
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            RefreshTrackCache();
            ApplyDueRefills(context);
            ProcessCancellations(context);
            ProcessReservedOrders(context);
            ProcessRequests(context);
            PublishLauncherChanges(context);
        }

        /// <summary>Releases event subscriptions, Launcher bindings, and mission-owned entities.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _trackFeed.TrackUpdated -= OnTrackUpdated;
            _missions.MissionSignaled -= OnMissionSignaled;
            foreach (LauncherController launcher in _launchers.Values)
            {
                launcher.Dispose();
            }

            _missions.Dispose();
            _requestQueue.Clear();
            _cancellationQueue.Clear();
            _pendingResolutions.Clear();
            _tracks.Clear();
            _disposed = true;
        }

        internal void ProcessEngagementStage(SimulationTickContext context)
        {
            EnsureNotDisposed();
            _pendingResolutions.Sort((left, right) => left.OrderId.CompareTo(right.OrderId));
            for (int index = 0; index < _pendingResolutions.Count; index++)
            {
                PendingResolution pending = _pendingResolutions[index];
                EngagementOrder order;
                if (!_orderManager.TryGet(pending.OrderId, out order)
                    || order.Result != null)
                {
                    continue;
                }

                if (order.State == EngagementOrderState.Launched)
                {
                    Transition(order, EngagementOrderState.Resolving, context, null);
                }

                TrackAssessmentSnapshot track = GetTrackAssessment(order.TrackId);
                LauncherStatus statusAtLaunch = pending.LaunchRecord == null
                    ? LauncherStatus.Unavailable
                    : pending.LaunchRecord.StatusAtLaunch;
                EngagementResult result;
                try
                {
                    result = _resolver.Resolve(
                        new EngagementResolutionInput(
                            order,
                            track,
                            pending.LaunchRecord != null,
                            statusAtLaunch,
                            pending.Signal),
                        context.TickIndex,
                        context.SimulationTimeSeconds);
                }
                catch (Exception exception)
                {
                    _world.Logger.Log(
                        SimulationLogLevel.Error,
                        SimulationLogCategory.CoreError,
                        nameof(CommandCenterController),
                        "P6.Engagement.ResolverFailed",
                        "The game outcome resolver failed for Order " + order.OrderId + ".",
                        _commandCenterId,
                        exception: exception);
                    result = new EngagementResult(
                        order.OrderId,
                        order.TrackId,
                        order.LauncherId,
                        EngagementResultKind.Indeterminate,
                        EngagementResultReason.ResolverInputInvalid,
                        context.TickIndex,
                        context.SimulationTimeSeconds,
                        ConfigMigration.CurrentSchemaVersion,
                        EngagementResolver.RandomStreamKey,
                        null);
                }

                if (order.State == EngagementOrderState.Resolving)
                {
                    Transition(order, EngagementOrderState.Resolved, context, result.Reason.ToString());
                }

                if (!_orderManager.TryRecordResult(order.OrderId, result))
                {
                    continue;
                }

                _results.Add(result);
                while (_results.Count > _resultHistoryCapacity)
                {
                    _results.RemoveAt(0);
                }

                _world.EventBus.Publish(new EngagementResultRecordedEvent(
                    _world.EventIdGenerator.NextId(),
                    context.TickIndex,
                    context.SimulationTimeSeconds,
                    _commandCenterId,
                    result));
                PublishOrder(order, context);
                _missions.Cleanup(order.OrderId);
                _launchRecords.Remove(order.OrderId);
            }

            _pendingResolutions.Clear();
        }

        private void ProcessRequests(SimulationTickContext context)
        {
            _requestQueue.Sort(CompareRequests);
            var deferred = new List<OrderRequest>();
            for (int index = 0; index < _requestQueue.Count; index++)
            {
                OrderRequest request = _requestQueue[index];
                if (!_orderManager.CanAcceptOrder)
                {
                    deferred.Add(request);
                    continue;
                }

                ProcessRequest(request, context);
            }

            _requestQueue.Clear();
            _requestQueue.AddRange(deferred);
        }

        private void ProcessRequest(OrderRequest request, SimulationTickContext context)
        {
            TrackCacheEntry trackEntry;
            bool hasTrack = TryGetCurrentTrack(request.TargetTrackId, out trackEntry);
            LauncherController launcher;
            bool hasLauncher = _launchers.TryGetValue(request.LauncherId, out launcher);
            LauncherSummary launcherSummary = hasLauncher ? launcher.GetSummary() : null;
            TrackAssessmentSnapshot assessment = hasTrack
                ? new TrackAssessmentSnapshot(
                    request.TargetTrackId,
                    trackEntry.Version,
                    trackEntry.View.Status,
                    trackEntry.View.Confidence,
                    trackEntry.View.IsStale)
                : null;
            EngagementDecisionStatus decision = _decisionService.Evaluate(
                assessment,
                request.ExpectedTrackVersion,
                hasTrack ? trackEntry.Version : 0,
                launcherSummary);

            EngagementOrderId orderId = _orderIds.NextId();
            var order = new EngagementOrder(
                orderId,
                request,
                hasTrack ? trackEntry.Version : 0,
                hasTrack ? trackEntry.View.Status : TrackStatus.Tentative,
                hasTrack ? trackEntry.View.Confidence : 0.0,
                request.RequestTickIndex,
                request.RequestTimeSeconds,
                AddTicks(request.RequestTickIndex, _commandConfig.OrderTimeoutTicks));
            if (!_orderManager.TryAdd(order))
            {
                return;
            }

            RequestDedupEntry dedup;
            if (_requestDedup.TryGetValue(request.RequestId, out dedup))
            {
                dedup.OrderId = orderId;
            }

            PublishOrder(order, context);
            if (decision != EngagementDecisionStatus.Accepted)
            {
                Transition(order, EngagementOrderState.Rejected, context, decision.ToString());
                LogOrderRejected(order, decision);
                return;
            }

            Transition(order, EngagementOrderState.Accepted, context, null);
            InventoryOperationResult reservation = launcher.Inventory.Reserve(orderId, launcher.Status == LauncherStatus.Ready);
            if (!reservation.Succeeded)
            {
                Transition(order, EngagementOrderState.Rejected, context, reservation.Status.ToString());
                PublishInventory(launcher, context);
                return;
            }

            Transition(order, EngagementOrderState.Reserved, context, null);
            PublishInventory(launcher, context);
        }

        private void ProcessReservedOrders(SimulationTickContext context)
        {
            IReadOnlyList<EngagementOrderView> snapshot = _orderManager.GetSnapshot();
            for (int index = 0; index < snapshot.Count; index++)
            {
                EngagementOrderView view = snapshot[index];
                if (view.State != EngagementOrderState.Reserved)
                {
                    continue;
                }

                EngagementOrder order;
                if (!_orderManager.TryGet(view.OrderId, out order))
                {
                    continue;
                }

                LauncherController launcher;
                if (!_launchers.TryGetValue(order.LauncherId, out launcher))
                {
                    ReleaseReservation(order, null, context);
                    Transition(order, EngagementOrderState.Rejected, context, EngagementDecisionStatus.LauncherUnavailable.ToString());
                    continue;
                }

                if (context.TickIndex >= order.ExpiresAtTick)
                {
                    ReleaseReservation(order, launcher, context);
                    Transition(order, EngagementOrderState.Expired, context, EngagementResultReason.OrderTimeout.ToString());
                    QueuePrelaunchResult(order, EngagementMissionSignalKind.TimedOut, EngagementResultReason.OrderTimeout);
                    continue;
                }

                TrackCacheEntry trackEntry;
                if (!TryGetCurrentTrack(order.TrackId, out trackEntry))
                {
                    ReleaseReservation(order, launcher, context);
                    Transition(order, EngagementOrderState.Cancelled, context, EngagementResultReason.TrackUnavailable.ToString());
                    QueuePrelaunchResult(order, EngagementMissionSignalKind.Cancelled, EngagementResultReason.TrackUnavailable);
                    continue;
                }

                var assessment = new TrackAssessmentSnapshot(
                    order.TrackId,
                    trackEntry.Version,
                    trackEntry.View.Status,
                    trackEntry.View.Confidence,
                    trackEntry.View.IsStale);
                if (trackEntry.View.IsStale && _missionConfig.CancelIfTrackStalesBeforeLaunch)
                {
                    ReleaseReservation(order, launcher, context);
                    Transition(order, EngagementOrderState.Cancelled, context, EngagementResultReason.TrackUnavailable.ToString());
                    QueuePrelaunchResult(order, EngagementMissionSignalKind.Cancelled, EngagementResultReason.TrackUnavailable);
                    continue;
                }

                EngagementDecisionStatus decision = _decisionService.Evaluate(
                    assessment,
                    _commandConfig.RequireCurrentTrackVersion ? order.TrackVersionAtIssue : (long?)null,
                    trackEntry.Version,
                    launcher.GetSummary());
                if (decision != EngagementDecisionStatus.Accepted)
                {
                    ReleaseReservation(order, launcher, context);
                    Transition(order, EngagementOrderState.Rejected, context, decision.ToString());
                    LogOrderRejected(order, decision);
                    continue;
                }

                LauncherFacilityPose pose;
                if (!launcher.TryGetLaunchPose(out pose))
                {
                    ReleaseReservation(order, launcher, context);
                    Transition(order, EngagementOrderState.Rejected, context, EngagementDecisionStatus.LauncherUnavailable.ToString());
                    continue;
                }

                InterceptorMissionStartResult mission = _missions.TryStart(
                    order.OrderId,
                    pose,
                    launcher.ProfileId,
                    context.TickIndex);
                if (mission == null || !mission.Succeeded)
                {
                    ReleaseReservation(order, launcher, context);
                    Transition(order, EngagementOrderState.Rejected, context,
                        mission == null ? InterceptorMissionStartStatus.InvalidState.ToString() : mission.Status.ToString());
                    continue;
                }

                InventoryOperationResult committed = launcher.Inventory.Commit(order.OrderId, launcher.Status == LauncherStatus.Ready);
                if (!committed.Succeeded)
                {
                    _missions.Cleanup(order.OrderId);
                    ReleaseReservation(order, launcher, context);
                    Transition(order, EngagementOrderState.Rejected, context, committed.Status.ToString());
                    PublishInventory(launcher, context);
                    continue;
                }

                _launchRecords.Add(order.OrderId, new LaunchRecord(LauncherStatus.Ready));
                Transition(order, EngagementOrderState.Launched, context, null);
                if (_launcherConfig.AutoRefillEnabled)
                {
                    ScheduleRefill(
                        AddTicks(context.TickIndex, _launcherConfig.RefillDelayTicks),
                        launcher.LauncherId);
                }

                PublishInventory(launcher, context);
            }
        }

        private void ProcessCancellations(SimulationTickContext context)
        {
            _cancellationQueue.Sort((left, right) => left.OrderId.CompareTo(right.OrderId));
            for (int index = 0; index < _cancellationQueue.Count; index++)
            {
                CancellationRequest cancellation = _cancellationQueue[index];
                EngagementOrder order;
                if (!_orderManager.TryGet(cancellation.OrderId, out order) || IsTerminal(order.State))
                {
                    continue;
                }

                if (order.State == EngagementOrderState.Launched)
                {
                    _missions.RequestCancellation(order.OrderId, cancellation.Reason);
                    continue;
                }

                LauncherController launcher;
                _launchers.TryGetValue(order.LauncherId, out launcher);
                if (order.State == EngagementOrderState.Reserved)
                {
                    ReleaseReservation(order, launcher, context);
                }

                Transition(order, EngagementOrderState.Cancelled, context, cancellation.Reason.ToString());
                QueuePrelaunchResult(order, EngagementMissionSignalKind.Cancelled, cancellation.Reason);
            }

            _cancellationQueue.Clear();
        }

        private void ApplyDueRefills(SimulationTickContext context)
        {
            _scheduledRefills.Sort((left, right) =>
            {
                int due = left.DueTick.CompareTo(right.DueTick);
                if (due != 0) return due;
                int launcher = left.LauncherId.CompareTo(right.LauncherId);
                return launcher != 0 ? launcher : left.Sequence.CompareTo(right.Sequence);
            });

            int dueCount = 0;
            while (dueCount < _scheduledRefills.Count && _scheduledRefills[dueCount].DueTick <= context.TickIndex)
            {
                ScheduledRefill refill = _scheduledRefills[dueCount++];
                LauncherController launcher;
                if (!_launchers.TryGetValue(refill.LauncherId, out launcher))
                {
                    continue;
                }

                InventoryOperationResult result = launcher.Inventory.Refill(_launcherConfig.RefillAmount);
                if (!result.Succeeded)
                {
                    _world.Logger.Log(
                        SimulationLogLevel.Warning,
                        SimulationLogCategory.ConfigurationError,
                        nameof(CommandCenterController),
                        "P6.Launcher.RefillRejected",
                        "A scheduled game inventory refill was rejected for Launcher " + launcher.LauncherId + ".");
                    continue;
                }

                PublishInventory(launcher, context);
            }

            if (dueCount > 0)
            {
                _scheduledRefills.RemoveRange(0, dueCount);
            }
        }

        private void PublishLauncherChanges(SimulationTickContext context)
        {
            foreach (LauncherController launcher in _launchers.Values)
            {
                LauncherSummary summary = launcher.GetSummary();
                LauncherStatus previous;
                if (_lastLauncherStatuses.TryGetValue(launcher.LauncherId, out previous)
                    && previous == summary.Status)
                {
                    continue;
                }

                _lastLauncherStatuses[launcher.LauncherId] = summary.Status;
                _world.EventBus.Publish(new LauncherStatusChangedEvent(
                    _world.EventIdGenerator.NextId(),
                    context.TickIndex,
                    context.SimulationTimeSeconds,
                    summary));
            }
        }

        private void PublishInventory(LauncherController launcher, SimulationTickContext context)
        {
            _world.EventBus.Publish(new LaunchInventoryChangedEvent(
                _world.EventIdGenerator.NextId(),
                context.TickIndex,
                context.SimulationTimeSeconds,
                launcher.GetSummary()));
        }

        private void ReleaseReservation(EngagementOrder order, LauncherController launcher, SimulationTickContext context)
        {
            if (launcher == null)
            {
                return;
            }

            InventoryOperationResult released = launcher.Inventory.Release(order.OrderId);
            if (released.Succeeded)
            {
                PublishInventory(launcher, context);
            }
        }

        private void QueuePrelaunchResult(
            EngagementOrder order,
            EngagementMissionSignalKind kind,
            EngagementResultReason reason)
        {
            _pendingResolutions.Add(new PendingResolution(
                order.OrderId,
                new EngagementMissionSignal(kind, reason),
                null));
        }

        private void OnTrackUpdated(TrackUpdatedEvent update)
        {
            if (_disposed || update == null)
            {
                return;
            }

            TrackLookupResult lookup = _trackFeed.TryGet(update.Snapshot.TrackId);
            if (lookup.View == null)
            {
                _tracks.Remove(update.Snapshot.TrackId);
                return;
            }

            _tracks[update.Snapshot.TrackId] = new TrackCacheEntry(
                lookup.View,
                update.Snapshot.Version);
        }

        private void OnMissionSignaled(InterceptorMissionSignal missionSignal)
        {
            if (_disposed || missionSignal == null)
            {
                return;
            }

            LaunchRecord launchRecord;
            _launchRecords.TryGetValue(missionSignal.OrderId, out launchRecord);
            if (_pendingResolutions.Exists(item => item.OrderId == missionSignal.OrderId))
            {
                return;
            }

            _pendingResolutions.Add(new PendingResolution(
                missionSignal.OrderId,
                missionSignal.Signal,
                launchRecord));
        }

        private void RefreshTrackCache()
        {
            var trackIds = new List<TrackId>(_tracks.Keys);
            foreach (TrackId trackId in trackIds)
            {
                TrackLookupResult lookup = _trackFeed.TryGet(trackId);
                if (lookup.View == null)
                {
                    _tracks.Remove(trackId);
                    continue;
                }

                TrackCacheEntry existing = _tracks[trackId];
                _tracks[trackId] = new TrackCacheEntry(lookup.View, existing.Version);
            }
        }

        private bool TryGetCurrentTrack(TrackId trackId, out TrackCacheEntry entry)
        {
            TrackLookupResult lookup = _trackFeed.TryGet(trackId);
            if (lookup.View == null || !_tracks.TryGetValue(trackId, out TrackCacheEntry cached))
            {
                entry = null;
                return false;
            }

            entry = new TrackCacheEntry(lookup.View, cached.Version);
            _tracks[trackId] = entry;
            return lookup.Status != TrackLookupStatus.NotFound;
        }

        private TrackAssessmentSnapshot GetTrackAssessment(TrackId trackId)
        {
            TrackCacheEntry entry;
            if (!TryGetCurrentTrack(trackId, out entry))
            {
                return null;
            }

            return new TrackAssessmentSnapshot(
                trackId,
                entry.Version,
                entry.View.Status,
                entry.View.Confidence,
                entry.View.IsStale);
        }

        private void Transition(
            EngagementOrder order,
            EngagementOrderState state,
            SimulationTickContext context,
            string reason)
        {
            EngagementDecisionStatus result = _orderManager.TryTransition(order.OrderId, state, context.TickIndex, reason);
            if (result != EngagementDecisionStatus.Accepted)
            {
                _world.Logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.CoreError,
                    nameof(CommandCenterController),
                    "P6.Command.InvalidTransition",
                    "The Order transition was rejected for " + order.OrderId + ".");
                return;
            }

            PublishOrder(order, context);
        }

        private void PublishOrder(EngagementOrder order, SimulationTickContext context)
        {
            _world.EventBus.Publish(new OrderChangedEvent(
                _world.EventIdGenerator.NextId(),
                context.TickIndex,
                context.SimulationTimeSeconds,
                _commandCenterId,
                new EngagementOrderView(order)));
        }

        private void LogOrderRejected(EngagementOrder order, EngagementDecisionStatus decision)
        {
            _world.Logger.Log(
                SimulationLogLevel.Warning,
                SimulationLogCategory.CoreError,
                nameof(CommandCenterController),
                "P6.Command.OrderRejected",
                "Order " + order.OrderId + " was rejected: " + decision + ".",
                _commandCenterId);
        }

        private bool IsValidRequest(OrderRequest request)
        {
            return request.RequestId.IsValid
                && Enum.IsDefined(typeof(OrderIssuerKind), request.IssuerKind)
                && request.TargetTrackId.IsValid
                && request.LauncherId.IsValid
                && (request.IssuerKind != OrderIssuerKind.Player || request.IssuerFacilityId == _commandCenterId)
                && (!request.ExpectedTrackVersion.HasValue || request.ExpectedTrackVersion.Value >= 1);
        }

        private void PruneRequestDedup()
        {
            long currentTick = _world.Clock.TickIndex;
            var expired = new List<OrderRequestId>();
            foreach (KeyValuePair<OrderRequestId, RequestDedupEntry> entry in _requestDedup)
            {
                if (currentTick >= entry.Value.RequestTick
                    && currentTick - entry.Value.RequestTick >= _commandConfig.RequestDedupRetentionTicks)
                {
                    expired.Add(entry.Key);
                }
            }

            foreach (OrderRequestId requestId in expired)
            {
                _requestDedup.Remove(requestId);
            }
        }

        private void ScheduleRefill(long dueTick, EntityId launcherId)
        {
            if (_nextRefillSequence == long.MaxValue)
            {
                throw new OverflowException("Scheduled refill sequence is exhausted.");
            }

            _scheduledRefills.Add(new ScheduledRefill(dueTick, launcherId, ++_nextRefillSequence));
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(CommandCenterController));
            }
        }

        private static int CompareRequests(OrderRequest left, OrderRequest right)
        {
            int tick = left.RequestTickIndex.CompareTo(right.RequestTickIndex);
            if (tick != 0) return tick;
            int issuer = left.IssuerKind.CompareTo(right.IssuerKind);
            if (issuer != 0) return issuer;
            int facility = left.IssuerFacilityId.CompareTo(right.IssuerFacilityId);
            if (facility != 0) return facility;
            return left.RequestId.CompareTo(right.RequestId);
        }

        private static long AddTicks(long tick, int amount)
        {
            return tick > long.MaxValue - amount ? long.MaxValue : tick + amount;
        }

        private static bool IsTerminal(EngagementOrderState state)
        {
            return state == EngagementOrderState.Resolved
                || state == EngagementOrderState.Rejected
                || state == EngagementOrderState.Cancelled
                || state == EngagementOrderState.Expired;
        }

        private sealed class TrackCacheEntry
        {
            public TrackCacheEntry(CommandTrackView view, long version)
            {
                View = view;
                Version = version;
            }

            public CommandTrackView View { get; }
            public long Version { get; }
        }

        private sealed class RequestDedupEntry
        {
            public RequestDedupEntry(long requestTick)
            {
                RequestTick = requestTick;
            }

            public long RequestTick { get; }
            public EngagementOrderId OrderId { get; set; }
        }

        private sealed class CancellationRequest
        {
            public CancellationRequest(EngagementOrderId orderId, EngagementResultReason reason)
            {
                OrderId = orderId;
                Reason = reason;
            }

            public EngagementOrderId OrderId { get; }
            public EngagementResultReason Reason { get; }
        }

        private sealed class PendingResolution
        {
            public PendingResolution(EngagementOrderId orderId, EngagementMissionSignal signal, LaunchRecord launchRecord)
            {
                OrderId = orderId;
                Signal = signal;
                LaunchRecord = launchRecord;
            }

            public EngagementOrderId OrderId { get; }
            public EngagementMissionSignal Signal { get; }
            public LaunchRecord LaunchRecord { get; }
        }

        private sealed class LaunchRecord
        {
            public LaunchRecord(LauncherStatus statusAtLaunch)
            {
                StatusAtLaunch = statusAtLaunch;
            }

            public LauncherStatus StatusAtLaunch { get; }
        }

        private sealed class ScheduledRefill
        {
            public ScheduledRefill(long dueTick, EntityId launcherId, long sequence)
            {
                DueTick = dueTick;
                LauncherId = launcherId;
                Sequence = sequence;
            }

            public long DueTick { get; }
            public EntityId LauncherId { get; }
            public long Sequence { get; }
        }

        private sealed class EngagementResolutionTickSystem : ISimulationTickSystem
        {
            private readonly CommandCenterController _owner;

            public EngagementResolutionTickSystem(CommandCenterController owner)
            {
                _owner = owner;
            }

            public SimulationStage Stage { get { return SimulationStage.Engagement; } }
            public int ExecutionOrder { get { return 0; } }

            public void Tick(SimulationTickContext context)
            {
                _owner.ProcessEngagementStage(context);
            }
        }
    }
}
