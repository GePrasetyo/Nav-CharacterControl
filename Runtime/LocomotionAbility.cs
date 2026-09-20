using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Read-only state an ability needs to make a decision each frame. Passed by 'in'
    /// so no copy is made per ability. Mirrors <see cref="MovementContext"/>, but for
    /// the ability layer (which may also write, via the exposed Motor/Locomotion).
    /// </summary>
    public readonly struct LocomotionContext {
        public readonly HumanoidMotor Motor;
        public readonly Animator Animator;
        public readonly Transform Transform;
        public readonly bool IsGrounded;
        public readonly float CurrentSpeed;
        public readonly float DeltaTime;

        public LocomotionContext(HumanoidMotor motor, Animator animator, Transform transform,
                                 bool isGrounded, float currentSpeed, float deltaTime) {
            Motor = motor;
            Animator = animator;
            Transform = transform;
            IsGrounded = isGrounded;
            CurrentSpeed = currentSpeed;
            DeltaTime = deltaTime;
        }
    }

    /// <summary>
    /// A locomotion ability — a self-contained, optional feature attached as a component
    /// (jump, crouch, parkour, dodge…). The motor discovers a list of these and ticks
    /// them each frame, so a new feature is one new component that touches no core file.
    ///
    /// Two shapes, distinguished by <see cref="IsExclusive"/>:
    ///  - Modifier (IsExclusive = false): coexists with normal locomotion — e.g. jump
    ///    applies an impulse, crouch caps speed. Normal move/turn continues.
    ///  - Exclusive (IsExclusive = true): takes over movement while active — e.g. parkour
    ///    plays a root-motion clip and suspends normal input. Only one may own control.
    ///
    /// Attach ability components to the character and list them on the motor's Abilities
    /// array (order = priority when several want to start the same frame).
    /// </summary>
    public abstract class LocomotionAbility : MonoBehaviour {

        /// <summary>True while this ability is exclusively driving movement (a takeover).</summary>
        public virtual bool IsExclusive => false;

        /// <summary>Called once by the motor on startup.</summary>
        public virtual void Initialize(HumanoidMotor motor) { }

        /// <summary>
        /// Run this ability for the frame. Read state from <paramref name="ctx"/>; drive
        /// the character via ctx.Motor / ctx.Motor.Locomotion. Return true if the ability
        /// is currently taking exclusive control (only meaningful when IsExclusive).
        /// </summary>
        public abstract bool Tick(in LocomotionContext ctx);
    }
}
