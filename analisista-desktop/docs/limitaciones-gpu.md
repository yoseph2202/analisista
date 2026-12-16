# Lo que no se puede comprobar sin una tarjeta gráfica física

Todo el desarrollo y las pruebas automáticas corren en máquinas sin GPU:

- Linux en la nube: Godot en modo `--headless` (sin dibujar) y Vulkan por software (lavapipe, ~1 cuadro por
  segundo) para las capturas.
- Windows en GitHub Actions: `--headless`. Se intenta además un arranque con D3D12 (puede caer en WARP, el
  rasterizador por software de Windows, o no estar disponible); ese paso no bloquea.

Por eso **no está medido** y queda pendiente de probar en la computadora de Yoseph:

1. **Cuadros por segundo reales** en cada nivel de calidad (Bajo/Medio/Alto/Ultra) y el consumo de la GPU.
   Las opciones existen (límite de FPS, VSync, escala de render con FSR, MSAA/TAA, sombras, SSAO/SSIL/SSR),
   pero sus valores por defecto se eligieron por criterio, no por medición.
2. **Sombras de las 15 luces del techo** (solo en Alta/Ultra): costo real en el atlas de sombras.
3. **D3D12 vs Vulkan** en Windows: el proyecto usa D3D12 por defecto en Windows; si una tarjeta da problemas,
   se puede forzar Vulkan con `Analisista.exe --rendering-driver vulkan`.
4. **Calidad visual final**: brillo, exposición, color de la alfombra, reflejos en vidrios. Las capturas de
   las pruebas salen de un render por software que puede diferir un poco del de una GPU.
5. **Sincronía de la animación con la pantalla** a 120/144 Hz (la física va a 60 Hz con interpolación).
6. **Primer arranque en frío** (compilación de shaders de Godot): puede tardar unos segundos la primera vez.
7. **SDFGI (iluminación global dinámica)**: está apagada en todos los niveles hasta poder evaluarla con una GPU.

Lo que sí está comprobado sin GPU: lógica, colisiones, recorrido completo del juego, las 5 misiones con el
Python incluido en un Windows real, que los pies no patinan al caminar (medido en la Galería), guardado,
y que no quedan procesos ni temporales.

## Resultado en Windows sin GPU (GitHub Actions, 2026-12-16)
- El .exe arrancó con **Direct3D 12** sobre "Microsoft Basic Render Driver" (WARP, por software) y sacó
  capturas reales de Windows hasta la misión 1 resuelta en los 20 minutos que se le dan. Es muy lento
  (sin GPU), así que no sirve para medir FPS, pero confirma que el renderizador D3D12 funciona.
- Las capturas quedan en el artefacto `windows-registros-y-capturas` de cada corrida.
