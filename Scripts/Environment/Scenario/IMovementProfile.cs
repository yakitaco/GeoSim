namespace GeoSim.Domain.Scenario
{
    /// <summary>Evaluates an immutable game waypoint path by profile-relative tick.</summary>
    public interface IMovementProfile
    {
        /// <summary>Gets the reusable movement profile identifier.</summary>
        MovementProfileId Id { get; }

        /// <summary>Evaluates a finite non-negative elapsed profile tick value.</summary>
        MovementEvaluation Evaluate(double elapsedProfileTicks);
    }
}
