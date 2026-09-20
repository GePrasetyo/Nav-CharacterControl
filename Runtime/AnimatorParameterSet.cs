using System;
using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Type-safe animator parameter container.
    /// Uses cached hash IDs for performance.
    /// </summary>
    [Serializable]
    public class AnimatorParameterSet {
        [SerializeField] private string speed = "Speed";
        [SerializeField] private string motionSpeed = "MotionSpeed";
        [SerializeField] private string grounded = "Grounded";
        [SerializeField] private string jump = "Jump";
        [SerializeField] private string freeFall = "FreeFall";

        // Cached hash IDs - computed once on first access
        private int? speedHash;
        private int? motionSpeedHash;
        private int? groundedHash;
        private int? jumpHash;
        private int? freeFallHash;

        public int Speed => speedHash ??= Animator.StringToHash(speed);
        public int MotionSpeed => motionSpeedHash ??= Animator.StringToHash(motionSpeed);
        public int Grounded => groundedHash ??= Animator.StringToHash(grounded);
        public int Jump => jumpHash ??= Animator.StringToHash(jump);
        public int FreeFall => freeFallHash ??= Animator.StringToHash(freeFall);

        /// <summary>
        /// Clear cached hashes. Call if parameter names change at runtime.
        /// </summary>
        public void ClearCache() {
            speedHash = null;
            motionSpeedHash = null;
            groundedHash = null;
            jumpHash = null;
            freeFallHash = null;
        }
    }
}
