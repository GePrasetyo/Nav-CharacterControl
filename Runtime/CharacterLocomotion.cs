using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Base abstraction for character locomotion.
    /// Handles movement calculation only - follows Single Responsibility Principle.
    /// </summary>
    public abstract class CharacterLocomotion {

        /// <summary>
        /// Process input and update internal state.
        /// Called every frame by CharacterMotor.
        /// </summary>
        /// <param name="input">Input axis (XZ for grounded, XYZ for 3D movement)</param>
        /// <param name="cameraTransform">Camera transform for relative movement (can be null)</param>
        public abstract void ProcessInput(Vector3 input, Transform cameraTransform);

        /// <summary>
        /// Get the movement delta to apply this frame.
        /// </summary>
        public abstract Vector3 GetMovementDelta(float deltaTime);

        /// <summary>
        /// Get the rotation delta to apply this frame.
        /// </summary>
        public abstract Quaternion GetRotationDelta(float deltaTime);
    }
}
