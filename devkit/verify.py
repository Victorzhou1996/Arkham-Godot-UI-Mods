"""Build the Mod frontend, then register a local directory of trusted packs in a fresh process."""
import ctypes as ct
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
RUNTIME = HERE / "runtime"
DLL = RUNTIME / "arkham_core.dll"
META = RUNTIME / "core.json"


def checked(rc):
    if rc:
        raise RuntimeError(f"Arkham API returned {rc}")


def register(request):
    if sys.platform != "win32" or ct.sizeof(ct.c_void_p) != 8:
        raise SystemExit("Native verification needs Windows x64 and 64-bit Python.")
    if not DLL.exists():
        raise SystemExit("See devkit/README.md to download arkham_core.dll or use --frontend-only.")
    with DLL.open("rb") as f:
        h = hashlib.sha256()
        for block in iter(lambda: f.read(1048576), b""):
            h.update(block)
        digest = h.hexdigest()
    if digest != json.loads(META.read_bytes())["dllSha256"]:
        raise SystemExit("Wrong core file. Download the matching developer DLL and check core.json.")
    lib = ct.CDLL(str(DLL))
    u64 = ct.c_uint64
    lib.ah_core_call.argtypes = [ct.c_char_p, u64, ct.POINTER(u64)]
    lib.ah_core_result_size.argtypes = [u64, ct.POINTER(u64)]
    lib.ah_core_result_copy.argtypes = [u64, ct.c_char_p, u64]
    lib.ah_core_result_release.argtypes = [u64]
    checked(lib.ah_core_init())
    payload = json.dumps(dict(apiVersion=1, method="registerModPacks", request=request)).encode()
    key, size = u64(), u64()
    checked(lib.ah_core_call(payload, len(payload), ct.byref(key)))
    try:
        checked(lib.ah_core_result_size(key, ct.byref(size)))
        buf = ct.create_string_buffer(size.value)
        checked(lib.ah_core_result_copy(key, buf, size))
        answer = json.loads(buf.raw)
    finally:
        lib.ah_core_result_release(key)
    if not answer["ok"]:
        raise SystemExit(str(answer.get("error", answer))[:2000])
    print("PASS native registration", digest[:12])


def main():
    import argparse
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("folder", type=Path, help="Folder containing subdirectories with manifest.json")
    cli.add_argument("--build-cards", type=Path, help="Matching workshop cards-zh-cn.json for BuildQL")
    cli.add_argument("--frontend-only", action="store_true")
    args = cli.parse_args()
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1")
    subprocess.run(["dotnet", "build", HERE / "DevKit.csproj", "-c", "Release", "--nologo"],
                   check=True, env=env)
    cmd = ["dotnet", HERE / "bin/Release/net8.0/DevKit.dll", META, args.folder.resolve()]
    if args.build_cards:
        cmd.append(args.build_cards.resolve())
    if args.folder.resolve() == (HERE.parent / "examples").resolve():
        # The repository stores the shared JS library outside the sample tree.
        import tempfile
        import shutil
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "mods"
            shutil.copytree(args.folder, root, symlinks=True)
            (root / "_lib").mkdir(exist_ok=True)
            shutil.copyfile(HERE.parent / "lib/card-lib.js", root / "_lib/card-lib.js")
            cmd[3] = root
            proc = subprocess.run(cmd, env=env, stdout=subprocess.PIPE)
    else:
        proc = subprocess.run(cmd, env=env, stdout=subprocess.PIPE)
    if proc.returncode:
        raise SystemExit(proc.returncode)
    result = json.loads(proc.stdout)
    packs = result["request"]["packs"]
    if not packs:
        raise SystemExit("No enabled packs")
    print("PASS frontend", [p["id"] for p in packs], "workshop rows", len(result["workshop"]))
    if not args.frontend_only:
        register(result["request"])


if __name__ == "__main__":
    main()
