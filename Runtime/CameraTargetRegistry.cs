using System;
using System.Collections.Generic;
using UnityEngine;

namespace Majinfwork.Character {

    /// <summary>
    /// Publishes per-player follow targets from runtime-spawned characters to
    /// author-time camera systems. State + event: query current, then subscribe.
    /// </summary>
    public static class CameraTargetRegistry {
        private static readonly Dictionary<int, Transform> targets = new();

        /// <summary>Raised on register/unregister. Transform is null when a target withdraws.</summary>
        public static event Action<int, Transform> TargetChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() {
            targets.Clear();
            TargetChanged = null;
        }

        public static void Register(int playerIndex, Transform target) {
            // Debug.isDebugBuild covers editor + development builds; DEVELOPMENT_BUILD is deprecated in Unity 6.6.
            if (Debug.isDebugBuild && targets.TryGetValue(playerIndex, out var existing) && existing != null && existing != target) {
                Debug.LogWarning($"[CameraTargetRegistry] Player {playerIndex} target replaced: {existing.name} -> {(target != null ? target.name : "null")}");
            }
            targets[playerIndex] = target;
            TargetChanged?.Invoke(playerIndex, target);
        }

        /// <summary>Removes only if this transform is still the registered one.</summary>
        public static void Unregister(int playerIndex, Transform target) {
            if (targets.TryGetValue(playerIndex, out var current) && current == target) {
                targets.Remove(playerIndex);
                TargetChanged?.Invoke(playerIndex, null);
            }
        }

        public static bool TryGet(int playerIndex, out Transform target) {
            return targets.TryGetValue(playerIndex, out target) && target != null;
        }
    }
}
