# Inventario del prototipo HTML (Fase 0)

Fuente auditada: `analisista-3d.html` (12 864 437 bytes,
SHA-256 `d5f27f214e084a6aa59a6bf70210753d9a181c69a7a1f8de596e9b7607ac27b2`).
El archivo se lee como texto (nunca se ejecuta) con `tools/extract_legacy.py`.
Todas las huellas están en `data/manifest-legacy.json`.

## Bloques `<script>` del HTML

| Bloque | Qué es | Qué pasa con él en la versión nativa |
|---|---|---|
| `#datos` (JSON) | Los 5 casos: ticket, narración, lecciones, pistas, código inicial, solución, respuestas, CSV incrustados | Extraído a `data/cases.json` y `data/csv/*.csv` |
| `#modelosSrc` (JSON) | 16 modelos .glb en base64 | Extraídos a `assets/models/original-extracted/` y validados (cabecera glTF, triángulos, huesos) |
| `#threeSrc`, `#gltfSrc`, `#bguSrc`, `#skelSrc` | Three.js r170 y sus cargadores | No se usan: Godot los reemplaza |
| `pyodide.js` (jsdelivr) | Python en el navegador (necesitaba internet) | Reemplazado por CPython + pandas en un proceso aparte |
| `<script type="module">` y `<script>` | Lógica del juego (plantilla + oficina3d.js) | Portada a C# (ver tabla de abajo) |

## Datos extraídos

- **Casos**: 1 Primer día (ventas de bodega), 2 Los pedidos perdidos (delivery), 3, 4 y 5 (ver `data/cases.json`).
  Respuestas, tolerancias y bonus de recomendación verificados contra `casos/casos.json` del repo.
- **CSV**: 5 archivos, mismas filas y bytes que `casos/` del repo.
- **Modelos** (todos CC0): Poly Haven (WetFloorSign_01, drawer_cabinet, fire_alarm, modern_arm_chair_01,
  modern_coffee_table_01, potted_plant_02, sofa_02, stationery_supplies, steel_frame_shelves_01) y
  Quaternius Universal Base Characters (persona_hombre, persona_mujer con 65 huesos, 5 peinados/barba).
  Ninguno trae animaciones.

## Sistemas del juego

| Sistema en el HTML | Dónde quedó |
|---|---|
| Estado en `localStorage` clave `analisista-v1` (actual, casos, vioBienvenida, jugador, inc, bonos) | `Core/Estado.cs`, mismo formato JSON; se puede importar desde el menú de pausa |
| Puntos: 100 por caso, 70 con la última pista, +10 a la primera, bonus de recomendación | `Core/Puntaje.cs` (con pruebas) |
| Cargos: Practicante 0, Analista Junior 300, Analista 800, Senior 1500, Líder 2500 | `Core/Puntaje.cs` |
| Revisión de respuestas con tolerancias, texto normalizado | `Core/Puntaje.cs` |
| Dato: lección paso a paso, "¿qué hago?", errores traducidos, pistas, glosario | `Core/Dato.cs`, `UI/Escritorio.cs` |
| Conversaciones con Carla, Diego, Rosa, Luis, Ana y objetos | `Core/Conversaciones.cs`, `UI/DialogoUI.cs` |
| Creación del personaje (nombre + 6 avatares) | `UI/Bienvenida.cs`, `UI/Avatar.cs` |
| Oficina (9 × 7 m, 2.9 m de alto), escritorios, cuarto de servidores, cocina, pizarra, reloj, zona segura | `Game/Oficina.cs` (mismas coordenadas) |
| Personas: vestido por pesos de huesos, poses de pie y sentado | `Game/Persona.cs` + `shaders/persona.gdshader` |
| Incidentes: caso 2 internet (router, +15), caso 3 corte de luz (UPS y grupo electrógeno, +10), caso 4 servidor de archivos (+15), caso 5 sismo y evacuación (+25 o +10). Nunca restan | **Pendiente (Fase 4).** El estado `inc` y `bonos` ya se guarda e importa |
| Sonidos sintetizados (pitidos, sirena) y opción de silencio | Pendiente (Fase 3/4); el volumen ya está en opciones |
