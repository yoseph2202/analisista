#!/usr/bin/env python3
"""Construye el Python que viene incluido con Analisista para Windows x64.

Uso:
  python3 tools/build_python_runtime.py                 # construye build/python_runtime/python
  python3 tools/build_python_runtime.py --actualizar-lock  # vuelve a fijar versiones y huellas (solo al actualizar)

Qué hace, siempre igual (reproducible):
  1. Descarga CPython para Windows x64 del paquete oficial "python" de NuGet (lo publica python.org).
  2. Descarga las ruedas (wheels) win_amd64 de pandas, numpy, matplotlib y sus dependencias desde PyPI.
  3. Comprueba la huella SHA-256 de CADA descarga contra python_worker/runtime-windows.lock.json.
     Si una no coincide, se detiene: nunca se usa un archivo que no es el esperado.
  4. Arma la carpeta: CPython + site-packages, sin pruebas ni herramientas que el juego no usa.
  5. Precompila los .py a .pyc (si este equipo tiene Python 3.13) para que el primer arranque sea rápido.
  6. Copia las licencias a python/LICENSES y escribe python/MANIFEST-analisista.json con la huella
     de cada archivo. tools/verify_python_runtime.py lo comprueba.

Solo usa la biblioteca estándar. Funciona en Linux, macOS y Windows (no ejecuta el python.exe).
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import urllib.request
import zipfile
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[1]
LOCK = RAIZ / "python_worker" / "runtime-windows.lock.json"
SALIDA = RAIZ / "build" / "python_runtime"
CACHE = RAIZ / "build" / "cache"

# Lo que se pide (el lock fija el resto: dependencias, archivos exactos y huellas)
PYTHON_VERSION = "3.13.11"
PAQUETES = {"pandas": "2.3.3", "numpy": None, "matplotlib": "3.11.2"}
PY_TAG = "cp313"
PLATAFORMA = "win_amd64"

# Partes de CPython que el juego no usa (no cambian el comportamiento de pandas/matplotlib)
QUITAR_PYTHON = ["include", "libs", "Lib/test", "Lib/idlelib", "Lib/tkinter", "Lib/turtledemo",
                 "Lib/ensurepip", "Lib/lib2to3", "Lib/pydoc_data", "Lib/site-packages/pip"]
# Pruebas internas de los paquetes (no se importan nunca al usar la biblioteca)
QUITAR_PAQUETES = ["pandas/tests", "numpy/tests", "numpy/_core/tests", "numpy/linalg/tests", "numpy/fft/tests",
                   "numpy/random/tests", "numpy/lib/tests", "numpy/ma/tests", "numpy/polynomial/tests",
                   "numpy/f2py/tests", "numpy/typing/tests", "numpy/testing/tests", "matplotlib/tests",
                   "mpl_toolkits/axes_grid1/tests", "mpl_toolkits/axisartist/tests", "mpl_toolkits/mplot3d/tests",
                   "contourpy/util/tests", "kiwisolver/tests", "fontTools/misc/plistlib/tests"]


def huella_lock(p) -> str:
    """Huella del lock sin importar si git lo dejó con fin de línea de Windows (CRLF) o Unix (LF)."""
    return hashlib.sha256(open(p, "rb").read().replace(b"\r\n", b"\n")).hexdigest()


def sha256(p: Path) -> str:
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def bajar(url: str, destino: Path, huella: str | None) -> Path:
    destino.parent.mkdir(parents=True, exist_ok=True)
    if not destino.exists() or (huella and sha256(destino) != huella):
        print(f"  descargando {url}")
        tmp = destino.with_suffix(destino.suffix + ".parcial")
        with urllib.request.urlopen(url, timeout=120) as r, open(tmp, "wb") as f:
            shutil.copyfileobj(r, f)
        tmp.replace(destino)
    if huella and sha256(destino) != huella:
        sys.exit(f"ERROR: la huella de {destino.name} no coincide con el lock. No se usa.")
    return destino


def pypi(nombre: str, version: str | None = None) -> dict:
    url = f"https://pypi.org/pypi/{nombre}/{version}/json" if version else f"https://pypi.org/pypi/{nombre}/json"
    with urllib.request.urlopen(url, timeout=60) as r:
        return json.load(r)


def rueda_para(info: dict) -> dict | None:
    """Elige la rueda para Windows x64 + CPython 3.13 (o una universal)."""
    mejores = []
    for u in info["urls"]:
        if u["packagetype"] != "bdist_wheel" or u.get("yanked"):
            continue
        f = u["filename"]
        partes = f[:-4].split("-")
        py, abi, plat = partes[-3], partes[-2], partes[-1]
        if plat == PLATAFORMA and PY_TAG in py.split(".") and abi in (PY_TAG, "abi3", "none"):
            mejores.append((0, u))
        elif plat == "any" and abi == "none" and any(t.startswith("py3") or t == PY_TAG for t in py.split(".")):
            mejores.append((1, u))
    mejores.sort(key=lambda x: x[0])
    return mejores[0][1] if mejores else None


def licencia(info: dict) -> str:
    i = info["info"]
    if i.get("license_expression"):
        return i["license_expression"]
    lic = (i.get("license") or "").strip()
    if lic and "\n" not in lic and len(lic) < 60:
        return lic
    clas = [c.split("::")[-1].strip() for c in i.get("classifiers") or [] if c.startswith("License ::")]
    return "; ".join(clas) or "ver LICENSES/"


def dependencias(info: dict) -> list[str]:
    deps = []
    for req in info["info"].get("requires_dist") or []:
        if ";" in req:
            req, marca = req.split(";", 1)
            m = marca.replace(" ", "")
            # se ignoran extras y marcas que no aplican a Windows + 3.13
            if "extra==" in m or "platform_system!=\"Windows\"" in m or "sys_platform!=\"win32\"" in m:
                continue
            if re.search(r'python_version<"3\.(1[0-2]|[0-9])"', m) or 'platform_python_implementation=="PyPy"' in m:
                continue
        nombre = re.split(r"[ <>=!~\[(]", req.strip(), maxsplit=1)[0]
        deps.append(nombre)
    return deps


def actualizar_lock():
    print("Resolviendo versiones (Windows x64, CPython 3.13)…")
    paquetes, pendientes, vistos = [], list(PAQUETES.items()), set()
    while pendientes:
        nombre, version = pendientes.pop(0)
        clave = re.sub(r"[-_.]+", "-", nombre).lower()
        if clave in vistos:
            continue
        vistos.add(clave)
        info = pypi(nombre, version) if version else pypi(nombre)
        if not version:
            info = pypi(nombre, info["info"]["version"])
        u = rueda_para(info)
        if u is None:
            sys.exit(f"ERROR: {nombre} no tiene rueda para Windows x64 / Python 3.13")
        paquetes.append({"nombre": info["info"]["name"], "version": info["info"]["version"],
                         "archivo": u["filename"], "url": u["url"], "sha256": u["digests"]["sha256"],
                         "licencia": licencia(info)})
        for d in dependencias(info):
            pendientes.append((d, None))
    nupkg = f"https://api.nuget.org/v3-flatcontainer/python/{PYTHON_VERSION}/python.{PYTHON_VERSION}.nupkg"
    archivo = bajar(nupkg, CACHE / f"python.{PYTHON_VERSION}.nupkg", None)
    lock = {"formato": 1,
            "nota": "Generado por tools/build_python_runtime.py --actualizar-lock. No editar a mano.",
            "plataforma": PLATAFORMA,
            "python": {"version": PYTHON_VERSION, "url": nupkg, "sha256": sha256(archivo),
                       "origen": "Paquete NuGet oficial 'python' (python.org)", "licencia": "PSF-2.0"},
            "paquetes": sorted(paquetes, key=lambda p: p["nombre"].lower())}
    LOCK.write_text(json.dumps(lock, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"Lock escrito: {LOCK.relative_to(RAIZ)} ({len(paquetes)} paquetes)")


def instalar_rueda(rueda: Path, site: Path):
    with zipfile.ZipFile(rueda) as z:
        for n in z.namelist():
            if n.endswith("/"):
                continue
            partes = n.split("/")
            if partes[0].endswith(".data") and len(partes) > 2:
                if partes[1] not in ("purelib", "platlib"):
                    continue          # scripts y cabeceras no hacen falta
                destino = site.joinpath(*partes[2:])
            else:
                destino = site.joinpath(*partes)
            destino.parent.mkdir(parents=True, exist_ok=True)
            with z.open(n) as src, open(destino, "wb") as dst:
                shutil.copyfileobj(src, dst)


def construir(sin_pyc: bool):
    lock = json.loads(LOCK.read_text(encoding="utf-8"))
    py = lock["python"]
    print(f"CPython {py['version']} para Windows x64")
    nupkg = bajar(py["url"], CACHE / f"python.{py['version']}.nupkg", py["sha256"])
    destino = SALIDA / "python"
    if SALIDA.exists():
        shutil.rmtree(SALIDA)
    destino.mkdir(parents=True)
    with zipfile.ZipFile(nupkg) as z:
        for n in z.namelist():
            if n.startswith("tools/") and not n.endswith("/"):
                d = destino / n[len("tools/"):]
                d.parent.mkdir(parents=True, exist_ok=True)
                with z.open(n) as src, open(d, "wb") as dst:
                    shutil.copyfileobj(src, dst)
    for q in QUITAR_PYTHON:
        shutil.rmtree(destino / q, ignore_errors=True)
    for info in (destino / "Lib" / "site-packages").glob("pip-*.dist-info"):
        shutil.rmtree(info)        # pip no se incluye: el juego no instala paquetes
    site = destino / "Lib" / "site-packages"
    site.mkdir(parents=True, exist_ok=True)
    for p in lock["paquetes"]:
        print(f"  {p['nombre']} {p['version']}")
        rueda = bajar(p["url"], CACHE / "wheels" / p["archivo"], p["sha256"])
        instalar_rueda(rueda, site)
    for q in QUITAR_PAQUETES:
        shutil.rmtree(site / q, ignore_errors=True)
    for cache in destino.rglob("__pycache__"):
        shutil.rmtree(cache, ignore_errors=True)

    # licencias juntas, para LICENSES-THIRD-PARTY y el instalador
    lic = destino / "LICENSES"
    lic.mkdir()
    shutil.copy(destino / "LICENSE.txt", lic / "Python-PSF-LICENSE.txt")
    for info in sorted(site.glob("*.dist-info")):
        for f in list(info.glob("LICEN[CS]E*")) + list(info.glob("COPYING*")) + list(info.glob("licenses/**/*")):
            if f.is_file():
                rel = f.relative_to(info).as_posix().replace("/", "_")
                shutil.copy(f, lic / f"{info.name.split('-')[0]}_{rel}")

    # .pyc precompilados (misma versión menor de Python = mismo formato)
    if not sin_pyc:
        if sys.version_info[:2] == (3, 13):
            print("  precompilando .pyc…")
            subprocess.run([sys.executable, "-m", "compileall", "-q", "-j0", "--invalidation-mode", "unchecked-hash",
                            str(destino / "Lib")], check=False, stdout=subprocess.DEVNULL)
        else:
            print("  (este equipo no tiene Python 3.13: se omiten los .pyc; Python los crea al primer uso)")

    archivos = {}
    for f in sorted(destino.rglob("*")):
        if f.is_file():
            archivos[f.relative_to(destino).as_posix()] = sha256(f)
    manifiesto = {"formato": 1, "python": py["version"], "plataforma": lock["plataforma"],
                  "lock_sha256": huella_lock(LOCK),
                  "paquetes": {p["nombre"]: p["version"] for p in lock["paquetes"]},
                  "archivos": archivos}
    (destino / "MANIFEST-analisista.json").write_text(json.dumps(manifiesto, indent=1) + "\n", encoding="utf-8")
    total = sum((destino / k).stat().st_size for k in archivos)
    print(f"Listo: {destino.relative_to(RAIZ)} · {len(archivos)} archivos · {total / 1e6:.0f} MB")


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--actualizar-lock", action="store_true", help="resolver de nuevo versiones y huellas")
    ap.add_argument("--sin-pyc", action="store_true", help="no precompilar .pyc")
    a = ap.parse_args()
    if a.actualizar_lock or not LOCK.exists():
        actualizar_lock()
    construir(a.sin_pyc)


if __name__ == "__main__":
    main()
