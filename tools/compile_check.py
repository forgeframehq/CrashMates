#!/usr/bin/env python3
"""
Compile-check the game's C# without a Unity licence.

Unity can't run inside a Claude session (no licence, Unity's servers unreachable), but the
compiler can: this script compiles the needed Unity packages from source and then the game's
scripts against the engine's own reference assemblies, using the .NET SDK.

Where the engine files come from: the official GameCI editor image (unityci/editor) for the
version in ProjectSettings/ProjectVersion.txt. tools/fetch_unity_refs.sh extracts just the
managed DLLs and built-in package sources from it (no Docker daemon needed).

Usage:  python3 tools/compile_check.py [--unity /tmp/unityeditor/opt/unity/Editor/Data]
Exit code 0 = everything compiled.
"""
import argparse, json, os, re, shutil, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ap = argparse.ArgumentParser()
ap.add_argument("--unity", default="/tmp/unityeditor/opt/unity/Editor/Data")
ap.add_argument("--out", default="/tmp/crashmates-cc")
ap.add_argument("-v", action="store_true")
args = ap.parse_args()

DATA = Path(args.unity)
PKGS = DATA / "Resources/PackageManager/BuiltInPackages"
MANAGED = DATA / "Managed/UnityEngine"
NETSTD = DATA / "NetStandard/ref/2.1.0/netstandard.dll"
OUT = Path(args.out)
OUT.mkdir(parents=True, exist_ok=True)

version = re.search(r"m_EditorVersion:\s*(\S+)", (ROOT / "ProjectSettings/ProjectVersion.txt").read_text()).group(1)
major, minor = (int(x) for x in version.split(".")[:2])

def version_defines():
    d = []
    for y in range(2017, 2024):
        for m in range(1, 5):
            d.append(f"UNITY_{y}_{m}_OR_NEWER")
        d.append(f"UNITY_{y}_OR_NEWER")
    d += ["UNITY_5_3_OR_NEWER", "UNITY_5_4_OR_NEWER", "UNITY_5_5_OR_NEWER", "UNITY_5_6_OR_NEWER", "UNITY_5_OR_NEWER"]
    for m in range(0, minor + 1):
        d.append(f"UNITY_{major}_{m}_OR_NEWER")
    d += [f"UNITY_{major}_OR_NEWER", f"UNITY_{major}_{minor}", f"UNITY_{major}"]
    return d

PLAYER_DEFINES = version_defines() + [
    "UNITY_STANDALONE", "UNITY_STANDALONE_WIN", "PLATFORM_STANDALONE", "PLATFORM_STANDALONE_WIN",
    "ENABLE_MONO", "NET_STANDARD_2_1", "NET_STANDARD", "NETSTANDARD2_1", "NETSTANDARD",
    "CSHARP_7_3_OR_NEWER", "ENABLE_INPUT_SYSTEM", "ENABLE_PHYSICS", "UNITY_INCLUDE_TESTS_NOT",
    "ENABLE_UNITYWEBREQUEST", "UNITY_ASSERTIONS",
]

def guid_of(meta: Path):
    if not meta.exists(): return None
    m = re.search(r"guid:\s*([0-9a-f]+)", meta.read_text())
    return m.group(1) if m else None

# ---------------------------------------------------------------- index package asmdefs
asm = {}       # name -> info
by_guid = {}
for path in PKGS.rglob("*.asmdef"):
    rel = str(path.relative_to(PKGS))
    if "Samples~" in rel or "Documentation~" in rel or "/Tests" in rel or "Tests/" in rel: continue
    try:
        j = json.loads(path.read_text(encoding="utf-8-sig"))
    except Exception:
        continue
    j["_dir"] = path.parent
    j["_pkg"] = rel.split("/")[0]
    asm[j["name"]] = j
    g = guid_of(Path(str(path) + ".meta"))
    if g: by_guid[g] = j["name"]

asmref_dirs = {}   # asmdef name -> extra dirs
for path in PKGS.rglob("*.asmref"):
    if "Samples~" in str(path): continue
    j = json.loads(path.read_text(encoding="utf-8-sig"))
    ref = j.get("reference", "")
    name = by_guid.get(ref[5:]) if ref.startswith("GUID:") else ref
    if name: asmref_dirs.setdefault(name, []).append(path.parent)

all_asm_dirs = {str(a["_dir"]) for a in asm.values()} | {str(d) for ds in asmref_dirs.values() for d in ds}

ALIASES = {"Unity.ugui": "UnityEngine.UI"}   # 6.7 packages name uGUI this way

def ref_name(r):
    r = by_guid.get(r[5:]) if r.startswith("GUID:") else r
    return ALIASES.get(r, r)

def editor_only(a):
    inc = a.get("includePlatforms") or []
    return inc == ["Editor"]

def constraints_ok(a, defines):
    for c in a.get("defineConstraints", []):
        neg = c.startswith("!")
        sym = c[1:] if neg else c
        if "||" in sym:
            ok = any(s.strip() in defines for s in sym.split("||"))
        else:
            ok = sym in defines
        if ok == neg: return False
    return True

def sources(a):
    dirs = [a["_dir"]] + asmref_dirs.get(a["name"], [])
    files = []
    for d in dirs:
        for f in d.rglob("*.cs"):
            # skip files that belong to a nested assembly
            p = f.parent
            nested = False
            while p != d and p != p.parent:
                if str(p) in all_asm_dirs: nested = True; break
                p = p.parent
            if not nested and "~" not in str(f.relative_to(d)): files.append(f)
    return files

engine_refs = sorted(str(p) for p in MANAGED.glob("UnityEngine*.dll")) + [str(MANAGED / "Unity.Scripting.dll")]

# Packages the project actually has: Packages/manifest.json plus their dependencies.
present = set()
def add_pkg(name):
    if name in present: return
    present.add(name)
    pj = PKGS / name / "package.json"
    if pj.exists():
        for dep in json.loads(pj.read_text(encoding="utf-8-sig")).get("dependencies", {}):
            add_pkg(dep)
for dep in json.loads((ROOT / "Packages/manifest.json").read_text())["dependencies"]:
    add_pkg(dep)
editor_refs = sorted(str(p) for p in MANAGED.glob("UnityEditor*.dll")) + [str(p) for p in (DATA / "Managed").glob("Unity*.dll") if p.name not in ("UnityEditor.dll", "UnityEngine.dll")]

built = {}

def csproj(name, files, refs, defines, unsafe):
    d = OUT / name
    if d.exists(): shutil.rmtree(d)
    d.mkdir(parents=True)
    lst = "\n".join(f'    <Compile Include="{f}" />' for f in files)
    rl = "\n".join(f'    <Reference Include="{Path(r).stem}"><HintPath>{r}</HintPath><Private>false</Private></Reference>' for r in refs)
    (d / f"{name}.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <AssemblyName>{name}</AssemblyName>
    <LangVersion>9.0</LangVersion>
    <NoStdLib>true</NoStdLib>
    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <AllowUnsafeBlocks>{str(unsafe).lower()}</AllowUnsafeBlocks>
    <DefineConstants>{';'.join(defines)}</DefineConstants>
    <NoWarn>CS0618;CS0612;CS0414;CS0649;CS0169;CS0067;CS0219;CS0168;CS1701;CS1702;CS8632;CS0436;CS0108;CS0114;CS0162;CS0429;CS1998;CS4014</NoWarn>
    <OutputPath>{OUT}/bin</OutputPath>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <Nullable>disable</Nullable>
    <ProduceReferenceAssembly>false</ProduceReferenceAssembly>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="netstandard"><HintPath>{NETSTD}</HintPath><Private>false</Private></Reference>
{rl}
{lst}
  </ItemGroup>
</Project>
""")
    r = subprocess.run(["dotnet", "build", str(d / f"{name}.csproj"), "-nologo", "-clp:ErrorsOnly", "-v:q"], capture_output=True, text=True)
    errs = [l for l in r.stdout.splitlines() if ": error " in l]
    return r.returncode == 0, errs

def build_pkg(name, defines, stack=()):
    if name in built: return built[name]
    a = asm.get(name)
    if a is None or editor_only(a) or not constraints_ok(a, defines) or a["_pkg"] not in present:
        built[name] = None
        return None
    refs = []
    for r in a.get("references", []):
        rn = ref_name(r)
        if rn and rn not in stack:
            dll = build_pkg(rn, defines, stack + (name,))
            if dll: refs.append(dll)
    for pre in a.get("precompiledReferences", []):
        for p in list(PKGS.rglob(pre)) + list((DATA / "Managed").rglob(pre)):
            refs.append(str(p)); break
    # versionDefines: only for packages the project has
    d = list(defines) + [vd["define"] for vd in a.get("versionDefines", []) if vd.get("define") and vd.get("name") in present]
    files = sources(a)
    if not files:
        built[name] = None
        return None
    ok, errs = csproj(name, files, engine_refs + refs, d, a.get("allowUnsafeCode", False))
    if not ok:
        print(f"!! package {name} failed to compile ({len(errs)} errors) - first few:")
        for e in errs[:8]: print("   ", e)
        built[name] = None
        return None
    dll = str(OUT / "bin" / f"{name}.dll")
    if args.v: print(f"   built {name}")
    built[name] = dll
    return dll

ROOT_PACKAGES = ["Unity.InputSystem", "UnityEngine.UI", "Unity.RenderPipelines.Core.Runtime", "Unity.RenderPipelines.Universal.Runtime"]
pkg_dlls = []
for n in ROOT_PACKAGES:
    dll = build_pkg(n, PLAYER_DEFINES)
    if dll: pkg_dlls.append(dll)
    else: print(f"!! could not build package assembly {n}; game code using it can't be checked")
# auto-referenced assemblies: everything we built
pkg_dlls = sorted({v for v in built.values() if v})

assets = ROOT / "Assets"
runtime_files = [f for f in assets.rglob("*.cs") if "Editor" not in f.relative_to(assets).parts]
editor_files = [f for f in assets.rglob("*.cs") if "Editor" in f.relative_to(assets).parts]

ok1, errs1 = csproj("Assembly-CSharp", runtime_files, engine_refs + pkg_dlls, PLAYER_DEFINES, False)
print(f"Game scripts ({len(runtime_files)} files): {'OK' if ok1 else 'FAILED'}")
for e in errs1: print("  ", e.replace(str(ROOT) + '/', ''))
ok2 = True
if editor_files and ok1:
    ed_defines = [x for x in PLAYER_DEFINES if not x.startswith(("UNITY_STANDALONE", "PLATFORM_"))] + ["UNITY_EDITOR", "UNITY_EDITOR_64", "UNITY_EDITOR_LINUX"]
    ok2, errs2 = csproj("Assembly-CSharp-Editor", editor_files, engine_refs + editor_refs + pkg_dlls + [str(OUT / 'bin/Assembly-CSharp.dll')], ed_defines, False)
    print(f"Editor scripts ({len(editor_files)} files): {'OK' if ok2 else 'FAILED'}")
    for e in errs2: print("  ", e.replace(str(ROOT) + '/', ''))
sys.exit(0 if ok1 and ok2 else 1)
