# Analisista · versión de escritorio (Godot 4.8 .NET)

Juego nativo en 3D para Windows. Es la migración del prototipo `analisista-3d.html`
(que sigue intacto en la raíz del repositorio). Esta carpeta es un proyecto de Godot
independiente.

Estado: Fases 0 a 6 hechas (oficina, Python incluido, animaciones y sonido, incidentes, instalador, launcher con actualizaciones automáticas). Ver [docs/registro-migracion.md](docs/registro-migracion.md).

## Instalar en Windows

1. Abre `Analisista-estable-Setup.exe` (sin administrador). Crea accesos en el escritorio y en Inicio.
   Si tenías la versión 0.5, se quita sola y tu progreso se conserva.
2. Desde ahí, abre siempre **Analisista**: el launcher busca actualizaciones y las instala con un clic.

Detalle, seguridad, publicación de versiones y pruebas: [docs/fase6-launcher.md](docs/fase6-launcher.md).
Armarlo a mano: `python tools/build_windows.py --sin-zip` y `python tools/build_velopack.py --version X.Y.Z`.

## Jugar en Windows (paquete portable, sin instalar nada)

1. Descarga `Analisista-win64.zip` (lo arma `tools/build_windows.py`, o la acción de GitHub
   "Analisista escritorio" → artefacto `Analisista-win64`).
2. Descomprímelo y haz doble clic en `Analisista.exe`.

Trae su propio Python 3.13 con pandas, numpy y matplotlib, y su propio .NET. No necesita Godot, .NET SDK,
Python ni internet. El progreso queda en `%APPDATA%\Analisista\partida.json`.

## Qué hay

- Oficina 3D en primera persona (mismo plano que la versión HTML) con colisiones físicas reales
  (Jolt), movimiento suave con aceleración y frenado, correr, agacharse, mando de juego.
- Carla, Diego, Rosa, Luis y Ana en 3D (modelos Quaternius CC0), con respiración, gestos al hablar,
  miran al jugador, y los que están sentados teclean.
- Conversaciones con retrato en vivo, ticket de Carla, narración por caso.
- La computadora: escritorio nativo con Dato (asistente), editor de Python con colores, consola con
  tablas e imágenes, correo con el ticket, visor de datos y glosario.
- Python real (CPython + pandas) en un proceso aparte: si tu código se cuelga, el juego no se congela
  y el proceso se reinicia.
- Mismos 5 casos, mismos CSV, mismo sistema de puntos y cargos. Puede importar el progreso del HTML.
- Opciones de gráficos: calidad (Bajo/Medio/Alto/Ultra), límite de FPS, VSync, pantalla completa,
  campo de visión, sensibilidad, balanceo de cámara, "menos movimiento".

## Qué necesitas para abrirlo (desarrollo)

1. **Godot 4.8 .NET** (la edición "mono"/.NET, no la normal): https://godotengine.org/download
2. **.NET SDK 10** (Godot 4.8 exige .NET 10): https://dotnet.microsoft.com/download
3. **Python 3.10 o más nuevo** con pandas y matplotlib, solo para desarrollar en el editor (el paquete de
   Windows trae su propio Python, ver [docs/python-incluido.md](docs/python-incluido.md)):
   ```
   py -3 -m pip install -r python_worker/requirements.txt
   ```

## Cómo ejecutarlo

- Abre Godot 4.8 .NET → *Importar* → elige `analisista-desktop/project.godot` → botón ▶ (F5).
- O desde una terminal: `godot --path analisista-desktop`

Controles: WASD o flechas para caminar, ratón para mirar, Shift correr, Ctrl agacharse,
**E** para hablar o usar, Esc para pausa. Dentro de la computadora: Ctrl+Enter ejecuta el código.

Si Python no está en el PATH, puedes indicar cuál usar con la variable `ANALISISTA_PYTHON`
(ruta completa a `python.exe`).

## Pruebas

```
# Lógica del juego (C#)
cd tests/Analisista.Tests && dotnet test

# Worker de Python
python3 -m pytest python_worker/tests

# Recorrido completo dentro del juego (camina, habla con Carla, se sienta, resuelve el caso 1,
# bucle infinito, vuelve a la oficina, guarda). Termina con "PRUEBA OK".
godot --headless --path . -- --prueba
# Con capturas de pantalla:
godot --path . -- --prueba --capturas=C:/temp/capturas
```

## Volver a extraer los recursos del HTML

```
python3 tools/extract_legacy.py ../analisista-3d.html --comparar ..
```
Escribe `data/cases.json`, `data/csv/*.csv`, `assets/models/original-extracted/*.glb` y
`data/manifest-legacy.json` (huellas SHA-256, procedencia y licencias), y compara con `casos/` y
`modelos/` del repositorio.

## Armar el paquete de Windows

```
python3 tools/build_windows.py          # Python incluido + exportación de Godot + zip
```
Requiere Godot 4.8 .NET con sus plantillas de exportación (4.8.stable.mono) y el .NET SDK 10. Funciona desde
Linux o Windows. Resultado: `build/Analisista-win64/` y `build/Analisista-win64.zip`.
GitHub Actions lo arma y lo prueba en un Windows real en cada cambio del PR.

## Personajes, animación y sonido

```
# Estudio de personajes: capturas de frente, tres cuartos, pies, caras y un ciclo de caminar,
# y medición de si los pies patinan (en --headless la medición es exacta).
godot --path . res://scenes/Galeria.tscn -- --capturas=C:/temp/galeria
python3 tools/generar_sonidos.py        # vuelve a sintetizar assets/audio/*.wav
```

## Carpetas

| Carpeta | Contenido |
|---|---|
| `scripts/Core` | Lógica pura (casos, puntos, guardado, Dato, conversaciones). Sin Godot; tiene pruebas. |
| `scripts/Game` | Escena: oficina, jugador, personas, Python, gráficos, prueba automática. |
| `scripts/UI` | Interfaz: HUD, diálogos, bienvenida, pausa, escritorio de la computadora. |
| `python_worker` | Proceso de Python que ejecuta el código del jugador (protocolo JSON por líneas). |
| `data` | Casos y CSV extraídos del HTML, con manifiesto de huellas. |
| `assets` | Modelos 3D extraídos (CC0) y fuentes (OFL). |
| `tools` | Extracción y verificación. |
| `docs` | Inventario, arquitectura y registro de migración. |
