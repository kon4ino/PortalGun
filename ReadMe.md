# PortalGun

Portal gun for Hollow Knight. Put a blue and an orange portal on any wall, floor or ceiling and go through them. You keep your speed.

## Features

- The gun replaces your nail attack. Each shot puts the current color on the surface you hit.
- You come out as fast as you went in, turned to face out of the exit portal. Drop into a floor portal from high up and you'll get launched out of a wall.
- Crystal Heart keeps going through wall portals. Desolate Dive keeps going too, unless you come out of a floor portal, which stops it and bounces you up.
- With Cross-Scene Portals on, portals stay where you left them when you change rooms, and a pair can connect two different rooms.
- Enemies go through portals, big ones and wall crawlers included. If you send one to another room, it shows up when you get there and stays there until it dies, with the health it had.
- An enemy that leaves an arena through a portal counts as killed, so the gates still open. A boss that leaves its arena dies offscreen a few seconds later.
- Vengeful Spirit, Shade Soul, flukes, Elegy beams and enemy projectiles go through portals too.
- Multiplayer through the PortalGun.HKMP addon, see below.

## Requirements

- Hollow Knight Modding API
- Satchel

Both can be installed through Lumafly.

## Controls

| Action | Default key |
|---|---|
| Fire | Attack |
| Switch between nail and gun | `R` |
| Switch portal color | `D` |
| Portal immunity (stop going into portals) | `H` |

Nail arts and the Dream Nail don't work while the gun is out. Keys can be changed in the mod menu.

## Settings

| Setting | Default | What it does |
|---|---|---|
| Sound Volume | 50 | Gun and portal volume |
| Beam Distance | 50 | How far the gun's beam reaches, from 0 to 999 |
| Cross-Scene Portals | On | Portals stay when you change rooms and can link two rooms |
| Instant Teleport | On | No screen fade when a portal takes you to another room |
| Boss Teleport | On | Bosses can go through portals |
| Beam Teleports Mobs | Off | An enemy hit by the gun's beam is sent straight to the other portal |
| Remember Moved Mobs | On | Enemies you send to another room stay there until they die. Bosses too, if Boss Teleport is on |
| Remove From Home Room | Off | A moved enemy no longer shows up in the room it came from. Needs Remember Moved Mobs |
| Reset On Bench | Off | Sitting on a bench sends all moved enemies back home. Needs Remember Moved Mobs |
| On dangerous surfaces | Off | Lets you put portals on spikes, acid and other things that hurt |
| Private Portals | Off | HKMP, host only: players can only use their own portals |

**Reset To Defaults** at the bottom of the menu puts every setting and key back to its default.

## Multiplayer

Install PortalGun.HKMP to play with HKMP. Everyone needs PortalGun, HKMP and the addon, same versions.

You see other players' portals and guns, and everyone gets their own colors. Anyone can use anyone's portals, unless the host turns on Private Portals. Enemies and projectiles use all portals either way. People who join late see the portals that are already there.

Host from inside the game. The standalone HKMP server doesn't work with it.

## Known issues

- Projectiles don't go through a portal if its pair is in another room.
- A spell fired into a portal at point-blank range can hit the wall first.
- A boss sent to another room often just stands there, because it's lost its arena.
- Remembered enemies reset their behaviour when you come back, and they're all forgotten when you quit to the menu.
- Remove From Home Room doesn't catch enemies the game spawns later, like arena waves.
- A remembered boss drops no Geo when you kill it again.
- In multiplayer, enemy memory isn't shared. Only the player who moved an enemy sees it remembered.
- In multiplayer, a pair split across two rooms only works for the player who placed it.

## Credits

Made by **ino_ (kon4ino)**.
