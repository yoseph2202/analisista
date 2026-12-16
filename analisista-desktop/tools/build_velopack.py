#!/usr/bin/env python3
"""Arma una versión instalable y actualizable de Analisista con Velopack (Fase 6).

  python3 tools/build_velopack.py --version 0.6.0 [--canal estable|experimental]
         [--notas NOTAS.md] [--salida build/velopack/Releases] [--clave privada.pem]

Antes: tools/build_windows.py --sin-zip (deja el juego portable en build/Analisista-win64).
Requisitos: .NET SDK 10, vpk (dotnet tool install -g vpk --version 1.2.161), openssl.
Funciona en Linux (empaqueta para Windows con la directiva [win]) y en Windows.

Qué hace:
  1. Publica el launcher (C#, Avalonia) para win-x64 con su propio .NET (no hay que instalar nada).
  2. Arma la carpeta de la aplicación:  Analisista.exe (launcher) + juego/ (el juego completo con Python).
  3. vpk pack: Analisista-<versión>-full.nupkg, -delta.nupkg (si en --salida está la versión anterior),
     Analisista-<canal>-Setup.exe, Analisista-<canal>-Portable.zip y releases.<canal>.json.
  4. Firma releases.<canal>.json con la clave privada (ECDSA P-256) -> releases.<canal>.json.sig.
     El launcher solo acepta listas con esa firma. La clave se toma de --clave o de la variable
     ANALISISTA_FIRMA_PRIVADA (secreto de GitHub). Sin clave, no se firma y el launcher no las aceptará.
"""
from __future__ import annotations

import argparse
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[1]
BUILD = RAIZ / "build"
JUEGO = BUILD / "Analisista-win64"
APP = BUILD / "velopack" / "app"
VPK_VERSION = "1.2.161"


def correr(cmd, **kw):
    print("  $", " ".join(str(c) for c in cmd), flush=True)
    subprocess.run([str(c) for c in cmd], check=True, **kw)


def vpk() -> list[str]:
    exe = shutil.which("vpk") or str(Path.home() / ".dotnet" / "tools" / ("vpk.exe" if os.name == "nt" else "vpk"))
    if not Path(exe).exists() and not shutil.which("vpk"):
        sys.exit(f"Falta vpk: dotnet tool install -g vpk --version {VPK_VERSION}")
    return [exe] if os.name == "nt" else [exe, "[win]"]


def firmar(lista: Path, clave_pem: str, publica: Path) -> Path:
    with tempfile.TemporaryDirectory() as d:
        k = Path(d) / "k.pem"
        k.write_text(clave_pem)
        os.chmod(k, 0o600)
        sig = lista.with_name(lista.name + ".sig")
        correr(["openssl", "dgst", "-sha256", "-sign", k, "-out", sig, lista])
        pub = Path(d) / "pub.pem"
        correr(["openssl", "ec", "-in", k, "-pubout", "-out", pub], stderr=subprocess.DEVNULL)
        if pub.read_text().split() != publica.read_text().split():
            sys.exit("ERROR: la clave privada no corresponde a la clave pública incluida en el launcher.")
    return sig


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--version", required=True)
    ap.add_argument("--canal", default="estable", choices=["estable", "experimental"])
    ap.add_argument("--notas")
    ap.add_argument("--salida", default=str(BUILD / "velopack" / "Releases"))
    ap.add_argument("--clave", help="archivo PEM de la clave privada (si no, ANALISISTA_FIRMA_PRIVADA)")
    ap.add_argument("--clave-publica-prueba", help="SOLO pruebas: compila el launcher con otra clave pública (PEM)")
    ap.add_argument("--extra", action="append", default=[], help="SOLO pruebas: ORIGEN=DESTINO, copia un archivo dentro de la app")
    ap.add_argument("--sin-launcher", action="store_true", help="reusar el launcher ya publicado en build/velopack/app")
    a = ap.parse_args()

    if not (JUEGO / "Analisista.exe").exists():
        sys.exit("Primero: python3 tools/build_windows.py --sin-zip")

    print("1/4 Launcher para win-x64")
    publicado = BUILD / "velopack" / "launcher"
    if not a.sin_launcher or not publicado.exists():
        if publicado.exists():
            shutil.rmtree(publicado)
        env = dict(os.environ, AVALONIA_TELEMETRY_OPTOUT="1")
        correr(["dotnet", "publish", RAIZ / "launcher" / "Analisista.Launcher", "-c", "Release", "-r", "win-x64", "--self-contained", "true",
                f"-p:Version={a.version}", "-o", publicado]
               + ([f"-p:ClavePublicaArchivo={Path(a.clave_publica_prueba).resolve()}"] if a.clave_publica_prueba else []), env=env)

    print("2/4 Carpeta de la aplicación")
    if APP.exists():
        shutil.rmtree(APP)
    shutil.copytree(publicado, APP)
    shutil.copytree(JUEGO, APP / "juego")
    if (APP / "juego" / "LEEME.txt").exists():
        (APP / "juego" / "LEEME.txt").unlink()
    for e in a.extra:
        origen, destino = e.split("=", 1)
        (APP / destino).parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(origen, APP / destino)
    for f in ("Analisista.exe", "juego/Analisista.exe", "juego/Analisista.pck", "juego/python/python.exe"):
        if not (APP / f).exists():
            sys.exit(f"ERROR: falta {f}")

    print("3/4 vpk pack")
    salida = Path(a.salida)
    salida.mkdir(parents=True, exist_ok=True)
    notas = a.notas
    if not notas:
        notas = BUILD / "velopack" / "notas.md"
        notas.write_text(f"Versión {a.version}: mejoras y correcciones.\n", encoding="utf-8")
    correr(vpk() + ["pack", "--packId", "Analisista", "--packVersion", a.version, "--packDir", APP, "--mainExe", "Analisista.exe",
                    "--packTitle", "Analisista", "--packAuthors", "Yoseph", "--channel", a.canal, "--runtime", "win-x64", "--icon", RAIZ / "icon.ico",
                    "--releaseNotes", notas, "--outputDir", salida, "--shortcuts", "Desktop,StartMenuRoot"])

    print("4/4 Firma de la lista de versiones")
    lista = salida / f"releases.{a.canal}.json"
    clave = Path(a.clave).read_text() if a.clave else os.environ.get("ANALISISTA_FIRMA_PRIVADA")
    if clave:
        publica = Path(a.clave_publica_prueba) if a.clave_publica_prueba else RAIZ / "launcher" / "Analisista.Launcher" / "Recursos" / "clave-publica.pem"
        print("  firmada:", firmar(lista, clave, publica).name)
    else:
        print("  AVISO: sin clave privada; la lista queda sin firma y el launcher no la aceptará.")
    for f in sorted(salida.iterdir()):
        print(f"  {f.name:48s} {f.stat().st_size / 1e6:8.1f} MB")


if __name__ == "__main__":
    main()
