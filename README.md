# Analisista

Juego en español para aprender análisis de datos con Python. Trabajas como analista en Andes Data, una consultora ficticia, y resuelves casos de negocio con pandas. Python corre dentro del navegador gracias a Pyodide, así que no hay que instalar nada.

## Cómo jugar

Abre `index.html` en Chrome, Edge o Firefox en tu computadora (necesita internet la primera vez para descargar Python).

## Estructura

- `index.html`: el juego listo para jugar (generado).
- `src/plantilla.html`: el código del juego.
- `casos/`: datos de cada caso (CSV) y `casos.json` con tickets, lecciones, pistas y respuestas.
- `herramientas/generar_casos.py`: regenera los casos a partir de los datos del Banco Mundial.
- `herramientas/construir.py`: une la plantilla y los casos en `index.html`.

## Fuentes de datos

- Población, PIB e índice de precios al consumidor: Banco Mundial, vía github.com/datasets (population, gdp, cpi).
- Casos 1 y 2: datos ficticios de práctica.
