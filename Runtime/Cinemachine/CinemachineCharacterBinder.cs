using Unity.Cinemachine;
using UnityEngine;

namespace Majinfwork.Character.Cinemachine {

    /// <summary>
    /// Binds a scene-authored Cinemachine camera to a runtime-spawned character
    /// published through CameraTargetRegistry. Put it next to the CinemachineCamera.
    /// </summary>
    [DisallowMultipleComponent]
    public class CinemachineCharacterBinder : MonoBehaviour {
        [SerializeField] private CinemachineVirtualCameraBase cinemachineCamera;
        [SerializeField] private int playerIndex = 0;
        [SerializeField] private bool bindFollow = true;
        [SerializeField] private bool bindLookAt = false;
        [Tooltip("Skip damping on the first bind so the camera starts framed instead of gliding in.")]
        [SerializeField] private bool snapOnFirstBind = true;

        private bool hasBound;

        private void Reset() {
            cinemachineCamera = GetComponent<CinemachineVirtualCameraBase>(); // edit-time auto-fill
        }

        private void OnEnable() {
            if (cinemachineCamera == null) {
                cinemachineCamera = GetComponent<CinemachineVirtualCameraBase>(); // one-time cache; covers a serialized ref lost to a missing-script reload
            }
            // Debug.isDebugBuild covers editor + development builds; DEVELOPMENT_BUILD is deprecated in Unity 6.6.
            if (Debug.isDebugBuild && cinemachineCamera == null) {
                Debug.LogWarning("[CinemachineCharacterBinder] No CinemachineCamera assigned and none on this GameObject — binder is inert.", this);
            }
            CameraTargetRegistry.TargetChanged += OnTargetChanged;
            if (CameraTargetRegistry.TryGet(playerIndex, out Transform target)) {
                Bind(target);
            }
        }

        private void OnDisable() {
            CameraTargetRegistry.TargetChanged -= OnTargetChanged;
        }

        private void OnTargetChanged(int index, Transform target) {
            if (index != playerIndex) return;
            Bind(target);
        }

        private void Bind(Transform target) {
            if (cinemachineCamera == null) return;

            if (bindFollow) cinemachineCamera.Follow = target;
            if (bindLookAt) cinemachineCamera.LookAt = target;

            if (target == null) {
                hasBound = false; // target withdrew — next appearance snaps (respawns must not glide)
                return;
            }

            if (snapOnFirstBind && !hasBound) {
                cinemachineCamera.PreviousStateIsValid = false; // no damping this frame
                hasBound = true;
            }
        }
    }
}
