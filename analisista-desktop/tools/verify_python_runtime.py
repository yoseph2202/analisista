#!/usr/bin/env python3
"""Comprueba que el Python incluido está completo y sin cambios.

  python3 tools/verify_python_runtime.py [carpeta_python]

Por defecto revisa build/python_runtime/python. Compara cada archivo con la huella SHA-256 de
MANIFEST-analisista.json, y que el manifiesto corresponda al lock actual. Los __pycache__ nuevos
que Python cree al usarse se permiten. Termina con código 0 si todo está bien.
"""
import hashlib
import json
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[1]


def huella_lock(p) -> str:
    """Huella del lock sin importar si git lo dejó con fin de línea de Windows (CRLF) o Unix (LF)."""
    return hashlib.sha256(open(p, "rb").read().replace(b"\r\n", b"\n")).hexdigest()


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def main():
    carpeta = Path(sys.argv[1]) if len(sys.argv) > 1 else RAIZ / "build" / "python_runtime" / "python"
    m = json.loads((carpeta / "MANIFEST-analisista.json").read_text(encoding="utf-8"))
    problemas = []
    lock = RAIZ / "python_worker" / "runtime-windows.lock.json"
    if lock.exists() and huella_lock(lock) != m["lock_sha256"]:
        problemas.append("el manifiesto se hizo con otro lock (vuelve a construir el runtime)")
    for rel, h in m["archivos"].items():
        f = carpeta / rel
        if not f.is_file():
            problemas.append(f"falta {rel}")
        elif sha256(f) != h:
            problemas.append(f"cambió {rel}")
    conocidos = set(m["archivos"]) | {"MANIFEST-analisista.json"}
    for f in carpeta.rglob("*"):
        rel = f.relative_to(carpeta).as_posix()
        if f.is_file() and rel not in conocidos and "__pycache__" not in rel:
            problemas.append(f"sobra {rel}")
    for exe in ("python.exe", "python313.dll", "vcruntime140.dll", "Lib/site-packages/pandas/__init__.py",
                "Lib/site-packages/numpy/__init__.py", "Lib/site-packages/matplotlib/__init__.py"):
        if not (carpeta / exe).is_file():
            problemas.append(f"falta lo esencial: {exe}")
    if problemas:
        print("Python incluido: PROBLEMAS")
        for p in problemas[:50]:
            print("  -", p)
        sys.exit(1)
    print(f"Python incluido OK: Python {m['python']} · " +
          ", ".join(f"{k} {v}" for k, v in m["paquetes"].items() if k.lower() in ("pandas", "numpy", "matplotlib")) +
          f" · {len(m['archivos'])} archivos verificados")


if __name__ == "__main__":
    main()
