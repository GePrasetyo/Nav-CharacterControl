using System;
using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Root motion based locomotion for humanoid characters.
    /// Movement driven by Animator - transform follows animation.
    /// 
    /// Speed thresholds for blend tree:
    /// - Idle: 0
    /// - Walk: 2  
    /// - Sprint: 6
    /// 
    /// Input behavior:
    /// - Input 0.5 = walk slow
    /// - Input 1.0 (no sprint) = accelerates to run speed
    /// - Input 1.0 + sprint toggle = accelerates to full sprint
    /// </summary>
    [Serializable]
    public class HumanoidLocomotion : CharacterLocomotion,
        IRootMotionReceiver,
        IGroundable,
        IGravityAffected,
        ISprintable {

        private const float InputDeadzone = 0.01f;
        private const float AscendingThreshold = 0.1f;

        [Header("Components")]
        [SerializeField] private AnimatorParameterSet parameters = new();

        [Header("Speed Settings")]
        [Tooltip("Speed when input is ~0.5")]
        [SerializeField] private float walkSpeed = 2f;
        [Tooltip("Max speed without sprint (input 1.0)")]
        [SerializeField] private float runSpeed = 4f;
        [Tooltip("Max speed with sprint toggle (input 1.0)")]
        [SerializeField] private float sprintSpeed = 6f;
        [Tooltip("Input magnitude that maps to walk speed (lower = smaller walk range)")]
        [SerializeField, Range(0.1f, 0.9f)] private float walkInputThreshold = 0.5f;

        [Header("Acceleration")]
        [SerializeField] private float acceleration = 10f;
        [Tooltip("Time in seconds to stop from max speed")]
        [SerializeField] private float stopTime = 0.2f;

        [Header("Rotation")]
        [SerializeField] private float rotationSmoothTime = 0.12f;

        [Header("Airborne Physics")]
        [Tooltip("Air resistance - higher values slow down faster (0 = no drag)")]
        [SerializeField] private float airDrag = 1f;

        [Header("Ground Stick")]
        [Tooltip("Downward force at rest to keep grounded")]
        [SerializeField] private float groundStickMin = 2f;
        [Tooltip("Downward force at sprint speed for stairs/slopes")]
        [SerializeField] private float groundStickMax = 8f;

        // Runtime state
        private Vector3 inputDirection;
        private float inputMagnitude;
        private float targetRotation;
        private float rotationVelocity;
        private float verticalVelocity;
        private float currentSpeed;
        private bool isGrounded;
        private bool isSprinting;
        private Transform currentTransform;
        private Animator animator; // injected via Initialize

        // Root motion cache
        private Vector3 rootMotionDelta;
        private Quaternion rootMotionRotation = Quaternion.identity;

        // While true, an exclusive ability owns movement: root motion (incl. Y) passes
        // through verbatim; gravity, ground-stick and grounded side effects are gated.
        private bool rootMotionOverride;

        // Airborne momentum
        private Vector3 horizontalVelocity;

        public float VerticalVelocity => verticalVelocity;
        public bool IsSprinting => isSprinting;
        public float CurrentSpeed => currentSpeed;

        /// <summary>
        /// Initialize with required components.
        /// </summary>
        public void Initialize(Animator animator, Transform transform) {
            this.animator = animator;
            this.currentTransform = transform;
        }

        /// <summary>
        /// Process movement with world-space direction.
        /// Use this when direction has already been converted (e.g., after steering assist).
        /// </summary>
        public void ProcessWorldDirection(Vector3 worldDirection, float magnitude) {
            // Airborne: speed reflects player intent, modulates air drag
            if (!isGrounded) {
                inputMagnitude = Mathf.Clamp01(magnitude);

                if (inputMagnitude > InputDeadzone) {
                    currentSpeed = Mathf.MoveTowards(currentSpeed, CalculateTargetSpeed(), acceleration * Time.deltaTime);
                } else {
                    currentSpeed = 0f;
                }

                if (animator != null) {
                    animator.SetFloat(parameters.Speed, currentSpeed);
                    animator.SetFloat(parameters.MotionSpeed, 1f);
                }
                return;
            }

            worldDirection.y = 0f;
            inputDirection = worldDirection.normalized;
            inputMagnitude = Mathf.Clamp01(magnitude);

            // Calculate target rotation from world direction
            if (inputDirection.sqrMagnitude > InputDeadzone) {
                targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg;
            }

            // Calculate target speed based on input and sprint state
            float targetSpeed = CalculateTargetSpeed();

            // Smooth acceleration/deceleration
            if (inputMagnitude > InputDeadzone) {
                // Accelerating
                currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.deltaTime);
            } else {
                // Decelerating - time-based: stopTime defines how long to go from max speed to 0
                float decelerationRate = sprintSpeed / Mathf.Max(stopTime, 0.01f);
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, decelerationRate * Time.deltaTime);
            }

            // Feed animator
            if (animator != null) {
                animator.SetFloat(parameters.Speed, currentSpeed);
                animator.SetFloat(parameters.MotionSpeed, 1f);
            }
        }

        private float CalculateTargetSpeed() {
            if (inputMagnitude < InputDeadzone) {
                return 0f;
            }

            // Two-part mapping: 0→threshold = idle→walk, threshold→1 = walk→run/sprint
            float maxSpeed = isSprinting ? sprintSpeed : runSpeed;

            if (inputMagnitude <= walkInputThreshold) {
                return Mathf.Lerp(0f, walkSpeed, inputMagnitude / walkInputThreshold);
            } else {
                float t = (inputMagnitude - walkInputThreshold) / (1f - walkInputThreshold);
                return Mathf.Lerp(walkSpeed, maxSpeed, t);
            }
        }

        public override Vector3 GetMovementDelta(float deltaTime) {
            // Takeover: the clip's root motion drives all three axes verbatim.
            if (rootMotionOverride) {
                Vector3 raw = rootMotionDelta;
                rootMotionDelta = Vector3.zero;
                return raw;
            }

            Vector3 movement;

            // Check if truly airborne: either ground detection says so, OR we're ascending (just jumped)
            bool isAirborne = !isGrounded || verticalVelocity > AscendingThreshold;

            if (!isAirborne) {
                // On ground: use root motion
                movement = rootMotionDelta;
            } else {
                // Airborne: air drag scaled by speed — no input (speed 0) = max drag, full speed = minimal drag
                if (airDrag > 0f && horizontalVelocity.sqrMagnitude > 0.001f) {
                    float speedRatio = Mathf.Clamp01(currentSpeed / sprintSpeed);
                    float effectiveDrag = airDrag * (1f - speedRatio);
                    float dragFactor = Mathf.Exp(-effectiveDrag * deltaTime);
                    horizontalVelocity *= dragFactor;
                }

                movement = horizontalVelocity * deltaTime;
            }

            // Vertical movement from gravity/jump
            movement.y = verticalVelocity * deltaTime;

            // Clear root motion cache for next frame
            rootMotionDelta = Vector3.zero;

            return movement;
        }

        public override Quaternion GetRotationDelta(float deltaTime) {
            // Takeover: pass the clip's root rotation through, ignore input steering.
            if (rootMotionOverride) {
                Quaternion raw = rootMotionRotation;
                rootMotionRotation = Quaternion.identity;
                return raw;
            }

            // No rotation while airborne - maintain facing direction
            if (!isGrounded || verticalVelocity > AscendingThreshold) {
                return Quaternion.identity;
            }

            if (inputDirection.sqrMagnitude < InputDeadzone || currentTransform == null) {
                return Quaternion.identity;
            }

            // Smooth rotation toward movement direction
            float currentYaw = currentTransform.eulerAngles.y;
            float newYaw = Mathf.SmoothDampAngle(currentYaw, targetRotation, ref rotationVelocity, rotationSmoothTime);

            return Quaternion.Euler(0f, newYaw - currentYaw, 0f);
        }

        // IRootMotionReceiver
        public void ApplyRootMotion(Vector3 deltaPosition, Quaternion deltaRotation) {
            rootMotionDelta = deltaPosition;
            rootMotionRotation = deltaRotation;
        }

        // IGroundable
        public void SetGrounded(bool grounded, Vector3 groundNormal) {
            // Takeover: track the flag but suppress momentum capture and animator
            // writes so ground flicker can't fire transitions mid-clip.
            if (rootMotionOverride) {
                isGrounded = grounded;
                return;
            }

            // Leaving ground (falling off ledge) - capture current velocity
            if (!grounded && isGrounded) {
                // Only capture if not already set (a jump ability sets it before this is called)
                if (horizontalVelocity.sqrMagnitude < 0.01f && currentTransform != null && currentSpeed > 0.1f) {
                    horizontalVelocity = currentTransform.forward * currentSpeed;
                }
            }

            // Landing - clear momentum
            if (grounded && !isGrounded) {
                horizontalVelocity = Vector3.zero;
            }

            isGrounded = grounded;

            if (animator != null) {
                animator.SetBool(parameters.Grounded, grounded);
                animator.SetBool(parameters.FreeFall, !grounded && verticalVelocity < 0);
            }
        }

        // IGravityAffected
        public void ApplyGravity(float gravity, float deltaTime) {
            if (rootMotionOverride) return; // ability owns vertical motion

            if (isGrounded && verticalVelocity < 0f) {
                float stickForce = Mathf.Lerp(groundStickMin, groundStickMax, currentSpeed / sprintSpeed);
                verticalVelocity = -stickForce;
            } else {
                verticalVelocity += gravity * deltaTime;
            }
        }

        public void SetVerticalVelocity(float velocity) {
            verticalVelocity = velocity;
        }

        /// <summary>
        /// Set the airborne horizontal momentum directly. Used by jump/launch abilities
        /// to carry ground speed into the air. Core owns the field; abilities drive it.
        /// </summary>
        public void SetHorizontalMomentum(Vector3 momentum) {
            horizontalVelocity = momentum;
        }

        /// <summary>
        /// While enabled, an exclusive ability owns movement: root motion (including Y)
        /// passes through verbatim and gravity/grounded side effects are suspended.
        /// On release the suppressed animator params are re-synced once.
        /// </summary>
        public void SetRootMotionOverride(bool enabled) {
            if (rootMotionOverride == enabled) return;
            rootMotionOverride = enabled;
            if (!enabled && animator != null) {
                animator.SetBool(parameters.Grounded, isGrounded);
                animator.SetBool(parameters.FreeFall, !isGrounded && verticalVelocity < 0f);
            }
        }

        // ISprintable
        public void SetSprinting(bool sprinting) {
            isSprinting = sprinting;
        }
    }
}
