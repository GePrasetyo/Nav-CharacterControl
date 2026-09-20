using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Marks the transform a camera should track on this character. Place on a child
    /// (e.g. chest height). Registers on enable — pooled and per-level characters
    /// rebind automatically.
    /// </summary>
    [DisallowMultipleComponent]
    public class CameraTarget : MonoBehaviour {
        [SerializeField] private int playerIndex = 0;
        [Tooltip("Transform the camera tracks. Defaults to this object.")]
        [SerializeField] private Transform target;

        public int PlayerIndex => playerIndex;
        public Transform Target => target != null ? target : transform;

        private Transform registered; // unregister exactly what was registered

        private void Reset() {
            target = transform;
        }

        private void OnEnable() {
            registered = Target;
            CameraTargetRegistry.Register(playerIndex, registered);
        }

        private void OnDisable() {
            CameraTargetRegistry.Unregister(playerIndex, registered);
            registered = null;
        }
    }
}
