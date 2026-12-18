using DrakiaXYZ.Waypoints.Helpers;
using EFT;
using SPT.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;

namespace DrakiaXYZ.Waypoints.Patches
{
    /// <summary>
    /// Cuts the solid event props of the raid (EventEnvironment Christmas/Khorovod scenery and both EventObject kinds)
    /// out of the custom NavMesh with carving obstacles. The bundles have no holes under these props, so without this
    /// bots path straight through them; the stock NavMesh has the holes baked in and is left alone.
    /// </summary>
    /// <remarks>
    /// Runs at <see cref="GameWorld.OnGameStarted"/>: the event props are switched before the bot init, and other mods
    /// that read the NavMesh during the loading screen still see the bundle as baked. Each obstacle sits on a child of
    /// its collider, so it stops carving when the prop is switched off or destroyed.
    /// </remarks>
    internal class EventPropCarvePatch : ModulePatch
    {
        private const string CarverName = "WaypointsEventPropCarver";

        protected override MethodBase GetTargetMethod()
        {
            return typeof(GameWorld).GetMethod(nameof(GameWorld.OnGameStarted));
        }

        [PatchPrefix]
        public static void PatchPrefix()
        {
            if (!WaypointPatch.TakeCustomNavmeshInjected() || !Settings.CarveEventProps.Value) return;

            try
            {
                int carved = Carve(out int candidates);
                Logger.LogDebug($"Carved {carved} of {candidates} event prop colliders out of the custom navmesh");
            }
            catch (Exception ex)
            {
                Logger.LogError($"{nameof(EventPropCarvePatch)}: {ex}");
            }
        }

        /// <summary>Adds a carving obstacle to every active event prop collider that blocks a walking player on the NavMesh.</summary>
        /// <param name="candidates">Active event prop colliders found, before the layer and height checks.</param>
        /// <returns>The number of obstacles added.</returns>
        internal static int Carve(out int candidates)
        {
            var colliders = new HashSet<Collider>();
            Collect<EventEnvironment>(colliders);
            Collect<EFT.EventObject>(colliders);
            Collect<EFT.Utilities.EventObject>(colliders);
            candidates = colliders.Count;
            if (colliders.Count == 0) return 0;

            if (!TryFindAgent(colliders, out NavMeshBuildSettings agent))
            {
                Logger.LogWarning($"{nameof(EventPropCarvePatch)}: no NavMesh agent type has a mesh under the event props, nothing carved");
                return 0;
            }

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
            int blockingLayers = LayersMaskController.PlayerStaticCollisionsMask;
            int carved = 0;
            foreach (var collider in colliders)
            {
                if (collider.isTrigger || (blockingLayers & (1 << collider.gameObject.layer)) == 0) continue;
                if (!TryGetLocalBox(collider, out Vector3 center, out Vector3 size)) continue;

                var bounds = collider.bounds;
                if (!NavMesh.SamplePosition(Bottom(bounds), out NavMeshHit hit, agent.agentHeight, filter)) continue;

                // Low props are stepped over and props above head height are walked under, so neither may cut the mesh
                float ground = hit.position.y;
                if (bounds.max.y <= ground + agent.agentClimb || bounds.min.y >= ground + agent.agentHeight) continue;

                AddObstacle(collider.transform, center, size);
                carved++;
            }

            return carved;
        }

        /// <summary>Adds the enabled colliders of every active <typeparamref name="T"/> subtree to the set.</summary>
        private static void Collect<T>(HashSet<Collider> into) where T : Component
        {
            var found = new List<Collider>();
            foreach (var root in UnityEngine.Object.FindObjectsOfType<T>())
            {
                root.GetComponentsInChildren(false, found);
                foreach (var collider in found)
                {
                    if (collider.enabled) into.Add(collider);
                }
            }
        }

        /// <summary>Finds the agent type of the injected bundle: the first one with NavMesh under any of the props.</summary>
        private static bool TryFindAgent(HashSet<Collider> colliders, out NavMeshBuildSettings agent)
        {
            for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                var settings = NavMesh.GetSettingsByIndex(i);
                var filter = new NavMeshQueryFilter { agentTypeID = settings.agentTypeID, areaMask = NavMesh.AllAreas };
                foreach (var collider in colliders)
                {
                    if (NavMesh.SamplePosition(Bottom(collider.bounds), out _, settings.agentHeight, filter))
                    {
                        agent = settings;
                        return true;
                    }
                }
            }

            agent = default;
            return false;
        }

        private static Vector3 Bottom(Bounds bounds)
        {
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        /// <summary>The collider's box in its own transform space, so a rotated or scaled prop gets a matching obstacle.</summary>
        private static bool TryGetLocalBox(Collider collider, out Vector3 center, out Vector3 size)
        {
            switch (collider)
            {
                case BoxCollider box:
                    center = box.center;
                    size = box.size;
                    return true;
                case SphereCollider sphere:
                    center = sphere.center;
                    size = Vector3.one * (2f * sphere.radius);
                    return true;
                case CapsuleCollider capsule:
                    center = capsule.center;
                    size = Vector3.one * (2f * capsule.radius);
                    size[capsule.direction] = Mathf.Max(capsule.height, 2f * capsule.radius);
                    return true;
                case MeshCollider mesh when mesh.sharedMesh != null:
                    center = mesh.sharedMesh.bounds.center;
                    size = mesh.sharedMesh.bounds.size;
                    return true;
                default:
                    center = size = default;
                    return false;
            }
        }

        private static void AddObstacle(Transform parent, Vector3 center, Vector3 size)
        {
            // A child keeps the prop's own components untouched and allows one obstacle per collider on objects with several
            var carver = new GameObject(CarverName);
            carver.transform.SetParent(parent, false);

            var obstacle = carver.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = center;
            obstacle.size = size;
            obstacle.carveOnlyStationary = true;
            obstacle.carvingTimeToStationary = 0f;
            obstacle.carving = true;
        }
    }
}
