using UnityEngine;

namespace GeoSim.UnityAdapters.Rendering
{
    /// <summary>Classifies an eligible fictional contact without exposing domain truth.</summary>
    public enum ContactCategory
    {
        FictionalThreat,
        Facility,
        Other
    }

    /// <summary>Stores only the contact category used by future filtered physics queries.</summary>
    public sealed class SensorContactTag : MonoBehaviour
    {
        /// <summary>Gets or sets the contact category.</summary>
        public ContactCategory Category;
    }
}
