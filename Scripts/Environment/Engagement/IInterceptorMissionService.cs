using System;
using GeoSim.Domain.Scenario;
using GeoSim.Environment.Command;
using GeoSim.Environment.Launcher;

namespace GeoSim.Environment.Engagement
{
    /// <summary>Creates and removes preauthored presentation missions without target inputs.</summary>
    public interface IInterceptorMissionService : IDisposable
    {
        /// <summary>Raised when a presentation profile reaches a terminal mission state.</summary>
        event Action<InterceptorMissionSignal> MissionSignaled;
        /// <summary>Starts a presentation at the bound Launcher’s own Facility pose.</summary>
        InterceptorMissionStartResult TryStart(
            EngagementOrderId orderId,
            LauncherFacilityPose launchPose,
            MovementProfileId profileId,
            long launchTick);
        /// <summary>Requests cancellation of one active presentation.</summary>
        bool RequestCancellation(EngagementOrderId orderId, EngagementResultReason reason);
        /// <summary>Removes one mission-owned presentation entity and movement cursor.</summary>
        void Cleanup(EngagementOrderId orderId);
    }

    /// <summary>Contains one mission terminal signal without Track or target state.</summary>
    public sealed class InterceptorMissionSignal
    {
        public InterceptorMissionSignal(
            EngagementOrderId orderId,
            GeoSim.Core.EntityId interceptorId,
            EngagementMissionSignal signal)
        {
            if (!orderId.IsValid || !interceptorId.IsValid)
            {
                throw new ArgumentException("Valid mission identifiers are required.");
            }

            OrderId = orderId;
            InterceptorId = interceptorId;
            Signal = signal ?? throw new ArgumentNullException(nameof(signal));
        }

        /// <summary>Gets the owning Order identifier.</summary>
        public EngagementOrderId OrderId { get; }
        /// <summary>Gets the presentation Entity identifier.</summary>
        public GeoSim.Core.EntityId InterceptorId { get; }
        /// <summary>Gets the terminal presentation signal.</summary>
        public EngagementMissionSignal Signal { get; }
    }

    /// <summary>Contains the result of creating one presentation mission.</summary>
    public sealed class InterceptorMissionStartResult
    {
        public InterceptorMissionStartResult(InterceptorMissionStartStatus status, GeoSim.Core.EntityId interceptorId)
        {
            Status = status;
            InterceptorId = interceptorId;
        }

        /// <summary>Gets the mission creation status.</summary>
        public InterceptorMissionStartStatus Status { get; }
        /// <summary>Gets the created presentation Entity identifier when successful.</summary>
        public GeoSim.Core.EntityId InterceptorId { get; }
        /// <summary>Gets whether presentation creation succeeded.</summary>
        public bool Succeeded { get { return Status == InterceptorMissionStartStatus.Succeeded; } }
    }

    /// <summary>Defines typed presentation mission creation outcomes.</summary>
    public enum InterceptorMissionStartStatus
    {
        Succeeded,
        InvalidPose,
        UnknownProfile,
        EntityCreationFailed,
        MovementAttachmentFailed,
        DuplicateOrder,
        InvalidState
    }

    /// <summary>Defines the public lifecycle states of one presentation mission.</summary>
    public enum InterceptorMissionState
    {
        Ready,
        Running,
        Completed,
        Cancelled,
        TimedOut,
        Failed,
        Disposed
    }
}
