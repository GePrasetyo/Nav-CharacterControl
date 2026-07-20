using UnityEngine;
using UnityEngine.AI;

namespace Majinfwork.Character {

    /// <summary>
    /// Base type for a NavMesh-aware MOVEMENT RULE — a rule applied to the player's
    /// intent right after input, before the animation runs. A rule adjusts the
    /// intended heading (e.g. to flow around obstacles / along the walkable surface);
    /// the animation and its root motion then follow that adjusted heading.
    ///
    /// Attach one concrete variant (e.g. <see cref="SoftSteeringAssist"/>) to the
    /// character and assign it on the motor's Steering field. This is an ASSIST, not
    /// a wall — use physics colliders if you want to hard-stop the character.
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
        /// The movement rule: adjust the intended world heading right after input,
        /// before it drives the animation. Called each frame from the motor's Update
        /// while grounded and moving. Default: return the heading unchanged.
        /// </summary>
        /// <param name="worldDirection">Intended movement direction, world space, normalized.</param>
        /// <param name="currentSpeed">Current planar speed (m/s), for speed-scaled assist.</param>
        public virtual Vector3 SteerDirection(Vector3 worldDirection, float currentSpeed) => worldDirection;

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
