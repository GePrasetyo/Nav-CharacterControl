using UnityEngine;
using UnityEngine.AI;

namespace Majinfwork.Character {

    /// <summary>
    /// Soft, bounded-authority traversal assist (RDR2-style), as a movement rule.
    ///
    /// Casts a fan of feeler probes around the intended heading, scores each by how
    /// far it stays on the NavMesh (clearance) balanced against how far it deviates
    /// from player intent, and nudges the heading toward the clearest option. The
    /// nudge is capped (<see cref="maxSteerAngle"/>) and scaled by speed, so a
    /// committed player or a fast approach always overrides it.
    ///
    /// ASSIST, not a wall: it only edits the intended heading (never the speed, never
    /// the final position), so deliberately running off a cliff still works. Narrow
    /// obstacles (trees) get auto-detoured; wide boundaries produce no fabricated
    /// sideways slide.
    /// </summary>
    public class SoftSteeringAssist : NavMeshMovementRule {

        [Header("Feelers")]
        [Tooltip("How far ahead each probe reaches")]
        [SerializeField] private float lookAheadDistance = 2.5f;
        [Tooltip("Half-angle of the probe fan, either side of intent (degrees)")]
        [SerializeField] private float coneHalfAngle = 60f;
        [Tooltip("Probes per side (total probes = 2 * this + 1)")]
        [SerializeField, Range(1, 8)] private int probesPerSide = 4;

        [Header("Authority")]
        [Tooltip("Maximum heading correction the assist may apply (degrees)")]
        [SerializeField] private float maxSteerAngle = 45f;
        [Tooltip("Overall strength of the assist (0 = off, 1 = full authority)")]
        [SerializeField, Range(0f, 1f)] private float steeringStrength = 0.8f;
        [Tooltip("Penalty for deviating from intent when scoring probes (higher = hugs intent more)")]
        [SerializeField, Range(0f, 1f)] private float alignmentPenalty = 0.35f;
        [Tooltip("Score bonus for keeping the same detour side (prevents left/right flip-flop)")]
        [SerializeField, Range(0f, 0.5f)] private float hysteresisBonus = 0.1f;

        [Header("Speed Scaling")]
        [Tooltip("Below this speed the assist is off (fine manual control)")]
        [SerializeField] private float minAssistSpeed = 1f;
        [Tooltip("At/above this speed the assist is at full strength")]
        [SerializeField] private float fullAssistSpeed = 4f;

        [Header("Smoothing")]
        [Tooltip("Smoothing time for the steering correction (prevents jitter)")]
        [SerializeField] private float steerSmoothTime = 0.12f;

        [Header("Debug")]
        [SerializeField] private bool showDebugGizmos = false;

        // Steering state
        private float currentSteerAngle;
        private float steerAngleVelocity;
        private float lastSteerSign;

        // Gizmo snapshot (populated only while debugging)
        private Vector3 gizmoSource;
        private Vector3 gizmoInput;
        private Vector3 gizmoOutput;
        private Vector3[] gizmoProbeDirs;
        private float[] gizmoProbeClearances;

        public override MovementIntent Apply(MovementIntent intent, in MovementContext ctx) {
            Vector3 worldDirection = intent.Direction;
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) {
                Decay();
                return intent;
            }
            worldDirection.Normalize();

            // Assist scales with speed: none when creeping, full when moving.
            float speedFactor = Mathf.Clamp01(Mathf.InverseLerp(minAssistSpeed, fullAssistSpeed, ctx.CurrentSpeed));
            if (speedFactor <= 0f || steeringStrength <= 0f) {
                Decay();
                return intent;
            }

            // A query source must lie ON the mesh, or NavMesh.Raycast is meaningless.
            if (!TryGetNavMeshSource(out Vector3 source)) {
                Decay();
                return intent;
            }

            float bestAngle = FindClearestAngle(source, worldDirection);

            // Correction toward the clearest heading, bounded and speed-scaled.
            float targetAngle = Mathf.Clamp(bestAngle, -maxSteerAngle, maxSteerAngle) * steeringStrength * speedFactor;
            currentSteerAngle = Mathf.SmoothDamp(currentSteerAngle, targetAngle, ref steerAngleVelocity, steerSmoothTime);
            lastSteerSign = Mathf.Abs(currentSteerAngle) > 0.5f ? Mathf.Sign(currentSteerAngle) : 0f;

            Vector3 steered = Quaternion.Euler(0f, currentSteerAngle, 0f) * worldDirection;

            if (showDebugGizmos) {
                gizmoSource = source;
                gizmoInput = worldDirection;
                gizmoOutput = steered;
            }

            intent.Direction = steered; // rule only edits heading, leaves Magnitude alone
            return intent;
        }

        /// <summary>
        /// Score every probe in the fan and return the heading offset (degrees) of the
        /// best one, measured relative to <paramref name="worldDirection"/>.
        /// Re-evaluated every frame against raw intent, so re-convergence is emergent.
        /// </summary>
        private float FindClearestAngle(Vector3 source, Vector3 worldDirection) {
            int probeCount = probesPerSide * 2 + 1;
            float step = coneHalfAngle / probesPerSide;

            EnsureProbeBuffers(probeCount);

            float bestScore = float.NegativeInfinity;
            float bestAngle = 0f;

            for (int i = 0; i < probeCount; i++) {
                float angle = (i - probesPerSide) * step;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * worldDirection;

                float clearance01 = Clearance(source, dir) / lookAheadDistance;
                float deviation01 = Mathf.Abs(angle) / coneHalfAngle;
                float score = clearance01 - alignmentPenalty * deviation01;

                // Favour continuing the current detour side to avoid dithering.
                if (lastSteerSign != 0f && Mathf.Sign(angle) == lastSteerSign) {
                    score += hysteresisBonus;
                }

                if (score > bestScore) {
                    bestScore = score;
                    bestAngle = angle;
                }

                if (gizmoProbeDirs != null) {
                    gizmoProbeDirs[i] = dir;
                    gizmoProbeClearances[i] = clearance01;
                }
            }

            return bestAngle;
        }

        /// <summary>
        /// Distance the character can travel along <paramref name="dir"/> before
        /// leaving the walkable surface, capped at <see cref="lookAheadDistance"/>.
        /// </summary>
        private float Clearance(Vector3 source, Vector3 dir) {
            Vector3 target = source + dir * lookAheadDistance;
            if (NavMesh.Raycast(source, target, out NavMeshHit hit, NavMesh.AllAreas)) {
                return hit.distance;
            }
            return lookAheadDistance;
        }

        /// <summary>Relax the correction back to zero when idle or disabled.</summary>
        private void Decay() {
            currentSteerAngle = Mathf.SmoothDamp(currentSteerAngle, 0f, ref steerAngleVelocity, steerSmoothTime);
            lastSteerSign = 0f;
        }

        private void EnsureProbeBuffers(int probeCount) {
            if (!showDebugGizmos) return;
            if (gizmoProbeDirs == null || gizmoProbeDirs.Length != probeCount) {
                gizmoProbeDirs = new Vector3[probeCount];
                gizmoProbeClearances = new float[probeCount];
            }
        }

        private void OnDrawGizmosSelected() {
            if (!showDebugGizmos || !Application.isPlaying || gizmoProbeDirs == null) return;

            Vector3 origin = gizmoSource + Vector3.up * 0.05f;

            // Probe fan, coloured green (clear) to red (blocked).
            for (int i = 0; i < gizmoProbeDirs.Length; i++) {
                Gizmos.color = Color.Lerp(Color.red, Color.green, gizmoProbeClearances[i]);
                Gizmos.DrawRay(origin, gizmoProbeDirs[i] * lookAheadDistance * gizmoProbeClearances[i]);
            }

            // Raw intent (yellow) vs assisted output (cyan).
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(origin, gizmoInput * lookAheadDistance);
            Gizmos.color = Color.cyan;
            Gizmos.DrawRay(origin, gizmoOutput * lookAheadDistance);
        }
    }
}
