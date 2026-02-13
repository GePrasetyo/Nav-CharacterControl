using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Locomotion receives root motion data from Animator.
    /// Implement this interface for animation-driven movement.
    /// </summary>
    public interface IRootMotionReceiver {
        void ApplyRootMotion(Vector3 deltaPosition, Quaternion deltaRotation);
    }

    /// <summary>
    /// Locomotion responds to ground state changes.
    /// Implement for grounded character types.
    /// </summary>
    public interface IGroundable {
        void SetGrounded(bool isGrounded, Vector3 groundNormal);
    }

    /// <summary>
    /// Locomotion can perform jump action.
    /// </summary>
    public interface IJumpable {
        void Jump();
    }

    /// <summary>
    /// Locomotion has vertical velocity affected by gravity.
    /// </summary>
    public interface IGravityAffected {
        float VerticalVelocity { get; }
        void ApplyGravity(float gravity, float deltaTime);
        void SetVerticalVelocity(float velocity);
    }

    /// <summary>
    /// Locomotion supports sprint toggle.
    /// </summary>
    public interface ISprintable {
        bool IsSprinting { get; }
        void SetSprinting(bool sprinting);
    }

    /// <summary>
    /// Locomotion supports crouch toggle.
    /// </summary>
    public interface ICrouchable {
        bool IsCrouching { get; }
        void SetCrouching(bool crouching);
    }
}
