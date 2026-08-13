using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Environment.Command;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Launcher;
using GeoSim.Environment.Tracking;
using NUnit.Framework;

namespace GeoSim.Tests.EditMode
{
    public sealed class CommandEngagementTests
    {
        [Test]
        public void OrderManagerEnforcesTransitionsAndRejectsBackwardTicks()
        {
            var manager = new OrderManager(2, 4);
            EngagementOrder order = CreateOrder(1, 1);

            Assert.That(manager.TryAdd(order), Is.True);
            Assert.That(manager.TryTransition(order.OrderId, EngagementOrderState.Accepted, 1),
                Is.EqualTo(EngagementDecisionStatus.Accepted));
            Assert.That(manager.TryTransition(order.OrderId, EngagementOrderState.Launched, 2),
                Is.EqualTo(EngagementDecisionStatus.InvalidOrderTransition));
            Assert.That(order.State, Is.EqualTo(EngagementOrderState.Accepted));
            Assert.That(manager.TryTransition(order.OrderId, EngagementOrderState.Reserved, 0),
                Is.EqualTo(EngagementDecisionStatus.InvalidOrderTransition));
            Assert.That(order.UpdatedAtTick, Is.EqualTo(1));
            Assert.That(manager.TryTransition(order.OrderId, EngagementOrderState.Reserved, 2),
                Is.EqualTo(EngagementDecisionStatus.Accepted));
        }

        [Test]
        public void OrderManagerRejectsDuplicateIdentityAndEvictsOnlyTerminalHistory()
        {
            var manager = new OrderManager(1, 1);
            EngagementOrder first = CreateOrder(1, 1);
            EngagementOrder duplicate = CreateOrder(1, 2);

            Assert.That(manager.TryAdd(first), Is.True);
            Assert.That(manager.TryAdd(duplicate), Is.False);
            Assert.That(manager.TryTransition(first.OrderId, EngagementOrderState.Rejected, 1),
                Is.EqualTo(EngagementDecisionStatus.Accepted));
            Assert.That(manager.TryAdd(CreateOrder(2, 3)), Is.True);
            Assert.That(manager.TryGet(first.OrderId, out _), Is.False);
            Assert.That(manager.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void LaunchInventoryMaintainsReservationCommitReleaseAndRefillBounds()
        {
            var inventory = new LaunchInventory(2, 3);
            var first = new EngagementOrderId(1);
            var second = new EngagementOrderId(2);

            Assert.That(inventory.Reserve(first, true).Status, Is.EqualTo(InventoryOperationStatus.Succeeded));
            Assert.That(inventory.Reserve(first, true).Status, Is.EqualTo(InventoryOperationStatus.AlreadyReserved));
            Assert.That(inventory.Available, Is.EqualTo(1));
            Assert.That(inventory.Commit(first, true).Status, Is.EqualTo(InventoryOperationStatus.Succeeded));
            Assert.That(inventory.Commit(first, true).Status, Is.EqualTo(InventoryOperationStatus.AlreadyCommitted));
            Assert.That(inventory.Total, Is.EqualTo(1));
            Assert.That(inventory.Consumed, Is.EqualTo(1));
            Assert.That(inventory.Reserve(second, true).Succeeded, Is.True);
            Assert.That(inventory.Release(second).Succeeded, Is.True);
            Assert.That(inventory.Reserved, Is.Zero);
            Assert.That(inventory.Refill(2).Status, Is.EqualTo(InventoryOperationStatus.Succeeded));
            Assert.That(inventory.Refill(1).Status, Is.EqualTo(InventoryOperationStatus.CapacityExceeded));
            Assert.That(inventory.Total, Is.EqualTo(3));
            Assert.That(inventory.Refill(0).Status, Is.EqualTo(InventoryOperationStatus.InvalidAmount));
        }

        [Test]
        public void EngagementResolverReplaysSameSeedAndEstimateInputs()
        {
            var rules = new GameRuleConfig
            {
                BaseSuccessProbability = 0.4,
                ConfidenceWeight = 0.3,
                ScenarioAdjustment = 0.05
            };
            EngagementOrder order = CreateOrder(1, 1);
            var track = new TrackAssessmentSnapshot(new TrackId(10), 3, TrackStatus.Active, 0.8, false);
            var input = new EngagementResolutionInput(
                order,
                track,
                true,
                LauncherStatus.Ready,
                new EngagementMissionSignal(
                    EngagementMissionSignalKind.Completed,
                    EngagementResultReason.GameRuleSuccess));
            var firstResolver = new EngagementResolver(
                rules,
                4,
                new SeededRandom(8675309UL).GetStream(EngagementResolver.RandomStreamKey));
            var secondResolver = new EngagementResolver(
                rules,
                4,
                new SeededRandom(8675309UL).GetStream(EngagementResolver.RandomStreamKey));

            EngagementResult first = firstResolver.Resolve(input, 20, 2.0);
            EngagementResult second = secondResolver.Resolve(input, 20, 2.0);

            Assert.That(first.Kind, Is.EqualTo(second.Kind));
            Assert.That(first.RandomDraw, Is.EqualTo(second.RandomDraw));
            Assert.That(first.RandomStreamKey, Is.EqualTo(EngagementResolver.RandomStreamKey));
            Assert.That(first.TrackId, Is.EqualTo(track.TrackId));
        }

        private static EngagementOrder CreateOrder(ulong orderId, ulong requestId)
        {
            var request = new OrderRequest(
                new OrderRequestId(requestId),
                OrderIssuerKind.GameRule,
                default(EntityId),
                new TrackId(10),
                new EntityId(20));
            return new EngagementOrder(
                new EngagementOrderId(orderId),
                request,
                1,
                TrackStatus.Active,
                0.8,
                0,
                0.0,
                50);
        }
    }
}
