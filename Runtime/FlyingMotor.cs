using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Motor specifically designed for flying characters (drones, etc.).
    /// Uses direct transform manipulation for simple 3D movement.
    /// </summary>
    public class FlyingMotor : MonoBehaviour {

        [Header("Locomotion")]
        [SerializeField] private DroneLocomotion locomotion = new();

        // Runtime state
        private Vector3 worldIntent;

        public DroneLocomotion Locomotion => locomotion;
        public Vector3 Velocity => locomotion.GetVelocity();
        public float SpeedRatio => locomotion.GetSpeedRatio();

        /// <summary>World-space movement intent. Latches — pass zero to stop.</summary>
        public void SetMoveIntent(Vector3 worldMove) {
            worldIntent = worldMove;
        }

        /// <summary>Vertical (world Y) component of the intent.</summary>
        public void SetVerticalIntent(float vertical) {
            worldIntent.y = vertical;
        }

        private void Update() {
            locomotion.SetMoveIntent(worldIntent);

            Vector3 movement = locomotion.GetMovementDelta(Time.deltaTime);
            Quaternion rotation = locomotion.GetRotationDelta(Time.deltaTime);

            transform.position += movement;
            transform.rotation *= rotation;
        }
    }
}
