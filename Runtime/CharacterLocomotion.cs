using System;
using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Base abstraction for character locomotion.
    /// Handles movement calculation only - follows Single Responsibility Principle.
    /// </summary>
    [Serializable]
    public abstract class CharacterLocomotion {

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
