# Analisista

Juego en español para aprender análisis de datos con Python. Trabajas como analista en Andes Data, una consultora ficticia, y resuelves casos de negocio con pandas. Python corre dentro del navegador gracias a Pyodide, así que no hay que instalar nada.

## Cómo jugar

Abre `index.html` con doble clic en Chrome o Edge en tu computadora. Necesita internet para descargar Python (unos segundos).

La oficina es 3D y en primera persona:

- Haz clic en la oficina para tomar el control. Ratón: mirar. W A S D o flechas: caminar. Shift: caminar rápido.
- E: hablar o usar (Carla, Diego, tu computadora, el servidor, el router, la cafetera, la pizarra).
- C: agacharte. Esc: soltar el ratón. Los botones "Ir directo" te llevan sin caminar.

Incidentes reales de una oficina en Lima, uno por caso para no abrumar:

- Caso 2: se cae el internet y hay que reiniciar el router en el cuarto de servidores.
- Caso 3: corte de luz; se encienden las luces de emergencia, el UPS mantiene las PCs y luego arranca el grupo electrógeno.
- Caso 4: el servidor de archivos no arrancó tras una variación de voltaje; sin él no se abren los datos.
- Caso 5: sismo. Agáchate, cúbrete y sujétate en una zona segura y luego evacúa por la ruta señalizada.

Ninguno resta puntos: resolverlos da puntos extra.

## Estructura

- `index.html`: el juego listo para jugar (generado).
- `src/plantilla.html`: el código del juego (escritorio, Dato, Python, puntajes).
- `src/oficina3d.js`: la oficina 3D, las personas y los incidentes.
- `vendor/`: Three.js r170 y su GLTFLoader (licencia MIT), se incrustan en `index.html`.
- `modelos/`: muebles y plantas realistas de Poly Haven (CC0), ver `modelos/LICENCIAS.md`.
- `casos/`: datos de cada caso (CSV) y `casos.json` con tickets, lecciones, pistas y respuestas.
- `herramientas/generar_casos.py`: regenera los casos a partir de los datos del Banco Mundial.
- `herramientas/construir.py`: une la plantilla y los casos en `index.html`.

## Fuentes de datos

- Población, PIB e índice de precios al consumidor: Banco Mundial, vía github.com/datasets (population, gdp, cpi).
- Casos 1 y 2: datos ficticios de práctica.
