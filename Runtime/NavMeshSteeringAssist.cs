using UnityEngine;
using UnityEngine.AI;

namespace Majinfwork.Character {

    /// <summary>
    /// NavMesh-based steering assistance for any character motor.
    /// Works entirely in world space - motor provides direction, gets adjusted direction back.
    ///
    /// Usage:
    ///   Vector3 moveDir = motor.ConvertInputToWorld(input);
    ///   moveDir = steeringAssist.ProcessDirection(moveDir, out float speedMult);
    ///   // Use moveDir and speedMult for movement
    /// </summary>
    public class NavMeshSteeringAssist : MonoBehaviour {

        [Header("Prediction")]
        [Tooltip("How far ahead to check for edges/obstacles")]
        [SerializeField] private float lookAheadDistance = 2f;
        [Tooltip("NavMesh sample tolerance")]
        [SerializeField] private float sampleRadius = 0.5f;

        [Header("Steering")]
        [Tooltip("How strongly to steer around obstacles (0-1)")]
        [Range(0f, 1f)]
        [SerializeField] private float steeringStrength = 0.5f;
        [Tooltip("Smoothing time for steering changes")]
        [SerializeField] private float steeringSmoothTime = 0.1f;

        [Header("Edge Detection")]
        [Tooltip("Enable slowdown near NavMesh edges")]
        [SerializeField] private bool enableHardStop = true;
        [Tooltip("Distance at which slowdown begins")]
        [SerializeField] private float edgeSlowdownDistance = 1f;
        [Tooltip("Minimum speed multiplier at edge (0 = full stop)")]
        [Range(0f, 0.5f)]
        [SerializeField] private float minSpeedAtEdge = 0.1f;

        [Header("Debug")]
        [SerializeField] private bool showDebugGizmos = false;

        // Cached
        private Transform cachedTransform;

        // Steering state
        private Vector3 currentSteeringOffset;
        private Vector3 steeringVelocity;

        // State
        private float speedMultiplier = 1f;
        private bool isNearEdge;
        private Vector3 lastPredictedPosition;
        private Vector3 lastSteeringDirection;

        public bool IsActive { get; private set; } = true;
        public bool IsNearEdge => isNearEdge;
        public float SpeedMultiplier => speedMultiplier;

        private void Awake() {
            cachedTransform = transform;
        }

        public void SetActive(bool active) {
            IsActive = active;
            if (!active) ResetState();
        }

        /// <summary>
        /// Process movement direction and apply NavMesh-based steering.
        /// </summary>
        /// <param name="worldDirection">Intended movement direction in world space (normalized)</param>
        /// <param name="outSpeedMultiplier">Speed multiplier (0-1) for edge slowdown</param>
        /// <returns>Adjusted movement direction in world space</returns>
        public Vector3 ProcessDirection(Vector3 worldDirection, out float outSpeedMultiplier) {
            outSpeedMultiplier = 1f;

            if (worldDirection.sqrMagnitude < 0.001f) {
                ResetState();
                return worldDirection;
            }

            if (!IsActive) {
                return worldDirection;
            }

            worldDirection.y = 0f;
            worldDirection.Normalize();

            Vector3 currentPos = cachedTransform.position;
            Vector3 predictedPos = currentPos + worldDirection * lookAheadDistance;
            lastPredictedPosition = predictedPos;

            Vector3 resultDirection = worldDirection;

            // Check for obstacles/edges
            bool hitObstacle = NavMesh.Raycast(currentPos, predictedPos, out NavMeshHit hit, NavMesh.AllAreas);
            bool predictedOnNavMesh = NavMesh.SamplePosition(predictedPos, out _, sampleRadius, NavMesh.AllAreas);

            // Hard stop - speed reduction near edges
            if (enableHardStop) {
                if (hitObstacle && hit.distance < edgeSlowdownDistance) {
                    isNearEdge = true;
                    speedMultiplier = Mathf.Lerp(minSpeedAtEdge, 1f, hit.distance / edgeSlowdownDistance);
                } else if (!predictedOnNavMesh) {
                    isNearEdge = true;
                    speedMultiplier = minSpeedAtEdge;
                } else {
                    isNearEdge = false;
                    speedMultiplier = 1f;
                }
            }

            // Soft steering - direction adjustment around obstacles
            Vector3 targetSteeringOffset = Vector3.zero;

            if (hitObstacle && steeringStrength > 0f) {
                // Calculate steering direction perpendicular to obstacle normal
                Vector3 steerDir = Vector3.Cross(Vector3.up, hit.normal).normalized;

                // Choose the direction that's more aligned with intended movement
                if (Vector3.Dot(worldDirection, steerDir) < 0f) {
                    steerDir = -steerDir;
                }

                // Stronger steering when closer to obstacle
                float distanceFactor = 1f - Mathf.Clamp01(hit.distance / lookAheadDistance);
                targetSteeringOffset = steerDir * steeringStrength * distanceFactor;

                lastSteeringDirection = steerDir;
            }

            // Smooth steering changes
            currentSteeringOffset = Vector3.SmoothDamp(
                currentSteeringOffset,
                targetSteeringOffset,
                ref steeringVelocity,
                steeringSmoothTime
            );

            // Apply steering offset
            resultDirection = (worldDirection + currentSteeringOffset).normalized;

            outSpeedMultiplier = speedMultiplier;
            return resultDirection;
        }

        /// <summary>
        /// Simplified version - returns direction only, speed multiplier via property.
        /// </summary>
        public Vector3 ProcessDirection(Vector3 worldDirection) {
            return ProcessDirection(worldDirection, out _);
        }

        private void ResetState() {
            currentSteeringOffset = Vector3.zero;
            steeringVelocity = Vector3.zero;
            speedMultiplier = 1f;
            isNearEdge = false;
        }

        private void OnDrawGizmosSelected() {
            if (!showDebugGizmos || !Application.isPlaying) return;

            // Prediction line and sphere
            Gizmos.color = isNearEdge ? Color.red : Color.green;
            Gizmos.DrawLine(transform.position, lastPredictedPosition);
            Gizmos.DrawWireSphere(lastPredictedPosition, sampleRadius);

            // Steering direction
            if (currentSteeringOffset.sqrMagnitude > 0.001f) {
                Gizmos.color = Color.cyan;
                Gizmos.DrawRay(transform.position, lastSteeringDirection * 2f);
            }

            // Edge warning
            if (isNearEdge) {
                Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
                Gizmos.DrawSphere(transform.position, 0.5f);
            }
        }
    }
}
