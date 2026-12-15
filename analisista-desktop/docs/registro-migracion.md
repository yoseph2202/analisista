# Registro de migración

## Fase 0 · Auditoría y extracción — hecha (2026-12-15)
- `tools/extract_legacy.py` lee el HTML como texto y extrae casos, CSV y 16 modelos con SHA-256.
- Verificado contra `casos/` y `modelos/` del repositorio: todo coincide.
- Licencias comprobadas: Poly Haven (CC0, autores por modelo) y Quaternius (CC0).
- Inventario en `docs/inventario.md`.

## Fase 1 · Oficina nativa explorable — hecha (primera versión jugable)
- Oficina 3D con colisiones, Carla y los otros 4 personajes, movimiento suave, computadora.
- Escritorio nativo completo (Dato, editor, consola, correo, datos, glosario) y ejecución real de Python.
- Los 5 casos están cargados con su ticket, lección y pistas; puntos, cargos y guardado igual que en el HTML. El recorrido automático juega el caso 1 completo y las pruebas del worker resuelven los 5.
- Importar progreso del HTML desde el menú de pausa (abrir un archivo .json con lo copiado de `localStorage`).
- Pruebas: 12 de C# (xUnit), 20 del worker (pytest), recorrido automático dentro del juego (22 comprobaciones).

### Probado y cómo
- Linux, sin tarjeta gráfica: modo `--headless` y Vulkan por software (lavapipe) para capturas.
- **No probado en Windows ni con GPU real.** El rendimiento real y la exportación a .exe están sin medir.

## Pendiente
- **Fase 2**: Python incluido (CPython embebido de Windows + pandas) para que funcione sin instalar nada;
  ajustes finos del escritorio.
- **Fase 3**: animaciones grabadas (caminar, sentarse, teclear, gestos). Necesita la
  *Universal Animation Library* de Quaternius (CC0, itch.io); sonidos; mejoras de iluminación.
- **Fase 4**: los 4 incidentes (internet, corte de luz, servidor caído, sismo con evacuación) con sus bonos;
  NPC que caminan por la oficina.
- **Fase 5**: exportación a .exe, instalador con Inno Setup, prueba en Windows.
