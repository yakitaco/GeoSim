using System;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Geography;

namespace GeoSim.Visualization
{
    /// <summary>Provides the read-only entity fields required to build a view.</summary>
    public sealed class EntityVisualSnapshot
    {
        /// <summary>Initializes a snapshot from presentation-safe entity fields.</summary>
        public EntityVisualSnapshot(
            EntityId id,
            EntityKind kind,
            GeoCoordinate position,
            EntityLifecycleState lifecycleState,
            string displayKey,
            double displayScale,
            double headingDegrees)
        {
            if (!id.IsValid)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }

            if (string.IsNullOrWhiteSpace(displayKey))
            {
                throw new ArgumentException("A display key is required.", nameof(displayKey));
            }

            if (double.IsNaN(displayScale) || double.IsInfinity(displayScale) || displayScale <= 0.0 || displayScale > 0.1)
            {
                throw new ArgumentOutOfRangeException(nameof(displayScale));
            }

            if (double.IsNaN(headingDegrees) || double.IsInfinity(headingDegrees))
            {
                throw new ArgumentOutOfRangeException(nameof(headingDegrees));
            }

            Id = id;
            Kind = kind;
            Position = position ?? throw new ArgumentNullException(nameof(position));
            LifecycleState = lifecycleState;
            DisplayKey = displayKey;
            DisplayScale = displayScale;
            HeadingDegrees = headingDegrees;
        }

        /// <summary>Gets the runtime entity identifier.</summary>
        public EntityId Id { get; }
        /// <summary>Gets the entity category.</summary>
        public EntityKind Kind { get; }
        /// <summary>Gets the authoritative geographic position.</summary>
        public GeoCoordinate Position { get; }
        /// <summary>Gets the domain lifecycle state.</summary>
        public EntityLifecycleState LifecycleState { get; }
        /// <summary>Gets the stable display key.</summary>
        public string DisplayKey { get; }
        /// <summary>Gets the presentation scale in Unity units.</summary>
        public double DisplayScale { get; }
        /// <summary>Gets facility heading clockwise from geodetic north.</summary>
        public double HeadingDegrees { get; }
    }
}
