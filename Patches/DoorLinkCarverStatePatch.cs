using SPT.Reflection.Patching;
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;

namespace DrakiaXYZ.Waypoints.Patches
{
    internal static class DoorLinkCarverState
    {
        private static readonly HashSet<NavMeshDoorLink> ArmedLinks = new HashSet<NavMeshDoorLink>();

        internal static void Reset()
        {
            ArmedLinks.Clear();
        }

        internal static void TrackLink(NavMeshDoorLink link)
        {
            if (link == null) return;

            // Closed carvers are left to DoorLinkPatch/DoorLinkStateChangePatch; other mods (e.g. ORBIT)
            // toggle Carver_Closed.carving alone and rely on its enabled state persisting.
            if (link.Carver_Opened != null && link.Carver_Breached != null &&
                link.Carver_Opened.enabled && link.Carver_Breached.enabled)
            {
                ArmedLinks.Add(link);
            }

            // Armed EFT carvers are enabled only while carving; un-armed links keep vanilla state.
            SynchronizeArmedCarvers(link);
        }

        internal static void EnableArmedCarvers(NavMeshDoorLink link)
        {
            if (link == null || !ArmedLinks.Contains(link)) return;

            if (link.Carver_Opened != null) link.Carver_Opened.enabled = true;
            if (link.Carver_Breached != null) link.Carver_Breached.enabled = true;
        }

        internal static void SynchronizeArmedCarvers(NavMeshDoorLink link)
        {
            if (link == null || !ArmedLinks.Contains(link)) return;

            if (link.Carver_Opened != null) link.Carver_Opened.enabled = link.Carver_Opened.carving;
            if (link.Carver_Breached != null) link.Carver_Breached.enabled = link.Carver_Breached.carving;
        }

    }

    internal class DoorLinkCarvePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(NavMeshDoorLink), nameof(NavMeshDoorLink.Carve));
        }

        [PatchPostfix]
        public static void PatchPostfix(NavMeshDoorLink __instance)
        {
            DoorLinkCarverState.EnableArmedCarvers(__instance);
        }
    }

    internal class DoorLinkCarveOffPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(NavMeshDoorLink), nameof(NavMeshDoorLink.CarveOff));
        }

        [PatchPostfix]
        public static void PatchPostfix(NavMeshDoorLink __instance)
        {
            DoorLinkCarverState.SynchronizeArmedCarvers(__instance);
        }
    }
}
