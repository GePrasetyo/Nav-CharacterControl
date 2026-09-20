using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Jump ability. Consumes a jump request from the motor and, if grounded, applies a
    /// vertical impulse, carries ground speed into the air as horizontal momentum, and
    /// fires the animator's jump trigger. Non-exclusive: normal air control continues.
    ///
    /// This is the proof of the ability system — jump used to live inside
    /// HumanoidLocomotion; now it is one attachable component owning its own policy
    /// (height, trigger name, and later: coyote time, double-jump, charged jump).
    /// Core locomotion keeps only the shared physics state (velocity + gravity).
    /// </summary>
    public class JumpModule : LocomotionAbility {

        [Header("Jump")]
        [Tooltip("Peak jump height in metres (impulse = sqrt(2 * gravity * height))")]
        [SerializeField] private float jumpHeight = 1.2f;
        [Tooltip("Animator trigger fired on jump")]
        [SerializeField] private string jumpTrigger = "Jump";

        private int jumpTriggerHash;

        public override void Initialize(HumanoidMotor motor) {
            jumpTriggerHash = Animator.StringToHash(jumpTrigger);
        }

        public override bool Tick(in LocomotionContext ctx) {
            // Only act on the frame a jump was requested, and only from the ground.
            if (!ctx.Motor.ConsumeJumpRequest()) return false;
            if (!ctx.IsGrounded) return false;

            var loco = ctx.Motor.Locomotion;

            // Carry current ground speed into the air as momentum.
            if (ctx.CurrentSpeed > 0.1f) {
                loco.SetHorizontalMomentum(ctx.Transform.forward * ctx.CurrentSpeed);
            }

            // v = sqrt(2 * g * h) using the motor's gravity, so height is accurate.
            float g = Mathf.Abs(ctx.Motor.Gravity);
            loco.SetVerticalVelocity(Mathf.Sqrt(jumpHeight * 2f * g));

            if (ctx.Animator != null) {
                ctx.Animator.SetTrigger(jumpTriggerHash);
            }

            return false; // jump is not an exclusive takeover — air control continues
        }
    }
}
