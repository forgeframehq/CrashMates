# Two Brains, One Dummy

(Working title was "Crash Mates"; the repo keeps that name.)

A ForgeFrame party game: floppy crash-test dummies race an obstacle course, and **two players share one body**. Each player gets one arm and one leg; sides are shuffled every round.

**Status:** first couch prototype (one dummy, one test course). Unity 6.7 LTS (6000.7.1f1), URP, Input System.

## Play the latest build
- Windows: [CrashMates-Windows.zip](https://github.com/forgeframehq/CrashMates/releases/download/crashmates-latest/CrashMates-Windows.zip) (unzip, run `CrashMates.exe`)
- Browser: https://forgeframehq.github.io/CrashMates/ (also as [CrashMates-Web.zip](https://github.com/forgeframehq/CrashMates/releases/download/crashmates-latest/CrashMates-Web.zip))

## Controls
| | Controller | Keyboard, left half | Keyboard, right half |
|---|---|---|---|
| Join / start | A or Start | Space | Enter |
| Your leg: flick out, let go = step | Left stick | W A S D | Arrow keys |
| Your arm: reach | Right stick | T F G H | I J K L (or numpad 8 4 5 6) |
| Grab (hold) | Either trigger or bumper | Left Shift or E | Right Shift or / |
| Climb | Hold grab, pull arm stick down | Hold grab + G | Hold grab + K |
| Jump (press together for a big one) | A | Space | Enter |
| Respawn at checkpoint | Y | Z | Backspace |
| Back | B or View | Esc | Esc |

**Solo** (one player joined): left stick = left leg, right stick = right leg, LT / RT = grab with that hand (pull that stick back to climb), A = jump. Keyboard solo: WASD + arrows, Left/Right Shift to grab.

## How it moves
See the comment at the top of `Assets/CrashMates/Scripts/Dummy.cs`: balance torque keeps the torso up, a support force holds the pelvis at standing height while a foot is down, a step happens when a leg swings out and is planted, alternating legs walk properly, lifting both legs drops you.

## Building
The manual workflow `.github/workflows/crashmates-build.yml` (GameCI, about 20-30 minutes) and replaces the `crashmates-latest` release. It needs two repository secrets, `UNITY_EMAIL` and `UNITY_PASSWORD`, for a Unity account with a free Personal licence and no two-factor sign-in (use a separate build-only account).

The game builds itself in code at runtime (`GameFlow.cs` boots in any scene), so there are no scene or prefab files to merge.
