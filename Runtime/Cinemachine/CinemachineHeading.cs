using Unity.Cinemachine;
using UnityEngine;

namespace Majinfwork.Character.Cinemachine {

    /// <summary>HeadingBasis sources for Cinemachine setups.</summary>
    public static class CinemachineHeading {

        /// <summary>Heading from a vcam's own state — stable during brain blends.</summary>
        public static HeadingBasis FromCamera(CinemachineVirtualCameraBase vcam) {
            if (vcam == null) return HeadingBasis.World;
            return HeadingBasis.FromForward(vcam.State.GetFinalOrientation() * Vector3.forward);
        }

        /// <summary>Heading from the brain's blended output (what the player sees).</summary>
        public static HeadingBasis FromBrain(CinemachineBrain brain) {
            if (brain == null) return HeadingBasis.World;
            return HeadingBasis.FromForward(brain.transform.forward);
        }
    }
}
