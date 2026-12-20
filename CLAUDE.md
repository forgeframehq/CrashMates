# Two Brains, One Dummy (repo: CrashMates, Unity)

Read README.md first. Sudhi doesn't code and plays from download links; Claude builds everything.

## Loop
change → `python3 tools/compile_check.py` → push → GitHub Actions builds Windows + Web (~20-30 min) → send Sudhi the links and what to check.
- Release assets: `releases/download/crashmates-latest/CrashMates-Windows.zip` and `CrashMates-Web.zip`; browser build at https://forgeframehq.github.io/CrashMates/.
- Action artifacts can't be downloaded from a Claude session; release assets can.
- Builds are slow: batch changes. Say plainly that physics feel is untested until Sudhi plays it.

## Compile check without a Unity licence
Unity can't run in a session, but its compiler inputs can: `tools/fetch_unity_refs.sh` streams the GameCI editor image layer from Docker Hub (no daemon) and keeps the managed DLLs and built-in package sources in /tmp/unityeditor; `tools/compile_check.py` then compiles Input System, uGUI, URP and the game with the .NET 8 SDK (`apt-get install dotnet-sdk-8.0`). Run it before every push.

## Conventions
- Unity 6.7 LTS: Built-in render pipeline is gone, so URP only. Get materials from `GraphicsSettings.currentRenderPipeline.defaultMaterial` (see `Look.Mat`), never `Shader.Find("Standard")`.
- Unity 6 API names: `linearVelocity`, `linearDamping`, `PhysicsMaterial`, `FindObjectsByType`/`FindAnyObjectByType`.
- Input System only (activeInputHandler 1). Devices are read directly (`Gamepad.all`, `Keyboard.current`), no PlayerInput components.
- UI is uGUI built in code, Canvas Scaler "Expand" + safe area, text best-fit: it must fit every screen shape.
- No scenes/prefabs needed: the editor BuildScript creates an empty `Assets/CrashMates/Scenes/Main.unity` and the game boots itself.
- GameCI personal activation uses UNITY_EMAIL/UNITY_PASSWORD (no .ulf; Unity stopped issuing them for Personal). Don't add UNITY_LICENSE: it switches GameCI to file mode. Builds run one at a time (few Personal seats).
- Ask Sudhi before adding paid assets.
