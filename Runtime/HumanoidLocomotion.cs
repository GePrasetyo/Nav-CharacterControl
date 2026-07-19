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
        IJumpable,
        IGravityAffected,
        ISprintable,
        ICrouchable {

        private const float InputDeadzone = 0.01f;
        private const float AscendingThreshold = 0.1f;

        [Header("Components")]
        [SerializeField] private Animator animator;
        [SerializeField] private AnimatorParameterSet parameters = new();

        [Header("Speed Settings")]
        [Tooltip("Speed when input is ~0.5")]
        [SerializeField] private float walkSpeed = 2f;
        [Tooltip("Max speed without sprint (input 1.0)")]
        [SerializeField] private float runSpeed = 4f;
        [Tooltip("Max speed with sprint toggle (input 1.0)")]
        [SerializeField] private float sprintSpeed = 6f;
        [Tooltip("Speed when crouching (input 1.0)")]
        [SerializeField] private float crouchSpeed = 1.5f;
        [Tooltip("Input magnitude that maps to walk speed (lower = smaller walk range)")]
        [SerializeField, Range(0.1f, 0.9f)] private float walkInputThreshold = 0.5f;

        [Header("Acceleration")]
        [SerializeField] private float acceleration = 10f;
        [Tooltip("Time in seconds to stop from max speed")]
        [SerializeField] private float stopTime = 0.2f;

        [Header("Rotation")]
        [SerializeField] private float rotationSmoothTime = 0.12f;

        [Header("Jump")]
        [SerializeField] private float jumpHeight = 1.2f;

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
        private float animationSpeedScale = 1f;
        private bool isGrounded;
        private bool isSprinting;
        private bool isCrouching;
        private Transform currentTransform;

        // Root motion cache
        private Vector3 rootMotionDelta;

        // Airborne momentum
        private Vector3 horizontalVelocity;
        private float gravityMagnitude;

        public float VerticalVelocity => verticalVelocity;
        public bool IsSprinting => isSprinting;
        public bool IsCrouching => isCrouching;
        public float CurrentSpeed => currentSpeed;

        /// <summary>
        /// Initialize with required components.
        /// </summary>
        public void Initialize(Animator animator, Transform transform) {
            this.animator = animator;
            this.currentTransform = transform;
        }

        public override void ProcessInput(Vector3 input, Transform cameraTransform) {
            // Convert input to world direction
            Vector3 worldDir = Vector3.zero;
            float magnitude = Mathf.Clamp01(new Vector3(input.x, 0f, input.z).magnitude);

            if (magnitude > InputDeadzone && cameraTransform != null) {
                Vector3 camForward = cameraTransform.forward;
                Vector3 camRight = cameraTransform.right;
                camForward.y = 0f;
                camRight.y = 0f;
                camForward.Normalize();
                camRight.Normalize();

                worldDir = (camRight * input.x + camForward * input.z).normalized;
            }

            ProcessWorldDirection(worldDir, magnitude);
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
                    animator.SetFloat(parameters.Speed, currentSpeed * animationSpeedScale);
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
                animator.SetFloat(parameters.Speed, currentSpeed * animationSpeedScale);
                animator.SetFloat(parameters.MotionSpeed, 1f);
                animator.SetBool(parameters.Crouch, isCrouching);
            }
        }

        private float CalculateTargetSpeed() {
            if (inputMagnitude < InputDeadzone) {
                return 0f;
            }

            // Crouching: simple linear speed up to crouchSpeed
            if (isCrouching) {
                return inputMagnitude * crouchSpeed;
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
        }

        // IGroundable
        public void SetGrounded(bool grounded, Vector3 groundNormal) {
            // Leaving ground (falling off ledge) - capture current velocity
            if (!grounded && isGrounded) {
                // Only capture if not already set (Jump() sets it before this is called)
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

        // IJumpable
        public void Jump() {
            if (!isGrounded) return;

            // Store horizontal velocity for airborne momentum
            if (currentTransform != null && currentSpeed > 0.1f) {
                horizontalVelocity = currentTransform.forward * currentSpeed;
            }

            // v = sqrt(2 * g * h) using actual gravity so jumpHeight is accurate
            verticalVelocity = Mathf.Sqrt(jumpHeight * 2f * gravityMagnitude);

            if (animator != null) {
                animator.SetTrigger(parameters.Jump);
            }
        }

        // IGravityAffected
        public void ApplyGravity(float gravity, float deltaTime) {
            gravityMagnitude = Mathf.Abs(gravity);

            if (isGrounded && verticalVelocity < 0f) {
                float stickForce = Mathf.Lerp(groundStickMin, groundStickMax, currentSpeed / sprintSpeed);
                verticalVelocity = -stickForce;
            } else {
                verticalVelocity += gravity * deltaTime;
            }

            // Update animator with vertical speed (for landing transitions)
            if (animator != null) {
                animator.SetFloat(parameters.VerticalSpeed, verticalVelocity);
            }
        }

        public void SetVerticalVelocity(float velocity) {
            verticalVelocity = velocity;
        }

        // ISprintable
        public void SetSprinting(bool sprinting) {
            isSprinting = sprinting;
        }

        // ICrouchable
        public void SetCrouching(bool crouching) {
            isCrouching = crouching;
            // Can't sprint while crouching
            if (crouching) {
                isSprinting = false;
            }
        }

        /// <summary>
        /// Scales the Speed value fed to the animator (1 = unchanged). Movement
        /// constraints (e.g. HardContainment) use this to ease the run animation to
        /// idle when travel is blocked, so the character does not run in place.
        /// </summary>
        public void SetAnimationSpeedScale(float scale) {
            animationSpeedScale = Mathf.Clamp01(scale);
        }

        /// <summary>
        /// Set the transform reference for rotation calculations.
        /// </summary>
        public void SetTransform(Transform transform) {
            currentTransform = transform;
        }
    }
}
