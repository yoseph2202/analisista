# Arquitectura

```
Godot 4.8 (.NET / C#)                         Proceso aparte
┌──────────────────────────────┐   stdin/stdout  ┌────────────────────┐
│ Juego (autoload)             │  JSON por línea │ python_worker/     │
│  ├ Estado / Puntaje / Casos  │ ──────────────▶ │   worker.py        │
│  ├ PythonBridge ─────────────┼─────────────────│  pandas, matplotlib│
│  └ Graficos (ajustes)        │ ◀────────────── │  (CPython 3)       │
│ Main (oficina, jugador, NPC) │                 └────────────────────┘
│ UI (HUD, diálogos, escritorio)│
└──────────────────────────────┘
```

## Protocolo del worker (v1)

Una línea JSON por mensaje.

- Juego → worker: `{"id":1,"tipo":"hola"}`, `{"id":2,"tipo":"ejecutar","codigo":"...","csv":"caso1_ventas_bodega.csv"}`, `{"tipo":"adios"}`.
- Worker → juego: `{"id":1,"ok":true,"python":"3.13","pandas":"2.3.3"}` y para ejecutar
  `{"id":2,"ok":true,"salidas":[...],"vars":{"respuesta_1":...},"error":null}`.
- Salidas: `{"tipo":"texto"}`, `{"tipo":"tabla","columnas","indice","filas","nota"}`, `{"tipo":"imagen","png":base64}`.
- Error: `{"tipo":"NameError","linea":7,"mensaje":"...","texto":"..."}`. Dato lo traduce al español (`Core/Dato.cs`).
- Límites: 20 000 caracteres de texto, 50 filas, 30 columnas, 4 imágenes de 3 MB.
- Tiempo máximo (8 s por defecto): si se pasa, el juego mata el proceso, avisa con calma y arranca otro.

El código del jugador corre en una carpeta temporal con copias de los CSV, así que no puede dañar los datos
del juego. **Esto no es un sandbox de seguridad**: es para que los errores del jugador no rompan nada,
no para ejecutar código de terceros.

Como Python no puede leer dentro del `.pck` exportado, al iniciar el juego copia `worker.py` y los CSV a
`user://runtime/` (`%APPDATA%\Analisista\runtime` en Windows).

Búsqueda de Python, en orden: variable `ANALISISTA_PYTHON`, `<carpeta del exe>/python/python.exe`
(será el Python incluido en el instalador), `py -3`, `python3`, `python`. Se lanza con `-I -u`.

## Guardado

`user://partida.json` (`%APPDATA%\Analisista\partida.json`), escrito de forma atómica
(archivo temporal y luego reemplazo). Formato v2 = el mismo JSON del HTML más `version`.
Ajustes en `user://ajustes.cfg`.

## Escena

- `Oficina.cs` construye la oficina por código con materiales PBR procedurales y los modelos CC0.
  Cada mueble sólido tiene un `StaticBody3D` (capa 1). Lo que se puede usar es un `Area3D` (capa 2)
  con la meta `clave`.
- `Jugador.cs`: `CharacterBody3D` con cápsula, aceleración/frenado, cámara `top_level` que usa la
  transformación interpolada (física a 60 Hz, imagen al ritmo del monitor).
- `Persona.cs`: modelos Quaternius posados girando huesos (todavía no hay animaciones grabadas).
- Renderizador Forward+ (Vulkan; D3D12 en Windows), física Jolt, interpolación de física activada.
