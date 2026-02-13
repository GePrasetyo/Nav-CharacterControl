using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Motor specifically designed for flying characters (drones, etc.).
    /// Uses direct transform manipulation for simple 3D movement.
    /// </summary>
    public class FlyingMotor : MonoBehaviour {

        [Header("Locomotion")]
        [SerializeField] private DroneLocomotion locomotion = new();

        [Header("Components")]
        [SerializeField] private Transform cameraTransform;

        // Runtime state
        private Vector3 inputAxis;

        public DroneLocomotion Locomotion => locomotion;
        public Vector3 Velocity => locomotion.GetVelocity();
        public float SpeedRatio => locomotion.GetSpeedRatio();

        public void SetInput(Vector3 input) {
            inputAxis = input;
        }

        public void SetInput(Vector2 input) {
            inputAxis.x = input.x;
            inputAxis.z = input.y;
        }

        public void SetVerticalInput(float vertical) {
            inputAxis.y = vertical;
        }

        private void Update() {
            locomotion.ProcessInput(inputAxis, cameraTransform);

            Vector3 movement = locomotion.GetMovementDelta(Time.deltaTime);
            Quaternion rotation = locomotion.GetRotationDelta(Time.deltaTime);

            transform.position += movement;
            transform.rotation *= rotation;
        }

        public void SetCameraTransform(Transform camera) {
            cameraTransform = camera;
        }
    }
}
