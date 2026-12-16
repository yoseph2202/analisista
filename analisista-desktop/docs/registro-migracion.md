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

## Fase 2 · Python incluido en Windows — hecha (2026-12-15)
- CPython 3.13.11 + pandas 2.3.3, numpy 2.5.5, matplotlib 3.11.2 para Windows x64, con versiones y huellas
  fijadas (`python_worker/runtime-windows.lock.json`) y verificación de cada archivo. Ver `docs/python-incluido.md`.
- Worker endurecido: datos originales protegidos, temporales por proceso con limpieza, cierre si el juego
  desaparece, UTF-8 forzado (error real encontrado en Windows y corregido).
- Paquete portable `Analisista-win64` (exe + .NET + Python, ~170 MB comprimido) con `tools/build_windows.py`.
- GitHub Actions: pruebas en Linux; arma el paquete; en Windows real verifica huellas, corre las pruebas del
  worker con el Python incluido y juega el recorrido completo con el .exe usando solo ese Python.
- Límites sin GPU: `docs/limitaciones-gpu.md`.

## Fase 3 · Personajes, animación, sonido y luces — en curso
- Ropa y zapatos corregidos (zapatos como geometría, ropa alisada y separada del cuerpo, cuello, puños y
  cinturón). Comparación: `docs/capturas/comparacion_ropa_zapatos.png`.
- Animaciones con `AnimationTree` (máquina de estados de pie / caminar / sentado, mezclas de hablar y teclear).
  Los clips se generan para el esqueleto de cada persona con cinemática inversa: no hay retargeting ni
  deformaciones. Caminar medido: deslizamiento medio del pie en apoyo 0,04 m/s avanzando a 0,99 m/s.
- La mirada hacia el jugador es un `SkeletonModifier3D` que se aplica encima de la animación.
- Sonido ambiente sintetizado (aire acondicionado, ciudad, teclados, servidores, reloj, pasos).
- Luces del techo como paneles LED hacia abajo, con sombras en calidad Alta/Ultra.
- La *Universal Animation Library* de Quaternius (CC0) está en opengameart.org, que este entorno no puede
  abrir. Si se habilita, se puede sumar: usa el mismo esqueleto, así que tampoco necesitaría retargeting.

## Pendiente
- **Fase 4**: los 4 incidentes (internet, corte de luz, servidor caído, sismo con evacuación) con sus bonos;
  NPC que caminan por la oficina.
- **Fase 5**: exportación a .exe, instalador con Inno Setup, prueba en Windows.
