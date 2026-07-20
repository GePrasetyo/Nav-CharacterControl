using UnityEngine;
using UnityEngine.AI;

namespace Majinfwork.Character {

    /// <summary>
    /// Base for movement rules that query the NavMesh. Adds a cached on-mesh sampling
    /// helper so a rule's NavMesh queries never start from an off-mesh point (e.g. a
    /// feet pivot drifting slightly off the surface).
    /// </summary>
    public abstract class NavMeshMovementRule : MovementRule {

        [Header("NavMesh Sampling")]
        [Tooltip("Search radius when snapping the character onto the NavMesh")]
        [SerializeField] protected float sampleRadius = 0.5f;

        private Vector3 lastValidNavMeshPosition;
        private bool hasValidPosition;

        /// <summary>
        /// Resolve a reliable source point ON the NavMesh near the character.
        /// Falls back to the last known-valid position so queries never start from an
        /// off-mesh point. Returns false only until the first valid sample.
        /// </summary>
        protected bool TryGetNavMeshSource(out Vector3 source) {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, sampleRadius, NavMesh.AllAreas)) {
                lastValidNavMeshPosition = hit.position;
                hasValidPosition = true;
            }

            source = lastValidNavMeshPosition;
            return hasValidPosition;
        }
    }
}
