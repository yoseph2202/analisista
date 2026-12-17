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

## Fase 3 · Personajes, animación, sonido y luces — hecha (2026-12-15)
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

## Fase 4 · Incidentes y vida en la oficina — hecha (2026-12-16)
- `scripts/Game/Incidentes.cs` porta los incidentes de `src/oficina3d.js` con los mismos textos y puntos:
  caso 2 internet caído (reiniciar el router, +15), caso 3 corte de luz al recibir el ticket (luces de
  emergencia, UPS, grupo electrógeno, +10), caso 4 servidor de archivos caído (la PC espera; reiniciar en el
  rack, +15), caso 5 sismo (agacharse con C junto a la columna "Zona segura" o bajo el escritorio, evacuar
  por la SALIDA, punto de reunión; +25 si te protegiste, +10 si no). Nunca restan puntos.
- Se guardan en la partida (`inc`, `bonos`): si cierras el juego en medio de uno, al volver sigue donde quedó.
- Sonidos de cada incidente (sirena, pitidos del UPS, retumbe, generador, éxito), avisos en pantalla y la
  bandeja del escritorio dice "Sin conexión" mientras no hay internet (Python sigue funcionando: es local).
- Diego se levanta de vez en cuando, va a la cafetera y vuelve, a la velocidad que no hace patinar los pies.
  Se detiene si le hablas o durante un sismo.
- La prueba de humo recorre los cuatro incidentes y el paseo de Diego (incluida una revisión de que su
  ruta no atraviesa muebles).

## Fase 5 · Instalador de Windows — hecha (2026-12-16)
- `installer/analisista.iss` (Inno Setup 6, gratuito): instala por usuario sin pedir administrador
  (o para todos, si se elige), accesos en Inicio y escritorio, en español, desinstalador.
- El progreso (`%APPDATA%\Analisista`) se conserva al actualizar y al desinstalar.
- GitHub Actions (`instalador-windows`) compila el instalador, lo instala en silencio, verifica el Python
  instalado contra su manifiesto, abre el juego, lo desinstala y comprueba que el progreso sigue ahí.
  Artefacto: `Analisista-Setup` (con su `.sha256`).

## Correcciones tras la prueba en Windows (2026-12-16)
- Texto de interacción en vertical, superposiciones del HUD, interfaz no adaptable, reflejos blancos y carteles
  poco legibles: corregidos de forma integral. Detalle y pruebas: `docs/interfaz.md`.

## Fase 6 · Launcher y actualizaciones automáticas — hecha (2026-12-16)
- Launcher en C# (Avalonia) + Velopack con GitHub Releases: un botón para actualizar y jugar, novedades,
  tamaño, %, velocidad y tiempo restante, deltas, canales estable/experimental, sin conexión, volver atrás,
  firma ECDSA de la lista + SHA-256 de cada paquete, migración desde Inno Setup. Detalle: `docs/fase6-launcher.md`.
- Inno Setup queda retirado (solo para la prueba de migración). Publicar: `analisista-publicar.yml`, a mano.

## 0.6.1 · Arreglos tras probar la 0.6.0 en Windows (2026-12-17)
- Cuarto de servidores: el modelo `steel_frame_shelves_01.glb` viene en otra unidad (21 de alto) y aparecía como un
  mostrador gigante que atravesaba la pared y bloqueaba la entrada. Ahora se escala a 1,9 m.
  Pruebas nuevas en `--prueba`: se entra caminando al cuarto y ningún mueble supera el tamaño de la oficina.
  Comparación: `docs/capturas/comparacion_cuarto_servidores.png`.
- Sonido: los fondos (aire acondicionado, ciudad, servidores) tenían mucho siseo agudo (17–42 % de la energía sobre
  2 kHz) que sonaba a estática. Se regeneraron con filtros de pendiente fuerte (0 % sobre 2 kHz), algo más bajos, y
  todos los sonidos se importan sin compresión.

## Pendiente
- Probar en un PC con Windows y GPU real (ver `docs/limitaciones-gpu.md`): rendimiento, sombras y sonido.
- Firmar el instalador (requiere un certificado de pago; no se contrató). Sin firma, Windows SmartScreen
  puede mostrar "Windows protegió su PC": se abre con "Más información" → "Ejecutar de todas formas".
