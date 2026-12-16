# Interfaz adaptable y prueba en varias resoluciones

## El error que se vio en Windows
"E · Hablar con Carla" aparecía en vertical, una letra por línea. Causa: todas las etiquetas hacían salto de
línea por defecto, y una etiqueta con salto de línea no pide ancho mínimo; dentro de un panel que se ajusta a su
contenido quedaba con 1 px de ancho. Un arreglo anterior (apagar el salto de línea "después", en diferido)
dependía del orden de dibujo y no cubría ese panel. La prueba nueva lo reproduce: `1px para 55px`.

## Cómo está hecha ahora
- `Tema.Etiqueta` es siempre de una línea (su ancho mínimo es el del texto: no se puede aplastar).
  `Tema.Parrafo` es para textos largos y va siempre dentro de una columna con ancho propio.
- HUD (`scripts/UI/Hud.cs`): márgenes seguros; columna izquierda (tarjeta del jugador y notificaciones);
  columna central (objetivo y, debajo, el aviso del incidente: se apilan, nunca se tapan); interacción debajo
  de la mira con la tecla dibujada aparte (`[E]` + texto en un `HBoxContainer`); flecha guía abajo.
  `Hud.Acomodar()` recalcula los anchos cada vez que cambia la ventana o la escala.
- Diálogo, menú de pausa (con desplazamiento si no cabe) y la computadora (las burbujas de Dato usan el ancho
  que el acomodo le da al chat; las ventanas flotantes siempre caben en el escritorio) se adaptan igual.
- Escala: `stretch = canvas_items` + `aspect = expand` sobre 1600×900, así que la interfaz crece con la ventana.
  Además, Opciones → **Tamaño de la interfaz** (80–150 %) para pantallas pequeñas o con escala de Windows alta.
  La ventana se abre maximizada (antes pedía 1600×900 fijo, que no cabe en pantallas de 1366×768).

## Prueba automática (`--prueba-ui`)
`godot --path . --rendering-driver vulkan -- --prueba-ui [--vistas] [--capturas=DIR] [--prefijo=X]`
- En 1280×720, 1920×1080 y 2560×1440, cada una al 100 % y al 150 %:
  - ningún texto visible del HUD, diálogo, menú (inicio, opciones, glosario) y computadora (correo, datos,
    glosario, editor, Dato) es más angosto que su palabra más larga ni se sale de la pantalla;
  - los paneles del HUD no se tapan entre sí y quedan dentro de la pantalla;
  - las ventanas fijas de la computadora no se tapan y ninguna se sale del escritorio;
  - se recorren los 11 mensajes de interacción (Carla, Diego, Rosa, Luis, Ana, computadora, café, agua,
    pizarra, servidor, router).
- Resultado actual: más de 2.300 comprobaciones sin fallas. En GitHub corre en Linux con ventana real
  (Vulkan por software) y en Windows sin ventana, con las fuentes y el motor de texto de Windows.

## Luces y reflejos
- Glow solo para lo muy brillante (umbral HDR 2,2, intensidad 0,16, sin bloom): ya no hay halos lechosos.
- Exposición 0,94 y blanco del tonemap 8.
- Paneles del techo con emisión 1,35 (antes 2,2): ya no se reflejan como manchas blancas en los vidrios.
- Vidrio realista: reflejo especular bajo y algo difuso (antes casi un espejo). Sonda de reflejos al 30 %.
- Blancos al ~80 % de reflectancia (pared, columnas, cajoneras, techo) y madera con barniz satinado.
- Pantallas de los compañeros menos brillantes.

## Carteles
- Letra 3D a 128 px (antes 64): nítida de cerca y en 1440p; fondo mate con borde blanco como la señalización
  real; el texto se achica solo si no cabe en el cartel; tamaños mayores en "Zona segura", "Cuarto de
  servidores" y "Ruta de evacuación"; subtítulo de la marca con más contraste.

## Comparaciones
`docs/capturas/comparacion_hud_720p.png`, `comparacion_hud_1080p_150.png`,
`comparacion_reflejos_general.png`, `comparacion_reflejos_escritorios.png`.

## Lo que no se puede comprobar aquí
La escala real de Windows (125 %, 150 %) se emula con el tamaño de la interfaz; no hay un Windows con
pantalla física en GitHub. El brillo final depende del monitor (ver `limitaciones-gpu.md`).
