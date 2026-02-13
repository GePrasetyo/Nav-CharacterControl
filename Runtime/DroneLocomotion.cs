using System;
using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Direct 3D movement locomotion for drones/flying characters.
    /// Movement calculated directly from input - no animator dependency.
    /// Minimal implementation - only what it needs.
    /// </summary>
    [Serializable]
    public class DroneLocomotion : CharacterLocomotion {

        [Header("Movement")]
        [SerializeField] private float maxSpeed = 10f;
        [SerializeField] private float acceleration = 20f;
        [SerializeField] private float deceleration = 15f;

        [Header("Rotation")]
        [SerializeField] private float tiltAngle = 30f;
        [SerializeField] private float tiltSpeed = 5f;

        [Header("Hover")]
        [SerializeField] private float hoverAmplitude = 0.05f;
        [SerializeField] private float hoverFrequency = 2f;

        // Runtime state
        private Vector3 currentVelocity;
        private Vector3 targetInput;
        private float hoverTime;

        public override void ProcessInput(Vector3 input, Transform cameraTransform) {
            targetInput = input;

            // Make input camera-relative if camera provided
            if (cameraTransform != null && input.sqrMagnitude > 0.01f) {
                Vector3 camForward = cameraTransform.forward;
                Vector3 camRight = cameraTransform.right;

                // Transform horizontal input to camera space, keep vertical as world Y
                targetInput = camRight * input.x + Vector3.up * input.y + camForward * input.z;
            }
        }

        public override Vector3 GetMovementDelta(float deltaTime) {
            // Calculate target velocity from input
            Vector3 targetVelocity = targetInput.sqrMagnitude > 0.01f
                ? targetInput.normalized * maxSpeed * Mathf.Clamp01(targetInput.magnitude)
                : Vector3.zero;

            // Accelerate or decelerate toward target
            float rate = targetInput.sqrMagnitude > 0.01f ? acceleration : deceleration;
            currentVelocity = Vector3.MoveTowards(currentVelocity, targetVelocity, rate * deltaTime);

            // Add subtle hover oscillation
            hoverTime += deltaTime * hoverFrequency;
            float hoverOffset = Mathf.Sin(hoverTime * Mathf.PI * 2f) * hoverAmplitude;

            return currentVelocity * deltaTime + Vector3.up * hoverOffset * deltaTime;
        }

        public override Quaternion GetRotationDelta(float deltaTime) {
            // Tilt based on velocity
            float speedRatio = currentVelocity.magnitude / maxSpeed;

            float pitch = 0f;
            float roll = 0f;

            if (speedRatio > 0.01f) {
                // Tilt forward/back based on Z velocity
                pitch = -currentVelocity.z / maxSpeed * tiltAngle;
                // Tilt left/right based on X velocity
                roll = currentVelocity.x / maxSpeed * tiltAngle;
            }

            Quaternion targetRotation = Quaternion.Euler(pitch, 0f, -roll);

            // Smoothly interpolate toward target tilt
            return Quaternion.Slerp(Quaternion.identity, targetRotation, tiltSpeed * deltaTime);
        }

        /// <summary>
        /// Get current velocity for external systems.
        /// </summary>
        public Vector3 GetVelocity() => currentVelocity;

        /// <summary>
        /// Get current speed as ratio of max speed (0-1).
        /// </summary>
        public float GetSpeedRatio() => currentVelocity.magnitude / maxSpeed;
    }
}
