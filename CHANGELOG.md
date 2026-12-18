# Changelog

## 1.10.0

This release continues DrakiaXYZ-Waypoints 1.9.0 for SPT 4.1. The plugin GUID (`xyz.drakia.waypoints`) and the navmesh bundles are unchanged, so it replaces 1.9.0 in place and still satisfies mods that require Waypoints 1.9.0 or later, such as QuestingBots.

### Bots path around the Christmas event props

While the Christmas event decorations are on (trees, stalls, snowmen, trucks, trailers), the custom navmesh had no holes under them, so bots tried to walk straight through. At raid start, Waypoints now cuts every solid event prop out of the custom navmesh:

- **Which props**: those under the game's event scenery (`EventEnvironment`) and event objects (`EventObject`) that are switched on in this raid and that a player can't walk through or step over.
- **When**: only when the custom navmesh is in use. The game's own navmesh already has these holes.
- **Setting**: `General/CarveEventProps`, on by default. A change applies from the next raid.

### Door obstacles no longer cost frame time while idle

Waypoints 1.9.0 left a navmesh obstacle enabled on every unlocked door even though it cut nothing, and Unity updated each of those obstacles every frame. Door, switch-door and exfil-door obstacles are now enabled only while they actually block the navmesh: locked doors, shut switch doors and closed exfil doors still block bots as before.
