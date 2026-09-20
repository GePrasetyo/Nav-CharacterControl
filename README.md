# Majingari Character Control (3C)

Animation-driven character locomotion for Unity: **C**haracter, **C**amera, **C**ontrol.
Root-motion humanoid movement, a flying motor, NavMesh steering assists, modular
abilities, and Cinemachine 3 camera integration.

## Requirements

| | |
|---|---|
| Unity | 6000.3+ |
| **Cinemachine** | **3.x — required.** Declared as a package dependency, so UPM installs it automatically. Projects locked to Cinemachine 2 cannot adopt this package. |

The package is split into two assemblies so the dependency stays quarantined:

| Assembly | Depends on | Contains |
|---|---|---|
| `MCharacterControl` (core) | **UnityEngine only** | motors, locomotion, rules, abilities, `HeadingBasis`, `CameraTarget` + registry |
| `MCharacterControl.Cinemachine` | core + Cinemachine 3 | `CinemachineCharacterBinder`, heading helpers |

Your gameplay code can reference the core assembly alone. Input never enters the
package — motors receive **world-space intent**; you read your own input and hand over
plain vectors. NavMesh steering rules use only the built-in `UnityEngine.AI` query API
(bake your NavMesh with `com.unity.ai.navigation`).

## Architecture

```
your project (policy & wiring)          this package (mechanism)
┌──────────────────────────────┐        ┌──────────────────────────────────┐
│ read input                   │        │ HumanoidMotor / FlyingMotor      │
│ author vcams in scenes     ──┼──────► │ CameraTarget + registry + binder │
│ resolve stick → world intent ┼──────► │ HeadingBasis (pure math)         │
│ cutscene/view switching (CM) │        │ MovementRule / LocomotionAbility │
└──────────────────────────────┘        └──────────────────────────────────┘
```

Three principles drive the API:

1. **Motors never see a camera.** `SetMoveIntent(worldDirection, magnitude)` takes an
   already-resolved heading; `HeadingBasis` is the math that resolves it from any view.
2. **The camera belongs to the viewer, not the viewed.** Characters carry only a
   `CameraTarget` — a followable point. Cameras and vcams are scene/session
   infrastructure owned by your project.
3. **Characters are volatile; cameras are stable.** Spawned, per-level, or pooled
   characters all bind to author-time cameras through the registry — you never drag a
   runtime object into a scene slot, and you never write the binding glue yourself.

## Camera: how binding works

A designer cannot reference a runtime-spawned character from a scene-authored vcam.
The package closes that gap:

```
character prefab (volatile)              scene / camera side (stable)
┌─────────────────────────┐             ┌────────────────────────────────┐
│ CameraTarget            │  announce   │ CinemachineCharacterBinder      │
│  child transform,       │ ──────────► │  on any vcam; sets Follow /     │
│  playerIndex,           │  on enable  │  LookAt when the target for its │
│  registers OnEnable     │ ◄────────── │  playerIndex appears            │
└─────────────────────────┘   rebind    └────────────────────────────────┘
        core assembly                        Cinemachine assembly
```

- **`CameraTarget`** (core) — put on a child of the character (e.g. chest height).
  Registers on enable, withdraws on disable — pooling and respawns rebind automatically.
- **`CinemachineCharacterBinder`** (CM assembly) — put next to any `CinemachineCamera`.
  Options: `playerIndex`, `bindFollow`, `bindLookAt`, `snapOnFirstBind` (skips damping
  on the first bind so the camera starts framed instead of gliding in).
- **`CameraTargetRegistry`** (core, public) — state + event. A custom camera system
  (special game mode, tooling) can bind against it with its own ~5-line binder.

Game types are vcam configuration, not code: static top-down = fixed vcam (no binder),
follow top-down = vcam + Position Composer + binder, third-person = vcam + Orbital
Follow + binder. Cutscenes and view switching are Cinemachine priorities / Timeline —
this package deliberately ships no switching logic.

### Resolving movement input from the view

```csharp
// glue code, once per frame — view is the brain camera (Camera.main)
HeadingBasis basis = view != null ? HeadingBasis.FromForward(view.forward) : HeadingBasis.World;
motor.SetMoveIntent(basis.Resolve(stick), stick.magnitude);
```

`CinemachineHeading.FromCamera(vcam)` (CM assembly) reads a vcam's own state instead —
stable during brain blends, if that ever matters for your game.

## Integration contract

| Port | API |
|---|---|
| Move | `HumanoidMotor.SetMoveIntent(Vector3 worldDir, float magnitude)` · `Jump()` · `SetSprinting(bool)` |
| Fly | `FlyingMotor.SetMoveIntent(Vector3 worldMove)` · `SetVerticalIntent(float)` |
| Camera | `CameraTarget` on the character · `CinemachineCharacterBinder` on the vcam |
| Convert | `HeadingBasis.Resolve(Vector2 stick)` · `HeadingBasis.World` · `HeadingBasis.FromForward(Vector3)` |

Intent **latches**: the last value persists until replaced — pass a zero direction to
stop, don't just stop calling.

## Motors

- **`HumanoidMotor`** (`RequireComponent(CharacterController)`) — root-motion or
  calculated movement, dual ground detection, gravity. Per-frame pipeline: abilities →
  movement-rule chain → locomotion → `OnAnimatorMove` applies the final delta.
- **`FlyingMotor`** — direct-transform 3D movement with banking tilt and hover
  oscillation (`DroneLocomotion`).

### Extension seams

| Seam | Purpose | Ships with |
|---|---|---|
| `MovementRule` | transforms intent (heading/speed) right after input | `SoftSteeringAssist` — NavMesh edge avoidance |
| `LocomotionAbility` | self-contained features ticked by the motor; exclusive abilities take over movement for the frame | `JumpModule` |
| `CameraTargetRegistry` | custom binders for special camera setups | `CinemachineCharacterBinder` |

## Animator contract (humanoid)

`HumanoidLocomotion` drives these parameters — your `AnimatorController` must define
them, and locomotion clips should carry root motion:

| Parameter | Type | Meaning |
|---|---|---|
| `Speed` | float | current speed (m/s) |
| `MotionSpeed` | float | input magnitude 0..1 |
| `Grounded` | bool | ground state |
| `Jump` | trigger | jump started |
| `FreeFall` | bool | airborne past jump apex |
| `Crouch` | bool | crouch state |
| `VerticalSpeed` | float | vertical velocity |

Default speed mapping: input 0.5 → walk (2 m/s), 1.0 → run (4), sprint → 6.

## Install

`Packages/manifest.json`:

```json
"com.majingari.charactercontrol": "https://github.com/GePrasetyo/UMajinfwork-CharacterControl.git"
```

or a local path while developing: `"file:../UnityNav-3C"`. Cinemachine 3 is pulled in
automatically.
