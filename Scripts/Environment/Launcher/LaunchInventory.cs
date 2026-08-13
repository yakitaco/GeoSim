using System;
using System.Collections.Generic;
using GeoSim.Environment.Command;

namespace GeoSim.Environment.Launcher
{
    /// <summary>Tracks bounded fictional game units for one Launcher.</summary>
    public sealed class LaunchInventory
    {
        private readonly int _maximum;
        private readonly HashSet<EngagementOrderId> _reservations = new HashSet<EngagementOrderId>();
        private readonly HashSet<EngagementOrderId> _committedOrders = new HashSet<EngagementOrderId>();

        /// <summary>Initializes an inventory with validated nonnegative bounds.</summary>
        public LaunchInventory(int initialTotal, int maximum)
        {
            if (initialTotal < 0 || maximum < initialTotal)
            {
                throw new ArgumentOutOfRangeException(nameof(initialTotal));
            }

            Total = initialTotal;
            _maximum = maximum;
        }

        /// <summary>Gets the current total of unconsumed game units.</summary>
        public int Total { get; private set; }
        /// <summary>Gets the count reserved by accepted Orders.</summary>
        public int Reserved { get { return _reservations.Count; } }
        /// <summary>Gets the currently available count.</summary>
        public int Available { get { return Total - Reserved; } }
        /// <summary>Gets the number of committed game units.</summary>
        public int Consumed { get; private set; }
        /// <summary>Gets the configured maximum total.</summary>
        public int Maximum { get { return _maximum; } }

        /// <summary>Reserves one unit for an Order without consuming it.</summary>
        public InventoryOperationResult Reserve(EngagementOrderId orderId, bool launcherReady)
        {
            EnsureValidOrderId(orderId);
            if (_committedOrders.Contains(orderId))
            {
                return Result(InventoryOperationStatus.AlreadyCommitted);
            }

            if (_reservations.Contains(orderId))
            {
                return Result(InventoryOperationStatus.AlreadyReserved);
            }

            if (!launcherReady)
            {
                return Result(InventoryOperationStatus.LauncherUnavailable);
            }

            if (Available < 1)
            {
                return Result(InventoryOperationStatus.Empty);
            }

            _reservations.Add(orderId);
            return Result(InventoryOperationStatus.Succeeded);
        }

        /// <summary>Commits a previously reserved unit exactly once.</summary>
        public InventoryOperationResult Commit(EngagementOrderId orderId, bool launcherReady)
        {
            EnsureValidOrderId(orderId);
            if (_committedOrders.Contains(orderId))
            {
                return Result(InventoryOperationStatus.AlreadyCommitted);
            }

            if (!_reservations.Contains(orderId))
            {
                return Result(InventoryOperationStatus.ReservationNotFound);
            }

            if (!launcherReady)
            {
                return Result(InventoryOperationStatus.LauncherUnavailable);
            }

            _reservations.Remove(orderId);
            Total--;
            Consumed++;
            _committedOrders.Add(orderId);
            return Result(InventoryOperationStatus.Succeeded);
        }

        /// <summary>Releases one uncommitted reservation without changing total inventory.</summary>
        public InventoryOperationResult Release(EngagementOrderId orderId)
        {
            EnsureValidOrderId(orderId);
            if (_committedOrders.Contains(orderId))
            {
                return Result(InventoryOperationStatus.AlreadyCommitted);
            }

            return _reservations.Remove(orderId)
                ? Result(InventoryOperationStatus.Succeeded)
                : Result(InventoryOperationStatus.ReservationNotFound);
        }

        /// <summary>Adds a complete refill when it fits within the configured maximum.</summary>
        public InventoryOperationResult Refill(int amount)
        {
            if (amount < 1)
            {
                return Result(InventoryOperationStatus.InvalidAmount);
            }

            if (amount > _maximum - Total)
            {
                return Result(InventoryOperationStatus.CapacityExceeded);
            }

            Total += amount;
            return Result(InventoryOperationStatus.Succeeded);
        }

        private static void EnsureValidOrderId(EngagementOrderId orderId)
        {
            if (!orderId.IsValid)
            {
                throw new ArgumentException("A valid Order identifier is required.", nameof(orderId));
            }
        }

        private static InventoryOperationResult Result(InventoryOperationStatus status)
        {
            return new InventoryOperationResult(status);
        }
    }

    /// <summary>Describes the result of one inventory operation.</summary>
    public sealed class InventoryOperationResult
    {
        internal InventoryOperationResult(InventoryOperationStatus status)
        {
            Status = status;
        }

        /// <summary>Gets the operation outcome.</summary>
        public InventoryOperationStatus Status { get; }
        /// <summary>Gets whether the requested operation succeeded.</summary>
        public bool Succeeded { get { return Status == InventoryOperationStatus.Succeeded; } }
    }

    /// <summary>Defines typed inventory outcomes.</summary>
    public enum InventoryOperationStatus
    {
        Succeeded,
        AlreadyReserved,
        AlreadyCommitted,
        ReservationNotFound,
        LauncherUnavailable,
        Empty,
        InvalidAmount,
        CapacityExceeded
    }
}
