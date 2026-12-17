# Python incluido (Fase 2)

El juego trae su propio Python para Windows x64. El jugador no instala nada.

| Pieza | Versión | Origen | Licencia |
|---|---|---|---|
| CPython | 3.13.11 (x64) | Paquete NuGet oficial `python` (lo publica python.org) | PSF-2.0 |
| pandas | 2.3.3 | PyPI (rueda `win_amd64`) | BSD-3-Clause |
| numpy | 2.5.5 | PyPI | BSD-3-Clause y otras permisivas |
| matplotlib | 3.11.2 | PyPI | PSF-compatible (licencia de matplotlib) |
| contourpy 1.4.0, cycler 0.12.1, fonttools 4.69.1, kiwisolver 1.5.1, packaging 26.4, pillow 13.0.0, pyparsing 3.3.3, python-dateutil 4.0.0, pytz 2026.6, tzdata 2026.6 | | PyPI (dependencias) | BSD / MIT / Apache-2.0 / MIT-CMU |

La lista exacta, con la URL y la huella SHA-256 de cada archivo, está en
`python_worker/runtime-windows.lock.json`. El runtime también incluye `vcruntime140.dll` (viene en el paquete
oficial de CPython), así que no hace falta instalar el "Visual C++ Redistributable".

## Construir (reproducible)

```
python3 tools/build_python_runtime.py        # arma build/python_runtime/python
python3 tools/verify_python_runtime.py       # comprueba cada archivo contra su huella
```

1. Descarga CPython y las ruedas **solo** desde las URL del lock y comprueba su SHA-256. Si una huella no
   coincide, se detiene.
2. Quita lo que el juego no usa: `include`, `libs`, `Lib/test`, `idlelib`, `tkinter`, `turtledemo`, `ensurepip`,
   `pip` y las carpetas `tests` de los paquetes.
3. Precompila los `.pyc` (modo `unchecked-hash`) si el equipo que construye tiene Python 3.13.
4. Junta las licencias en `python/LICENSES/` y escribe `python/MANIFEST-analisista.json` con la huella de cada
   uno de los ~5 600 archivos (180 MB sin comprimir).

Para actualizar versiones: cambiar `PYTHON_VERSION` o `PAQUETES` en el script y correr
`python3 tools/build_python_runtime.py --actualizar-lock`. Después hay que volver a pasar todas las pruebas.

## Cómo lo usa el juego

`PythonBridge` busca primero `python\python.exe` junto a `Analisista.exe`. Con `--solo-python-incluido` (lo usan
las pruebas de Windows) no busca ningún otro Python. Lo lanza así:

```
python.exe -I -X utf8 -u <user://runtime/worker.py>
```

- `-I` aislado: ignora `PYTHONPATH`, `PYTHONHOME` y los paquetes del usuario. **Ojo:** también ignora
  `PYTHONUTF8`, por eso se pasa `-X utf8` y el worker fija UTF-8 en su entrada/salida (la prueba en Windows
  encontró este problema: los acentos rompían el protocolo).
- Variables propias: `ANALISISTA_TMP` (carpeta temporal de ese proceso), `ANALISISTA_PADRE` (PID del juego),
  `ANALISISTA_PROTEGER` (carpeta de datos que el código del jugador no puede tocar), `MPLCONFIGDIR`.

## Protecciones (y lo que NO son)

| Riesgo | Qué hace el juego |
|---|---|
| Código que no termina (`while True`) | Tiempo máximo: se mata el proceso (con su árbol) y se abre otro. El juego no se congela. |
| Salida enorme (`print` en un bucle) | Tope de 20 000 caracteres, 50 filas, 30 columnas, 4 imágenes de 3 MB. |
| El jugador pulsa Detener | Se mata el proceso y se reinicia. |
| Python se cae (`os._exit`, error interno) | Se detecta el cierre, se explica con calma y se reinicia en la siguiente ejecución. |
| El juego se cierra de golpe | El worker vigila el PID del juego y se cierra solo. |
| Temporales | Cada ejecución trabaja en una subcarpeta de `ANALISISTA_TMP` que se borra al terminar; si el proceso se mató, el juego borra la carpeta al reiniciar Python y al arrancar. |
| Tocar los CSV originales por accidente | El código del jugador trabaja sobre **copias**. Un gancho de auditoría de Python (`sys.addaudithook`) bloquea abrir, borrar, renombrar o listar la carpeta de datos del juego y el propio `worker.py`, con un mensaje amable. |

**La separación de procesos NO es una sandbox de seguridad.** El código del jugador corre con los mismos
permisos del usuario de Windows: podría leer o borrar otros archivos del equipo si alguien lo escribe a
propósito (el gancho de auditoría se puede desactivar desde Python). Las protecciones evitan *accidentes* de
quien está aprendiendo, que es el uso del juego. No se debe usar para ejecutar código de terceros no confiable.

## Pruebas

- Linux: `python3 -m pytest python_worker/tests` (24 pruebas).
- Con el Python incluido (Windows): `ANALISISTA_TEST_PYTHON=build\Analisista-win64\python\python.exe`.
- GitHub Actions (`.github/workflows/analisista-desktop.yml`), en un Windows real:
  verifica las huellas con el propio Python incluido, corre las 24 pruebas del worker con él, y juega el recorrido
  completo con `Analisista.console.exe --headless -- --prueba --solo-python-incluido` (las 5 misiones con su
  solución, el gráfico de la misión 5, protección de datos, bucle infinito, guardado). Luego revisa que no
  queden procesos de Python ni temporales.
