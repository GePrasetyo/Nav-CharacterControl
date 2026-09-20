using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Horizontal reference frame that maps stick input to a world heading.
    /// Plain value snapshot — holds no Transform/camera reference.
    /// </summary>
    public readonly struct HeadingBasis {

        /// <summary>Normalized, horizontal (y == 0).</summary>
        public readonly Vector3 Forward;

        /// <summary>Normalized, horizontal, perpendicular to Forward.</summary>
        public readonly Vector3 Right;

        private HeadingBasis(Vector3 forward, Vector3 right) {
            Forward = forward;
            Right = right;
        }

        /// <summary>World axes. Use when there is no view (AI, top-down, tests).</summary>
        public static readonly HeadingBasis World = new(Vector3.forward, Vector3.right);

        /// <summary>
        /// Flatten a world forward onto XZ. Degenerate input (straight up/down)
        /// falls back to World.
        /// </summary>
        public static HeadingBasis FromForward(Vector3 forward) {
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) return World;
            forward.Normalize();
            return new HeadingBasis(forward, Vector3.Cross(Vector3.up, forward));
        }

        /// <summary>Stick → normalized world heading. Zero when the stick is idle.</summary>
        public Vector3 Resolve(Vector2 stick) {
            if (stick.sqrMagnitude < 0.01f) return Vector3.zero;
            return (Right * stick.x + Forward * stick.y).normalized;
        }
    }
}
