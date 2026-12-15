#!/bin/sh
# 编 mod 的 .wasm（WSL 里的 clang：wsl -d AHMobile-GHC -- sh build.sh）
set -e
H="$(cd "$(dirname "$0")" && pwd)"
CF="--target=wasm32 -O2 -nostdlib -fno-builtin -Wall -Wl,--no-entry -Wl,--export=__heap_base"
clang $CF -Wl,-z,stack-size=65536 -Wl,--initial-memory=1048576 -Wl,--max-memory=1048576 "$H/ahstd/ahstd.c" -o "$H/ahstd/ahstd.wasm"
for p in yc5; do
  clang $CF -I"$H/sdk" -Wl,-z,stack-size=16384 -Wl,--initial-memory=196608 -Wl,--max-memory=196608 "$H/packs/$p/$p.c" -o "$H/packs/$p/$p.wasm"
done
ls -la "$H/ahstd/ahstd.wasm" "$H/packs/yc5/yc5.wasm"
