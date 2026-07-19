using UnityEngine;
using UnityEngine.AI;

namespace Majinfwork.Character {

    /// <summary>
    /// Base type for NavMesh-driven movement strategies.
    ///
    /// Attach exactly ONE concrete variant to the character and assign it on the
    /// motor. Each variant overrides only the hook(s) it needs; the others pass
    /// through unchanged, so the motor can call both without knowing the variant.
    ///
    /// Variants:
    /// - <see cref="SoftSteeringAssist"/> : biases the intended heading (assist).
    /// - HardContainment (planned)        : clamps the final delta to the mesh (wall).
    /// </summary>
    public abstract class NavMeshSteering : MonoBehaviour {

        [Header("NavMesh Sampling")]
        [Tooltip("Search radius when snapping the character onto the NavMesh")]
        [SerializeField] protected float sampleRadius = 0.5f;

        // Cached so an off-mesh frame (feet pivot drifting slightly off the mesh)
        // does not feed a garbage source into NavMesh queries.
        private Vector3 lastValidNavMeshPosition;
        private bool hasValidPosition;

        /// <summary>
        /// Layer 1 (intent). Adjust the intended world heading before it drives
        /// locomotion. Called each frame from the motor's Update while grounded
        /// and moving. Default: return the heading unchanged.
        /// </summary>
        /// <param name="worldDirection">Intended movement direction, world space, normalized.</param>
        /// <param name="currentSpeed">Current planar speed (m/s), for speed-scaled assist.</param>
        public virtual Vector3 SteerDirection(Vector3 worldDirection, float currentSpeed) => worldDirection;

        /// <summary>
        /// Layer 2 (result). Constrain the final horizontal movement delta before
        /// it is applied. Called from the motor's OnAnimatorMove while grounded.
        /// Default: return the delta unchanged.
        /// </summary>
        /// <param name="horizontalDelta">Planned horizontal movement this frame (y is 0).</param>
        public virtual Vector3 ConstrainMovement(Vector3 horizontalDelta) => horizontalDelta;

        /// <summary>
        /// Predictive speed throttle (0..1) for the intended heading. A variant may
        /// lower this toward 0 as travel becomes blocked, so the motor can ease the
        /// animation toward idle instead of running in place. Default: 1 (no throttle).
        /// </summary>
        public virtual float GetSpeedScale(Vector3 worldDirection, float currentSpeed) => 1f;

        /// <summary>
        /// Resolve a reliable source point ON the NavMesh near the character.
        /// Falls back to the last known-valid position so queries never start
        /// from an off-mesh point. Returns false only until the first valid sample.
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
