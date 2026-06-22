# AGENTS.md

This file provides guidance to Codex (Codex.ai/code) when working with code in this repository.

## Project Overview

Unity 6.3 LTS 3D multiplayer tank game using Mirror networking framework. Migrated from Photon Fusion to Mirror.

## Build & Development

- **Unity Version**: 6.3 LTS (6000.3.10f1)
- **Render Pipeline**: URP (Universal Render Pipeline)
- **Input System**: Unity Input System 1.18.0
- **Networking**: Mirror (latest stable)

### Key Commands

```bash
# Open project in Unity
# Unity Hub → Open → Select TankDemo folder

# Build
# File → Build Settings → Windows/Mac/Linux → Build

# ParrelSync (for multiplayer testing)
# Window → ParrelSync → Open Manager → Clone Manager → Create Clone
```

## Architecture

### Code Structure (Assets/Project/Scripts/)

```
GamePlay/
├── Tank/
│   ├── Config/          - TankConfig (ScriptableObject)
│   ├── Interface/       - ITankinput, IDamageable
│   ├── InputSystem/     - TankInputSystem (Unity Input System)
│   ├── Function/        - TankMovement, TankTurrent, TankFire, TankHealth
│   ├── TankCamera.cs    - Third-person camera with mouse orbit
│   ├── TankController.cs      - Single-player coordinator
│   └── TankNetworkController.cs - Multiplayer coordinator (Mirror)
├── Combat/
│   └── Projectile.cs    - Raycast-based projectile (NetworkBehaviour)
└── GameMode/
    ├── IGameMode.cs     - Game mode interface
    ├── FreeForAllMode.cs - Deathmatch rules/scoring/respawn
    └── GameManager.cs   - Player lifecycle/tank spawning

Presentation/UI/
└── BattleHUD.cs         - Health bar (supports network + single-player)
```

### Tank Component Architecture

Sub-components are decoupled; controllers coordinate them:

```
Input → ITankinput → Controller → TankMovement (Rigidbody)
                                → TankTurrent  (aimPoint rotation)
                                → TankFire     (projectile spawn)
                                → TankCamera   (mouse orbit + aim ray)
                                → TankHealth   (SyncVar + death event)
```

**Key Interfaces**:
- `ITankinput` — Throttle, Steer, LookInput, FirePressed, FireTriggered, isVisualable
- `IDamageable` — Health, MaxHealth, Alive, TakeDamage

### Dual Controller Pattern

`TankController` (single-player) and `TankNetworkController` (multiplayer) are separate MonoBehaviours. Only one should be active on a tank at a time. Sub-components expose dual APIs:

```csharp
// Single-player: ProcessMovement(ITankinput input)
// Network server: ProcessMovement(float throttle, float steer)
```

`TankNetworkController` uses `[Command] CmdSendInput()` to send client input to the server. The server processes movement, turret, and fire.

### Network Data Flow

```
Client: InputSystem → TankInputSystem → TankNetworkController
                                            ├── camera.ProcessCamera(input) [local]
                                            └── CmdSendInput() → Server

Server: CmdSendInput()
            ├── movement.ProcessMovement(throttle, steer)
            ├── turrent.ProcessTurrentRotation(aimPoint)
            └── fire.ProcessFireServer(aimPoint) → NetworkServer.Spawn(bullet)
```

### Health Sync (Mirror SyncVar)

`TankHealth` extends `NetworkBehaviour`. Health is synced via `[SyncVar(hook)]`. Damage is server-authoritative:

```csharp
// Server only: if (NetworkServer.active && !isServer) return;
// Single-player: NetworkServer.active = false → skips check → works locally
```

Death broadcasts via `[ClientRpc]`. Respawn is `[Server]` only.

### Game Mode System

`FreeForAllMode` subscribes to `TankHealth.OnTankDeath` static event (C# delegate). Tracks scores per connectionId. Win condition: score target or time limit. Uses `int[]` arrays (not Dictionary) for SyncVar compatibility.

`GameManager` handles player join/leave, spawns tanks at random spawn points via `NetworkServer.Spawn(tank, conn)`.

### Camera System

`TankCamera` is controller-driven (not self-updating):
- `ProcessCamera(ITankinput)` — called by controller each frame
- `GetAimPoint()` — screen-center raycast, returns world hit point
- `aimExcludeLayers` — excludes Tank layer to avoid self-hit

### Config System

`TankConfig` (ScriptableObject) holds all tank parameters:
- Movement: maxForwardSpeed=15, maxReverseSpeed=9, moveAcceleration=8, brokeAcceleration=12
- Turning: turnSpeedAtStop=60, turnSpeedAtForward=180, turnAccel=45
- Health: maxHealth=100, armor=10
- Weapon: fireDamage=25, fireCooldown=2, fireRange=50, projectileSpeed=30

### Physics Setup

```csharp
// Rigidbody in Awake
_rb.interpolation = RigidbodyInterpolation.Interpolate;
_rb.centerOfMass = new Vector3(0, -0.5f, 0);
// FreezeRotation X/Z on Rigidbody inspector
```

## Key Patterns

### Single/Network Mode Switching

Components use `NetworkServer.active` to detect networking mode:

```csharp
// Works in both modes:
if (NetworkServer.active && !isServer) return;  // Network: server only; Single-player: skip check
```

### Projectile Chain

```
TankFire.Fire() → Instantiate → Projectile.Initialize(dir, speed, dmg, dist)
                → NetworkServer.Spawn(obj)  // Mirror syncs to all clients
Projectile.FixedUpdate() → server-only physics → raycast hit → IDamageable.TakeDamage()
                        → NetworkServer.Destroy(gameObject)
```

## References

- Tutorial: `Assets/联机坦克攻击Demo教程.md` (8 chapters, Mirror-based)
- Design spec: `docs/superpowers/specs/2026-06-06-chapter6-game-mode-design.md`
- Mirror Docs: https://mirror-networking.com/docs/
- Mirror Examples: `Assets/Mirror/Examples/`
