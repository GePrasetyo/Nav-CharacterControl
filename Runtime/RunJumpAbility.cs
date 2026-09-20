using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Root-motion running jump. When grounded at running speed and a jump is requested,
    /// takes exclusive control: the leap clip's root motion (including its Y arc) drives
    /// the CharacterController verbatim while code gravity/momentum are suspended.
    ///
    /// Order this BEFORE JumpModule in the motor's Abilities array — it checks its
    /// conditions first and only consumes the jump request when it acts, so standing
    /// and walking jumps fall through to JumpModule unchanged.
    /// </summary>
    public class RunJumpAbility : LocomotionAbility {

        [Header("Run Jump")]
        [Tooltip("Minimum current speed to trigger the running leap (below this, JumpModule handles the jump)")]
        [SerializeField] private float minSpeed = 3f;
        [Tooltip("Animator state playing the leap clip (root motion, exits via its own exit-time)")]
        [SerializeField] private string stateName = "RunningJumpStart";
        [Tooltip("Crossfade into the leap state (seconds)")]
        [SerializeField] private float enterBlend = 0.05f;
        [Tooltip("Failsafe: force-release control after this long (seconds)")]
        [SerializeField] private float maxDuration = 3f;

        private int stateHash;
        private bool active;
        private float activeTime;
        private Vector3 prevPosition;
        private Vector3 lastVelocity;

        public override bool IsExclusive => true;

        public override void Initialize(HumanoidMotor motor) {
            stateHash = Animator.StringToHash(stateName);
        }

        public override bool Tick(in LocomotionContext ctx) {
            if (!active) {
                // Check conditions BEFORE consuming, so declined requests fall through.
                if (!ctx.IsGrounded || ctx.CurrentSpeed < minSpeed || ctx.Animator == null) return false;
                if (!ctx.Motor.ConsumeJumpRequest()) return false;
                Begin(in ctx);
                return true;
            }

            // Eat presses mid-leap so JumpModule can't fire a code impulse during the takeover.
            ctx.Motor.ConsumeJumpRequest();

            activeTime += ctx.DeltaTime;
            if (ctx.DeltaTime > 0.0001f) {
                lastVelocity = (ctx.Transform.position - prevPosition) / ctx.DeltaTime;
            }
            prevPosition = ctx.Transform.position;

            // Done when the animator has left the leap state (its exit-time transition
            // completed) or the failsafe expires.
            if (!InLeapState(ctx.Animator) || activeTime > maxDuration) {
                End(in ctx);
                return false;
            }
            return true;
        }

        private void Begin(in LocomotionContext ctx) {
            active = true;
            activeTime = 0f;
            prevPosition = ctx.Transform.position;
            lastVelocity = Vector3.zero;
            ctx.Motor.Locomotion.SetRootMotionOverride(true);
            ctx.Animator.CrossFadeInFixedTime(stateHash, enterBlend);
        }

        private void End(in LocomotionContext ctx) {
            active = false;
            HumanoidLocomotion loco = ctx.Motor.Locomotion;
            loco.SetRootMotionOverride(false);
            if (ctx.IsGrounded) {
                loco.SetVerticalVelocity(-2f); // re-engage ground stick
            } else {
                // Leap ended over a ledge: hand the clip's momentum to freefall physics.
                loco.SetHorizontalMomentum(new Vector3(lastVelocity.x, 0f, lastVelocity.z));
                loco.SetVerticalVelocity(lastVelocity.y);
            }
        }

        private bool InLeapState(Animator animator) {
            if (animator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash) return true;
            return animator.IsInTransition(0)
                && animator.GetNextAnimatorStateInfo(0).shortNameHash == stateHash;
        }
    }
}
