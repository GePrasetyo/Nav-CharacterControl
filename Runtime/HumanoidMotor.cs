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

        [Header("Physics")]
        [SerializeField] private float gravity = -15f;
        [Tooltip("Rotation speed for calculated (non-root-motion) movement")]
        [SerializeField] private float calculatedRotationSpeed = 10f;

        [Header("Movement Rules")]
        [Tooltip("Movement rules applied in order, right after input (e.g. SoftSteeringAssist). Each transforms the intended heading/speed before the animation. Assist only — use colliders to hard-stop.")]
        [SerializeField] private MovementRule[] rules;

        [Header("Abilities")]
        [Tooltip("Optional locomotion abilities (jump, parkour…), ticked each frame in order. Each is a self-contained feature component; order = priority when an exclusive ability takes over.")]
        [SerializeField] private LocomotionAbility[] abilities;

        [Header("Debug")]
        [SerializeField] private bool showDebugLogs = false;

        // Components
        private CharacterController controller;

        // Runtime state
        private MovementIntent moveIntent;
        private bool isGrounded;
        private Vector3 currentWorldDirection;
        private bool jumpRequested;

        public HumanoidLocomotion Locomotion => locomotion;
        public bool IsGrounded => isGrounded;
        public bool IsSprinting => locomotion.IsSprinting;
        public float CurrentSpeed => locomotion.CurrentSpeed;
        public Animator Animator => animator;
        public float Gravity => gravity;

        private void Awake() {
            controller = GetComponent<CharacterController>();
        }

        private void Start() {
            locomotion.Initialize(animator, transform);

            if (abilities != null) {
                for (int i = 0; i < abilities.Length; i++) {
                    if (abilities[i] != null) abilities[i].Initialize(this);
                }
            }

            if (showDebugLogs) {
                Debug.Log($"[HumanoidMotor] Animator: {(animator != null ? "OK" : "MISSING")}");
                Debug.Log($"[HumanoidMotor] CharacterController: {(controller != null ? "OK" : "MISSING")}");
                Debug.Log($"[HumanoidMotor] Movement rules: {(rules != null ? rules.Length : 0)}");
                Debug.Log($"[HumanoidMotor] Mode: {(useRootMotion ? "Root Motion" : "Calculated")}");
                if (animator != null) {
                    Debug.Log($"[HumanoidMotor] Animator.applyRootMotion: {animator.applyRootMotion}");
                }
            }
        }

        /// <summary>
        /// World-space movement intent (resolve stick input via HeadingBasis first).
        /// Latches — pass a zero direction to stop. Magnitude 0..1 drives target speed.
        /// </summary>
        public void SetMoveIntent(Vector3 worldDirection, float magnitude) {
            worldDirection.y = 0f;
            moveIntent.Direction = worldDirection.sqrMagnitude > 1e-6f ? worldDirection.normalized : Vector3.zero;
            moveIntent.Magnitude = Mathf.Clamp01(magnitude);
        }

        /// <summary>Request a jump. A JumpModule ability consumes it on the next tick.</summary>
        public void Jump() {
            jumpRequested = true;
        }

        /// <summary>Consume a pending jump request. Returns true once per request.</summary>
        public bool ConsumeJumpRequest() {
            if (!jumpRequested) return false;
            jumpRequested = false;
            return true;
        }

        public void SetSprinting(bool sprinting) {
            locomotion.SetSprinting(sprinting);
        }

        private void Update() {
            DetectGround();
            locomotion.ApplyGravity(gravity, Time.deltaTime);

            // Ability layer (jump, parkour…): ticked right after the physics update.
            // A non-exclusive ability (jump) applies an impulse and returns false so
            // normal locomotion continues; an exclusive one (parkour) returns true to
            // take over movement for the frame, suppressing input-driven locomotion.
            bool abilityDriving = false;
            if (abilities != null) {
                LocomotionContext actx = new LocomotionContext(this, animator, transform, isGrounded, locomotion.CurrentSpeed, Time.deltaTime);
                for (int i = 0; i < abilities.Length; i++) {
                    if (abilities[i] != null && abilities[i].isActiveAndEnabled && abilities[i].Tick(in actx)) {
                        abilityDriving = true;
                    }
                }
            }
            if (abilityDriving) return; // exclusive ability owns movement this frame

            // Movement rule chain (applied early, right after input): each rule
            // transforms the intent (heading/speed) before it drives the animation.
            // Grounded + moving only.
            MovementIntent intent = moveIntent;
            if (rules != null && isGrounded && intent.Direction.sqrMagnitude > 0.01f) {
                MovementContext ctx = new MovementContext(transform, transform.position, isGrounded, locomotion.CurrentSpeed);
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

        private void OnDrawGizmosSelected() {
            Color color = isGrounded ? Color.green : Color.red;
            color.a = 0.5f;
            Gizmos.color = color;
            Gizmos.DrawSphere(transform.position + Vector3.up * groundCheckOffset, groundCheckRadius);
        }
    }
}
