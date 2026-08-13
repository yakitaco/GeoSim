using System;
using System.Collections.Generic;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Command
{
    /// <summary>Owns Order identities, allowed transitions, and bounded terminal history.</summary>
    public sealed class OrderManager
    {
        private readonly int _activeCapacity;
        private readonly int _historyCapacity;
        private readonly Dictionary<EngagementOrderId, EngagementOrder> _orders = new Dictionary<EngagementOrderId, EngagementOrder>();
        private readonly List<EngagementOrder> _orderedOrders = new List<EngagementOrder>();

        /// <summary>Initializes the Order manager with validated capacities.</summary>
        public OrderManager(int activeCapacity, int historyCapacity)
        {
            if (activeCapacity < 1 || historyCapacity < activeCapacity)
            {
                throw new ArgumentOutOfRangeException(nameof(activeCapacity));
            }

            _activeCapacity = activeCapacity;
            _historyCapacity = historyCapacity;
        }

        /// <summary>Gets the current Order count.</summary>
        public int Count { get { return _orderedOrders.Count; } }
        /// <summary>Gets the current count of nonterminal Orders.</summary>
        public int ActiveCount
        {
            get
            {
                int count = 0;
                foreach (EngagementOrder order in _orderedOrders)
                {
                    if (!IsTerminal(order.State))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// <summary>Gets whether another nonterminal Order can be retained.</summary>
        public bool CanAcceptOrder
        {
            get
            {
                if (ActiveCount >= _activeCapacity)
                {
                    return false;
                }

                if (_orderedOrders.Count < _historyCapacity)
                {
                    return true;
                }

                foreach (EngagementOrder order in _orderedOrders)
                {
                    if (IsTerminal(order.State))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Attempts to add a newly issued Order.</summary>
        public bool TryAdd(EngagementOrder order)
        {
            if (order == null)
            {
                throw new ArgumentNullException(nameof(order));
            }

            if (!order.OrderId.IsValid || _orders.ContainsKey(order.OrderId) || !CanAcceptOrder || !MakeCapacity())
            {
                return false;
            }

            _orders.Add(order.OrderId, order);
            _orderedOrders.Add(order);
            return true;
        }

        /// <summary>Attempts one legal state transition without changing state on failure.</summary>
        public EngagementDecisionStatus TryTransition(
            EngagementOrderId orderId,
            EngagementOrderState nextState,
            long tickIndex,
            string reasonCode = null)
        {
            EngagementOrder order;
            if (!_orders.TryGetValue(orderId, out order))
            {
                return EngagementDecisionStatus.InvalidOrderTransition;
            }

            if (tickIndex < order.UpdatedAtTick || !IsAllowed(order.State, nextState))
            {
                return EngagementDecisionStatus.InvalidOrderTransition;
            }

            order.Transition(nextState, tickIndex, reasonCode);
            TrimHistory();
            return EngagementDecisionStatus.Accepted;
        }

        /// <summary>Attaches one result to a terminal Order exactly once.</summary>
        public bool TryRecordResult(EngagementOrderId orderId, EngagementResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            EngagementOrder order;
            if (!_orders.TryGetValue(orderId, out order)
                || order.Result != null
                || result.OrderId != orderId
                || !IsTerminal(order.State))
            {
                return false;
            }

            order.SetResult(result);
            return true;
        }

        /// <summary>Attempts to retrieve an Order by its identifier.</summary>
        public bool TryGet(EngagementOrderId orderId, out EngagementOrder order)
        {
            return _orders.TryGetValue(orderId, out order);
        }

        /// <summary>Gets immutable Order views sorted by Order identifier.</summary>
        public IReadOnlyList<EngagementOrderView> GetSnapshot()
        {
            var result = new List<EngagementOrderView>(_orderedOrders.Count);
            foreach (EngagementOrder order in _orderedOrders)
            {
                result.Add(new EngagementOrderView(order));
            }

            result.Sort((left, right) => left.OrderId.CompareTo(right.OrderId));
            return result.AsReadOnly();
        }

        private bool MakeCapacity()
        {
            if (_orderedOrders.Count < _historyCapacity)
            {
                return true;
            }

            for (int index = 0; index < _orderedOrders.Count; index++)
            {
                if (IsTerminal(_orderedOrders[index].State))
                {
                    EngagementOrder removed = _orderedOrders[index];
                    _orderedOrders.RemoveAt(index);
                    _orders.Remove(removed.OrderId);
                    return true;
                }
            }

            return false;
        }

        private void TrimHistory()
        {
            while (_orderedOrders.Count > _historyCapacity)
            {
                int removableIndex = -1;
                for (int index = 0; index < _orderedOrders.Count; index++)
                {
                    if (IsTerminal(_orderedOrders[index].State))
                    {
                        removableIndex = index;
                        break;
                    }
                }

                if (removableIndex < 0)
                {
                    return;
                }

                EngagementOrder removed = _orderedOrders[removableIndex];
                _orderedOrders.RemoveAt(removableIndex);
                _orders.Remove(removed.OrderId);
            }
        }

        private static bool IsAllowed(EngagementOrderState current, EngagementOrderState next)
        {
            switch (current)
            {
                case EngagementOrderState.Submitted:
                    return next == EngagementOrderState.Accepted
                        || next == EngagementOrderState.Rejected
                        || next == EngagementOrderState.Cancelled
                        || next == EngagementOrderState.Expired;
                case EngagementOrderState.Accepted:
                    return next == EngagementOrderState.Reserved
                        || next == EngagementOrderState.Rejected
                        || next == EngagementOrderState.Cancelled
                        || next == EngagementOrderState.Expired;
                case EngagementOrderState.Reserved:
                    return next == EngagementOrderState.Launched
                        || next == EngagementOrderState.Rejected
                        || next == EngagementOrderState.Cancelled
                        || next == EngagementOrderState.Expired;
                case EngagementOrderState.Launched:
                    return next == EngagementOrderState.Resolving;
                case EngagementOrderState.Resolving:
                    return next == EngagementOrderState.Resolved;
                default:
                    return false;
            }
        }

        private static bool IsTerminal(EngagementOrderState state)
        {
            return state == EngagementOrderState.Resolved
                || state == EngagementOrderState.Rejected
                || state == EngagementOrderState.Cancelled
                || state == EngagementOrderState.Expired;
        }
    }
}
