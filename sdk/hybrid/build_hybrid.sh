#!/bin/sh
# Run from the project root with WSL clang + wasm-ld.
set -eu
src=$(dirname "$0")
out=$1
mkdir -p "$out"
set -- --target=wasm32 -O2 -nostdlib -fno-builtin -Wall -Wextra -Werror \
  -Wl,--no-entry -Wl,--export=__heap_base -Wl,-z,stack-size=16384 \
  -Wl,--initial-memory=196608 -Wl,--max-memory=196608 "$src/hybrid.c"
clang "$@" -o "$out/hybrid.wasm"
clang "$@" -DAH_TEST_ERRORS -o "$out/hybrid-errors.wasm"
cp "$src/manifest.json" "$out/manifest.json"
