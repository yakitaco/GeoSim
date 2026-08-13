using GeoSim.Core;
using GeoSim.Environment.Engagement;

namespace GeoSim.Environment.Command
{
    /// <summary>Exposes queued game Order commands without direct state mutation.</summary>
    public interface ICommandCenterCommands
    {
        /// <summary>Creates a new World-local idempotency identifier.</summary>
        OrderRequestId CreateRequestId();
        /// <summary>Queues one explicit request for deterministic Stage J processing.</summary>
        OrderCommandResult SubmitOrder(OrderRequest request);
        /// <summary>Queues cancellation of one Order for simulation processing.</summary>
        OrderCancellationResult CancelOrder(EngagementOrderId orderId, EngagementResultReason reason);
    }
}
