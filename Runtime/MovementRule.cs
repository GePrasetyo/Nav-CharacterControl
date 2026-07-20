using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// What the player wants this frame. Movement rules transform this as it flows
    /// down the rule chain, before the animation runs.
    /// </summary>
    public struct MovementIntent {
        /// <summary>World-space, horizontal, normalized heading (or zero when idle).</summary>
        public Vector3 Direction;
        /// <summary>Desired input magnitude 0..1 (drives the target speed).</summary>
        public float Magnitude;
    }

    /// <summary>
    /// Read-only state a movement rule needs to make a decision. Passed by 'in' so
    /// no copy is made per rule.
    /// </summary>
    public readonly struct MovementContext {
        public readonly Transform Transform;
        public readonly Vector3 Position;
        public readonly bool IsGrounded;
        public readonly float CurrentSpeed;
        public readonly Vector2 RawInput;

        public MovementContext(Transform transform, Vector3 position, bool isGrounded, float currentSpeed, Vector2 rawInput) {
            Transform = transform;
            Position = position;
            IsGrounded = isGrounded;
            CurrentSpeed = currentSpeed;
            RawInput = rawInput;
        }
    }

    /// <summary>
    /// A movement rule — applied to the player's intent right after input, before the
    /// animation. Rules run in order (a chain); each transforms the intent (heading
    /// and/or speed). This is an ASSIST layer — use physics colliders to hard-stop.
    ///
    /// Attach rule components to the character and list them, in order, on the motor's
    /// Movement Rules array. Derive from <see cref="NavMeshMovementRule"/> instead if
    /// the rule needs NavMesh sampling.
    /// </summary>
    public abstract class MovementRule : MonoBehaviour {
        /// <summary>Transform the intent and return it. Read state from <paramref name="ctx"/>.</summary>
        public abstract MovementIntent Apply(MovementIntent intent, in MovementContext ctx);
    }
}
