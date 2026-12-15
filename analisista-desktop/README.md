# Analisista · versión de escritorio (Godot 4.8 .NET)

Juego nativo en 3D para Windows. Es la migración del prototipo `analisista-3d.html`
(que sigue intacto en la raíz del repositorio). Esta carpeta es un proyecto de Godot
independiente.

Estado: **Fase 0 (auditoría y extracción) y Fase 1 (oficina nativa explorable)**.
Ver [docs/registro-migracion.md](docs/registro-migracion.md) para lo hecho y lo pendiente.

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
3. **Python 3.10 o más nuevo** con pandas y matplotlib (por ahora; en la Fase 2/5 el juego traerá su
   propio Python y ya no hará falta):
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

## Exportar a .exe (aún sin probar en Windows)

En Godot: *Proyecto → Exportar → Windows Desktop → Exportar proyecto*. Sale en
`build/windows/Analisista.exe`. Requiere las plantillas de exportación de Godot 4.8 .NET.
El instalador (Inno Setup) y el Python incluido llegan en la Fase 5.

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
