#!/usr/bin/env python3
"""Arma el paquete portable de Analisista para Windows x64.

  python3 tools/build_windows.py [--godot RUTA] [--sin-zip]

Requisitos en el equipo que construye (Linux o Windows):
  - Godot 4.8 .NET con sus plantillas de exportación 4.8.stable.mono
  - .NET SDK 10
  - Python 3 (solo para correr estos scripts)

Resultado:
  build/Analisista-win64/            carpeta lista para usar (doble clic en Analisista.exe)
    Analisista.exe, Analisista.pck, Analisista.console.exe
    data_Analisista_windows_x86_64/  .NET incluido (no hay que instalarlo)
    python/                          CPython + pandas, numpy, matplotlib (no hay que instalarlo)
    LICENSES/, LEEME.txt
  build/Analisista-win64.zip  +  build/Analisista-win64.zip.sha256
"""
from __future__ import annotations

import argparse
import hashlib
import os
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[1]
BUILD = RAIZ / "build"
DESTINO = BUILD / "Analisista-win64"


def correr(cmd, **kw):
    print("  $", " ".join(str(c) for c in cmd))
    subprocess.run(cmd, check=True, **kw)


def sha256(p: Path) -> str:
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


LEEME = """ANALISISTA - simulador de analista de datos
============================================

Cómo jugar
  1. Descomprime esta carpeta donde quieras (por ejemplo, en Documentos).
  2. Doble clic en Analisista.exe.

No hace falta instalar nada: el juego trae su propio Python (con pandas, numpy y matplotlib)
y su propio .NET. Funciona sin internet.

Tu progreso se guarda en:  %APPDATA%\\Analisista\\partida.json
(si borras o actualizas esta carpeta, el progreso no se pierde).

Si Windows muestra "Windows protegió su PC", pulsa "Más información" y luego "Ejecutar de todas
formas": aparece porque el juego no tiene firma digital comercial.

Para ver mensajes técnicos, ejecuta Analisista.console.exe.

Licencias de terceros: carpeta LICENSES.
"""


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--godot", default=os.environ.get("GODOT", "godot"))
    ap.add_argument("--sin-zip", action="store_true")
    a = ap.parse_args()

    print("1/5 Python incluido")
    runtime = BUILD / "python_runtime" / "python"
    ok = runtime.exists() and subprocess.run([sys.executable, str(RAIZ / "tools" / "verify_python_runtime.py"), str(runtime)]).returncode == 0
    if not ok:
        correr([sys.executable, str(RAIZ / "tools" / "build_python_runtime.py")])
        correr([sys.executable, str(RAIZ / "tools" / "verify_python_runtime.py"), str(runtime)])

    print("2/5 Compilar C# y exportar con Godot")
    salida_godot = BUILD / "windows"
    if salida_godot.exists():
        shutil.rmtree(salida_godot)
    salida_godot.mkdir(parents=True)
    (BUILD / ".gdignore").touch()
    correr(["dotnet", "build", str(RAIZ / "Analisista.csproj")])
    correr([a.godot, "--headless", "--path", str(RAIZ), "--export-release", "Windows", str(salida_godot / "Analisista.exe")])
    for f in ("Analisista.exe", "Analisista.pck", "data_Analisista_windows_x86_64/Analisista.dll",
              "data_Analisista_windows_x86_64/coreclr.dll"):
        if not (salida_godot / f).exists():
            sys.exit(f"ERROR: la exportación no produjo {f}")

    print("3/5 Armar la carpeta portable")
    if DESTINO.exists():
        shutil.rmtree(DESTINO)
    shutil.copytree(salida_godot, DESTINO)
    shutil.copytree(runtime, DESTINO / "python")
    lic = DESTINO / "LICENSES"
    lic.mkdir()
    shutil.copy(RAIZ / "LICENSES-THIRD-PARTY.md", lic / "LICENSES-THIRD-PARTY.md")
    for f in (RAIZ / "assets" / "fonts").glob("*OFL.txt"):
        shutil.copy(f, lic / f.name)
    (lic / "python").mkdir()
    for f in (runtime / "LICENSES").iterdir():
        shutil.copy(f, lic / "python" / f.name)
    (DESTINO / "LEEME.txt").write_text(LEEME, encoding="utf-8-sig", newline="\r\n")

    print("4/5 Comprobar el Python dentro del paquete")
    correr([sys.executable, str(RAIZ / "tools" / "verify_python_runtime.py"), str(DESTINO / "python")])

    if a.sin_zip:
        return
    print("5/5 Comprimir")
    zip_path = BUILD / "Analisista-win64.zip"
    if zip_path.exists():
        zip_path.unlink()
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for f in sorted(DESTINO.rglob("*")):
            if f.is_file():
                info = zipfile.ZipInfo(("Analisista/" + f.relative_to(DESTINO).as_posix()), date_time=(2026, 1, 1, 0, 0, 0))
                info.compress_type = zipfile.ZIP_DEFLATED
                info.external_attr = 0o644 << 16
                with open(f, "rb") as src, z.open(info, "w") as dst:
                    shutil.copyfileobj(src, dst)
    h = sha256(zip_path)
    (BUILD / "Analisista-win64.zip.sha256").write_text(f"{h}  Analisista-win64.zip\n")
    print(f"Listo: {zip_path.relative_to(RAIZ)} ({zip_path.stat().st_size / 1e6:.0f} MB) sha256 {h}")


if __name__ == "__main__":
    main()
