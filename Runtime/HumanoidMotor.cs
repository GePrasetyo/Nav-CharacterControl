using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Motor specifically designed for humanoid characters.
    /// Supports both root motion and calculated movement modes.
    /// Optionally uses NavMeshConstraint to keep character on walkable surfaces.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class HumanoidMotor : MonoBehaviour {

        [Header("Locomotion")]
        [SerializeField] private HumanoidLocomotion locomotion = new();

        [Header("Movement Mode")]
        [Tooltip("Use root motion from animations. Disable for in-place animations.")]
        [SerializeField] private bool useRootMotion = true;

        [Header("Ground Detection")]
        [SerializeField] private float groundCheckRadius = 0.28f;
        [SerializeField] private float groundCheckOffset = -0.14f;
        [SerializeField] private LayerMask groundLayers = ~0;

        [Header("Components")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform cameraTransform;

        [Header("Physics")]
        [SerializeField] private float gravity = -15f;
        [Tooltip("Rotation speed for calculated (non-root-motion) movement")]
        [SerializeField] private float calculatedRotationSpeed = 10f;

        [Header("NavMesh Steering")]
        [Tooltip("Optional NavMesh steering strategy. Attach one variant (SoftSteeringAssist, HardContainment) to the character and assign it here.")]
        [SerializeField] private NavMeshSteering steering;

        [Header("Debug")]
        [SerializeField] private bool showDebugLogs = false;

        // Components
        private CharacterController controller;

        // Runtime state
        private Vector2 inputAxis;
        private bool isGrounded;
        private Vector3 groundNormal = Vector3.up;
        private Vector3 currentWorldDirection;

        public HumanoidLocomotion Locomotion => locomotion;
        public bool IsGrounded => isGrounded;
        public bool IsSprinting => locomotion.IsSprinting;
        public bool IsCrouching => locomotion.IsCrouching;
        public float CurrentSpeed => locomotion.CurrentSpeed;

        private void Awake() {
            controller = GetComponent<CharacterController>();
        }

        private void Start() {
            locomotion.Initialize(animator, transform);

            // Auto-find camera if not set
            if (cameraTransform == null && Camera.main != null) {
                cameraTransform = Camera.main.transform;
            }

            if (showDebugLogs) {
                Debug.Log($"[HumanoidMotor] Animator: {(animator != null ? "OK" : "MISSING")}");
                Debug.Log($"[HumanoidMotor] CharacterController: {(controller != null ? "OK" : "MISSING")}");
                Debug.Log($"[HumanoidMotor] Camera: {(cameraTransform != null ? cameraTransform.name : "MISSING")}");
                Debug.Log($"[HumanoidMotor] Steering: {(steering != null ? steering.GetType().Name : "NONE")}");
                Debug.Log($"[HumanoidMotor] Mode: {(useRootMotion ? "Root Motion" : "Calculated")}");
                if (animator != null) {
                    Debug.Log($"[HumanoidMotor] Animator.applyRootMotion: {animator.applyRootMotion}");
                }
            }
        }

        public void SetInput(Vector2 input) {
            inputAxis = input;
        }

        public void Jump() {
            locomotion.Jump();
        }

        public void SetSprinting(bool sprinting) {
            locomotion.SetSprinting(sprinting);
        }

        public void SetCrouching(bool crouching) {
            locomotion.SetCrouching(crouching);
        }

        private void Update() {
            DetectGround();
            locomotion.ApplyGravity(gravity, Time.deltaTime);

            // Convert input to world direction
            float inputMagnitude = inputAxis.magnitude;
            currentWorldDirection = InputToWorldDirection(inputAxis);

            // Layer 1 (intent): let the steering variant bias the heading.
            // Grounded + moving only; soft variants adjust it, others pass through.
            float speedScale = 1f;
            if (steering != null && isGrounded && currentWorldDirection.sqrMagnitude > 0.01f) {
                currentWorldDirection = steering.SteerDirection(currentWorldDirection, locomotion.CurrentSpeed);
                // Predictive throttle: hard constraints ease the run animation toward idle
                // when travel is blocked (soft variants return 1 = no change).
                speedScale = steering.GetSpeedScale(currentWorldDirection, locomotion.CurrentSpeed);
            }
            locomotion.SetAnimationSpeedScale(speedScale);

            // Pass to locomotion (handles animator params, speed calculation, etc.)
            locomotion.ProcessWorldDirection(currentWorldDirection, inputMagnitude);

            if (!useRootMotion) {
                ApplyCalculatedMovement();
            }
        }

        /// <summary>
        /// Convert input to world direction using camera.
        /// </summary>
        private Vector3 InputToWorldDirection(Vector2 input) {
            if (input.sqrMagnitude < 0.01f) return Vector3.zero;
            if (cameraTransform == null) return new Vector3(input.x, 0f, input.y).normalized;

            Vector3 camForward = cameraTransform.forward;
            Vector3 camRight = cameraTransform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            return (camRight * input.x + camForward * input.y).normalized;
        }

        private void OnAnimatorMove() {
            if (!useRootMotion || animator == null) return;

            locomotion.ApplyRootMotion(animator.deltaPosition, animator.deltaRotation);

            Vector3 movement = locomotion.GetMovementDelta(Time.deltaTime);
            Quaternion rotation = locomotion.GetRotationDelta(Time.deltaTime);

            // Layer 2 (result): let the steering variant constrain the horizontal
            // delta before it is applied. Grounded only; vertical (gravity/jump)
            // passes through untouched. Soft variants pass through, hard clamps.
            if (steering != null && isGrounded) {
                Vector3 horizontal = new Vector3(movement.x, 0f, movement.z);
                horizontal = steering.ConstrainMovement(horizontal);
                movement = new Vector3(horizontal.x, movement.y, horizontal.z);
            }

            if (showDebugLogs && movement.sqrMagnitude > 0.0001f) {
                Debug.Log($"[HumanoidMotor] RootMotion: {animator.deltaPosition}, Final: {movement}");
            }

            controller.Move(movement);
            transform.rotation *= rotation;
        }

        private void ApplyCalculatedMovement() {
            float speed = locomotion.CurrentSpeed;
            Vector3 horizontalMovement = currentWorldDirection * speed * Time.deltaTime;
            Vector3 verticalMovement = new Vector3(0f, locomotion.VerticalVelocity * Time.deltaTime, 0f);

            Vector3 movement = horizontalMovement + verticalMovement;

            controller.Move(movement);

            if (currentWorldDirection.sqrMagnitude > 0.01f) {
                Quaternion targetRotation = Quaternion.LookRotation(currentWorldDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, calculatedRotationSpeed * Time.deltaTime);
            }
        }

        private void DetectGround() {
            // Use both CharacterController.isGrounded and sphere check for reliability
            Vector3 spherePosition = transform.position + Vector3.up * groundCheckOffset;
            bool sphereCheck = Physics.CheckSphere(spherePosition, groundCheckRadius, groundLayers, QueryTriggerInteraction.Ignore);

            // CharacterController's isGrounded is true when the bottom of the controller touches a surface
            isGrounded = controller.isGrounded || sphereCheck;

            if (isGrounded && Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 0.5f, groundLayers)) {
                groundNormal = hit.normal;
            } else {
                groundNormal = Vector3.up;
            }

            locomotion.SetGrounded(isGrounded, groundNormal);
        }

        public void SetCameraTransform(Transform camera) {
            cameraTransform = camera;
        }

        private void OnDrawGizmosSelected() {
            Color color = isGrounded ? Color.green : Color.red;
            color.a = 0.5f;
            Gizmos.color = color;
            Gizmos.DrawSphere(transform.position + Vector3.up * groundCheckOffset, groundCheckRadius);
        }
    }
}
