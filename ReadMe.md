# PortalGun

A portal gun for Hollow Knight. Shoot a blue and an orange portal onto any wall, floor or ceiling and travel between them, keeping your momentum.

## Features

- **Two linked portals.** The portal gun replaces the nail attack. Each shot places the current portal color on the surface it hits.
- **Momentum.** You exit with the speed you entered with, turned to match the exit portal. Fall into a floor portal from high up and get flung out of a wall.
- **Abilities work through portals.** Crystal Heart carries on through wall portals, and Desolate Dive keeps going unless you come out of a floor portal. Exiting a floor portal stops either one cleanly and pops you upward.
- **Cross-room portals.** Optionally, portals stay where you left them when you change rooms. Walking into a portal whose pair is in another room takes you there.
- **Enemies use portals too.** Any enemy that touches a portal is teleported, including large and wall-crawling ones. Enemies sent to another room wait until you load that room.
- **Arenas and bosses.** An enemy that leaves an arena through a portal counts as killed, so arena gates still open. A boss that leaves its arena is defeated a few seconds later, and its death is hidden.
- **Projectiles.** Vengeful Spirit, Shade Soul, Flukenest flukes, Grubberfly's Elegy beams and enemy projectiles pass through portals and keep their direction. Spells can fly straight up or down out of floor and ceiling portals.
- **Sound and visuals.** Animated portals, ambient hum and particles when something passes through.
- **Multiplayer.** Works with HKMP through the **PortalGun.HKMP** addon. See [Multiplayer](#multiplayer) below.

## Controls

| Action | Default key |
|---|---|
| Fire the portal gun | Attack |
| Swap between nail and portal gun | `R` |
| Swap portal color | `D` |
| Toggle portal immunity (you stop entering portals) | `H` |

While the gun is out, nail arts and the Dream Nail are disabled. Swap back to the nail to use them. All keys can be rebound in the mod menu.

## Settings

| Setting | Default | Description |
|---|---|---|
| Sound Volume | 50 | Volume of the gun and portal sounds |
| Cross-Scene Portals | Off | Portals persist across rooms and can link two different rooms |
| Instant Teleport | On | Skip the screen fade when teleporting to another room |
| Boss Teleport | On | Whether bosses can be teleported |
| Beam Teleports Mobs | Off | An enemy hit by the beam is sent straight to the other portal |
| On dangerous surfaces | Off | Allow portals on surfaces that deal damage (spikes, acid and so on) |
| Private Portals | Off | HKMP only, set by the host: players can only enter their own portals |

## Multiplayer

Install the **PortalGun.HKMP** addon to play PortalGun with HKMP. Every player needs PortalGun, HKMP and the addon, all of the same version.

- Every player sees the other players' portals in the room they are in.
- Every player gets their own pair of portal colors.
- Anyone can walk through anyone's portals. Enemies and projectiles use every portal too.
- With **Private Portals** turned on by the host, players can only enter their own portals. Enemies and projectiles still use every portal.
- Players who join later see the portals that are already placed.

The server has to be hosted from inside the game. The standalone HKMP server is not supported.

## Known limitations

- Projectiles do not travel through a portal whose pair is in another room.
- A spell fired point-blank into a portal may hit the wall before it can be teleported.
- A boss teleported to another room may stand idle there, since it no longer has its arena.
- In multiplayer, a pair whose second portal is in another room only works for the player who placed it.

## Credits

Made by **ino_ (kon4ino)**.