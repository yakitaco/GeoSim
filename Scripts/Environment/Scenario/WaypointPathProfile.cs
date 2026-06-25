using System;
using GeoSim.Geography;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Compiles a waypoint list into immutable WGS84 geodesic route legs.</summary>
    public sealed class WaypointPathProfile : IMovementProfile
    {
        private readonly Leg[] _legs;
        private readonly long _totalDurationTicks;
        private readonly GeodesicCalculator _geodesicCalculator;

        /// <summary>Compiles a path profile for one entity's initial position.</summary>
        /// <param name="id">Stable profile identifier.</param>
        /// <param name="start">Entity's initial WGS84 coordinate.</param>
        /// <param name="definition">Immutable ordered waypoint definition.</param>
        /// <param name="geodesicCalculator">Approved WGS84 geodesic calculator.</param>
        public WaypointPathProfile(
            MovementProfileId id,
            GeoCoordinate start,
            MovementProfileDefinition definition,
            GeodesicCalculator geodesicCalculator)
        {
            if (!id.IsValid)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }

            if (start == null)
            {
                throw new ArgumentNullException(nameof(start));
            }
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _geodesicCalculator = geodesicCalculator ?? throw new ArgumentNullException(nameof(geodesicCalculator));
            Id = id;
            _legs = new Leg[definition.Waypoints.Count];
            GeoCoordinate legStart = start;
            long total = 0;
            for (int index = 0; index < definition.Waypoints.Count; index++)
            {
                WaypointDefinition waypoint = definition.Waypoints[index];
                if (waypoint == null || waypoint.Position == null)
                {
                    throw new ArgumentException("Waypoint positions are required.", nameof(definition));
                }

                if (waypoint.TravelTicks < 1 || waypoint.HoldTicks < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), "Waypoint durations are invalid.");
                }

                long duration = checked(waypoint.TravelTicks + waypoint.HoldTicks);
                total = checked(total + duration);
                GeodesicInverseResult inverse = _geodesicCalculator.CalculateInverse(legStart, waypoint.Position);
                if (inverse.Status != GeodesicCalculationStatus.CoincidentPoints
                    && (inverse.Status != GeodesicCalculationStatus.Success
                        || !inverse.HasDefinedAzimuth
                        || !IsFinite(inverse.DistanceMeters)
                        || !IsFinite(inverse.InitialAzimuthDegrees)))
                {
                    throw new ArithmeticException("A waypoint leg is outside the supported geodesic domain.");
                }

                _legs[index] = new Leg(
                    legStart,
                    waypoint.Position,
                    inverse.Status == GeodesicCalculationStatus.CoincidentPoints ? 0.0 : inverse.DistanceMeters,
                    inverse.Status == GeodesicCalculationStatus.CoincidentPoints ? 0.0 : inverse.InitialAzimuthDegrees,
                    waypoint.TravelTicks,
                    waypoint.HoldTicks,
                    total - duration);
                legStart = waypoint.Position;
            }

            if (_legs.Length == 0)
            {
                throw new ArgumentException("A waypoint path requires at least one waypoint.", nameof(definition));
            }

            _totalDurationTicks = total;
        }

        /// <inheritdoc />
        public MovementProfileId Id { get; }

        /// <summary>Gets the total route duration in profile ticks.</summary>
        public long TotalDurationTicks { get { return _totalDurationTicks; } }

        /// <inheritdoc />
        public MovementEvaluation Evaluate(double elapsedProfileTicks)
        {
            if (!IsFinite(elapsedProfileTicks) || elapsedProfileTicks < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedProfileTicks));
            }

            if (elapsedProfileTicks >= _totalDurationTicks)
            {
                return new MovementEvaluation(_legs[_legs.Length - 1].End, _legs.Length - 1, _legs.Length, true);
            }

            int reached = 0;
            for (int index = 0; index < _legs.Length; index++)
            {
                Leg leg = _legs[index];
                double travelEnd = leg.StartProfileTick + leg.TravelTicks;
                if (elapsedProfileTicks >= travelEnd)
                {
                    reached++;
                }

                double segmentEnd = travelEnd + leg.HoldTicks;
                if (elapsedProfileTicks < segmentEnd || index == _legs.Length - 1)
                {
                    double elapsedTravel = Math.Max(0.0, Math.Min(leg.TravelTicks, elapsedProfileTicks - leg.StartProfileTick));
                    double fraction = elapsedTravel / leg.TravelTicks;
                    GeoCoordinate position = fraction >= 1.0
                        ? leg.End
                        : EvaluateLeg(leg, fraction);
                    return new MovementEvaluation(position, index, reached, false);
                }
            }

            return new MovementEvaluation(_legs[_legs.Length - 1].End, _legs.Length - 1, _legs.Length, true);
        }

        private GeoCoordinate EvaluateLeg(Leg leg, double fraction)
        {
            if (leg.DistanceMeters == 0.0)
            {
                return new GeoCoordinate(
                    leg.Start.LatitudeDegrees,
                    leg.Start.LongitudeDegrees,
                    Interpolate(leg.Start.EllipsoidalHeightMeters, leg.End.EllipsoidalHeightMeters, fraction));
            }

            double terminalAzimuth;
            return _geodesicCalculator.CalculateDestination(
                leg.Start,
                leg.InitialAzimuthDegrees,
                leg.DistanceMeters * fraction,
                Interpolate(leg.Start.EllipsoidalHeightMeters, leg.End.EllipsoidalHeightMeters, fraction),
                out terminalAzimuth);
        }

        private static double Interpolate(double start, double end, double fraction)
        {
            return start + ((end - start) * fraction);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private sealed class Leg
        {
            public Leg(
                GeoCoordinate start,
                GeoCoordinate end,
                double distanceMeters,
                double initialAzimuthDegrees,
                long travelTicks,
                long holdTicks,
                long startProfileTick)
            {
                Start = start;
                End = end;
                DistanceMeters = distanceMeters;
                InitialAzimuthDegrees = initialAzimuthDegrees;
                TravelTicks = travelTicks;
                HoldTicks = holdTicks;
                StartProfileTick = startProfileTick;
            }

            public GeoCoordinate Start { get; }
            public GeoCoordinate End { get; }
            public double DistanceMeters { get; }
            public double InitialAzimuthDegrees { get; }
            public long TravelTicks { get; }
            public long HoldTicks { get; }
            public long StartProfileTick { get; }
        }
    }
}
