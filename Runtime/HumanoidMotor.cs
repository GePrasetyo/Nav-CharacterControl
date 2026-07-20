using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Motor specifically designed for humanoid characters.
    /// Supports both root motion and calculated movement modes.
    /// Optionally applies a NavMesh movement rule (e.g. SoftSteeringAssist) to the
    /// intended heading right after input.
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

        [Header("Movement Rules")]
        [Tooltip("Movement rules applied in order, right after input (e.g. SoftSteeringAssist). Each transforms the intended heading/speed before the animation. Assist only — use colliders to hard-stop.")]
        [SerializeField] private MovementRule[] rules;

        [Header("Debug")]
        [SerializeField] private bool showDebugLogs = false;

        // Components
        private CharacterController controller;

        // Runtime state
        private Vector2 inputAxis;
        private bool isGrounded;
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
                Debug.Log($"[HumanoidMotor] Movement rules: {(rules != null ? rules.Length : 0)}");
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

            // Movement rule chain (applied early, right after input): each rule
            // transforms the intent (heading/speed) before it drives the animation.
            // Grounded + moving only.
            MovementIntent intent = new MovementIntent { Direction = currentWorldDirection, Magnitude = inputMagnitude };
            if (rules != null && isGrounded && currentWorldDirection.sqrMagnitude > 0.01f) {
                MovementContext ctx = new MovementContext(transform, transform.position, isGrounded, locomotion.CurrentSpeed, inputAxis);
                for (int i = 0; i < rules.Length; i++) {
                    if (rules[i] != null && rules[i].isActiveAndEnabled) {
                        intent = rules[i].Apply(intent, in ctx);
                    }
                }
            }
            currentWorldDirection = intent.Direction;

            // Pass to locomotion (handles animator params, speed calculation, etc.)
            locomotion.ProcessWorldDirection(intent.Direction, intent.Magnitude);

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

            locomotion.SetGrounded(isGrounded, Vector3.up);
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
