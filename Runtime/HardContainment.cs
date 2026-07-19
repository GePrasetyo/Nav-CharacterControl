using UnityEngine;
using UnityEngine.AI;

namespace Majinfwork.Character {

    /// <summary>
    /// Hard containment: clamps the final movement delta so the character can never
    /// leave the NavMesh, sliding along boundaries instead of crossing them, and
    /// easing the run animation to idle as a boundary approaches (no run-in-place).
    /// A pure "wall" that does not steer — attach it and assign it to the motor's
    /// Steering field on characters that must stay contained.
    /// </summary>
    public class HardContainment : NavMeshSteering {

        [Header("Sliding")]
        [Tooltip("Max collide-and-slide iterations per frame (handles concave corners)")]
        [SerializeField, Range(1, 5)] private int maxSlideIterations = 3;
        [Tooltip("Keep-off distance from the boundary so the next query starts safely inside")]
        [SerializeField] private float edgeSkin = 0.05f;
        [Tooltip("If the character is farther than this from the NavMesh (XZ), containment is skipped so it is never yanked")]
        [SerializeField] private float maxSourceOffset = 1f;

        [Header("Animation Slowdown")]
        [Tooltip("Distance ahead at which the run animation starts easing toward idle as a boundary approaches")]
        [SerializeField] private float slowdownDistance = 1f;
        [Tooltip("Distance ahead at which the animation is fully idle (character stops running)")]
        [SerializeField] private float stopDistance = 0.25f;

        [Header("Debug")]
        [SerializeField] private bool showDebugGizmos = false;

        private Vector3 gizmoPos, gizmoRequested, gizmoConstrained;

        public override Vector3 ConstrainMovement(Vector3 horizontalDelta) {
            horizontalDelta.y = 0f;
            if (horizontalDelta.sqrMagnitude < 1e-6f) return horizontalDelta;
            if (!TryGetNavMeshSource(out Vector3 source)) return horizontalDelta;

            Vector3 pos = transform.position;

            // If the character isn't actually on the mesh (XZ), leave movement alone.
            float dx = pos.x - source.x, dz = pos.z - source.z;
            if (dx * dx + dz * dz > maxSourceOffset * maxSourceOffset) return horizontalDelta;

            Vector3 result = Slide(source, horizontalDelta);

            // Safety net: guarantee the resulting position resolves onto the mesh.
            Vector3 finalTarget = pos + result;
            if (NavMesh.SamplePosition(finalTarget, out NavMeshHit snap, sampleRadius, NavMesh.AllAreas)) {
                result.x = snap.position.x - pos.x;
                result.z = snap.position.z - pos.z;
            } else {
                result = Vector3.zero; // couldn't confirm on-mesh -> hold position
            }
            result.y = 0f;

            if (showDebugGizmos) {
                gizmoPos = pos;
                gizmoRequested = horizontalDelta;
                gizmoConstrained = result;
            }
            return result;
        }

        /// <summary>
        /// Ease the run animation toward idle as a boundary approaches in the intended
        /// direction, so the character stops running when the clamp stops it (no
        /// run-in-place). Predictive look-ahead, so turning away restores full speed.
        /// </summary>
        public override float GetSpeedScale(Vector3 worldDirection, float currentSpeed) {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 1e-6f) return 1f;
            if (!TryGetNavMeshSource(out Vector3 source)) return 1f;

            Vector3 pos = transform.position;
            float dx = pos.x - source.x, dz = pos.z - source.z;
            if (dx * dx + dz * dz > maxSourceOffset * maxSourceOffset) return 1f;

            float clearance = Clearance(source, worldDirection.normalized, slowdownDistance);
            return Mathf.Clamp01(Mathf.InverseLerp(stopDistance, slowdownDistance, clearance));
        }

        /// <summary>
        /// Collide-and-slide the delta against NavMesh boundaries: advance until an
        /// edge is hit, then slide the leftover along that edge, repeating for corners.
        /// </summary>
        private Vector3 Slide(Vector3 origin, Vector3 delta) {
            Vector3 result = Vector3.zero;
            Vector3 remaining = delta;

            for (int i = 0; i < maxSlideIterations; i++) {
                if (remaining.sqrMagnitude < 1e-6f) break;

                Vector3 target = origin + remaining;
                if (!NavMesh.Raycast(origin, target, out NavMeshHit hit, NavMesh.AllAreas)) {
                    result += remaining; // rest of the path is clear
                    break;
                }

                // Advance up to just short of the edge.
                Vector3 dir = remaining.normalized;
                float travel = Mathf.Max(0f, hit.distance - edgeSkin);
                Vector3 step = dir * travel;
                result += step;
                origin += step;

                // Slide the leftover along the edge (drop the into-wall component).
                Vector3 leftover = target - origin;
                Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (normal.sqrMagnitude < 1e-6f) break; // degenerate edge, cannot slide
                normal.Normalize();
                remaining = leftover - Vector3.Project(leftover, normal);
            }

            return result;
        }

        /// <summary>Distance to the nearest boundary along dir, capped at maxDist.</summary>
        private float Clearance(Vector3 source, Vector3 dir, float maxDist) {
            Vector3 target = source + dir * maxDist;
            return NavMesh.Raycast(source, target, out NavMeshHit hit, NavMesh.AllAreas) ? hit.distance : maxDist;
        }

        private void OnDrawGizmosSelected() {
            if (!showDebugGizmos || !Application.isPlaying) return;
            Vector3 o = gizmoPos + Vector3.up * 0.05f;
            Gizmos.color = Color.yellow;              // requested delta
            Gizmos.DrawRay(o, gizmoRequested * 20f);
            Gizmos.color = Color.green;               // constrained delta
            Gizmos.DrawRay(o, gizmoConstrained * 20f);
        }
    }
}
