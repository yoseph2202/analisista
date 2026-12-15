"""Genera los datos y las fichas de los 5 primeros casos de Analisista."""
import json, sys
from pathlib import Path
import numpy as np
import pandas as pd

SRC = Path(sys.argv[1])          # carpeta con los CSV descargados
OUT = Path(sys.argv[2])          # carpeta de salida
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(2026)

PAISES = {
    "ARG": "Argentina", "BOL": "Bolivia", "BRA": "Brasil", "CHL": "Chile", "COL": "Colombia",
    "CRI": "Costa Rica", "CUB": "Cuba", "DOM": "República Dominicana", "ECU": "Ecuador",
    "SLV": "El Salvador", "GTM": "Guatemala", "HND": "Honduras", "MEX": "México",
    "NIC": "Nicaragua", "PAN": "Panamá", "PRY": "Paraguay", "PER": "Perú", "URY": "Uruguay",
    "VEN": "Venezuela",
}

casos = []

# ---------- Caso 1: Primer día (ficticio) ----------
productos = [
    ("Arroz 1 kg", "Abarrotes", 4.5), ("Azúcar 1 kg", "Abarrotes", 4.2), ("Aceite 1 L", "Abarrotes", 9.9),
    ("Leche evaporada", "Lácteos", 4.3), ("Yogur 1 L", "Lácteos", 7.5), ("Queso fresco", "Lácteos", 12.0),
    ("Pan (bolsa)", "Panadería", 3.0), ("Galletas", "Snacks", 1.5), ("Papas fritas", "Snacks", 2.5),
    ("Gaseosa 1.5 L", "Bebidas", 6.5), ("Agua 625 ml", "Bebidas", 1.8), ("Detergente", "Limpieza", 11.9),
]
filas = []
for i in range(200):
    nombre, cat, precio = productos[rng.integers(len(productos))]
    cant = int(rng.choice([1, 1, 1, 2, 2, 3, 4, 6]))
    fecha = pd.Timestamp("2026-11-01") + pd.Timedelta(days=int(rng.integers(30)))
    filas.append({"venta_id": 1001 + i, "fecha": fecha.date().isoformat(), "producto": nombre,
                  "categoria": cat, "cantidad": cant, "precio_unitario": precio,
                  "total": round(cant * precio, 2)})
# Una compra grande, para que la respuesta sea clara
filas[137].update({"producto": "Aceite 1 L", "categoria": "Abarrotes", "cantidad": 12,
                   "precio_unitario": 9.9, "total": 118.8})
c1 = pd.DataFrame(filas)
c1.to_csv(OUT / "caso1_ventas_bodega.csv", index=False)
casos.append({
    "id": 1, "narracion": "Es mi primer día en Andes Data. Tengo escritorio, una taza de café y un archivo de Doña Rosa esperándome. Respiro hondo: yo sé de tablas, esto lo puedo hacer.", "titulo": "Primer día", "cliente": "Bodega Doña Rosa", "tipo_datos": "ficticio",
    "archivo": "caso1_ventas_bodega.csv",
    "ticket": "¡Te damos la bienvenida a Andes Data! Para empezar suave: Doña Rosa nos mandó las ventas de su bodega de noviembre. "
              "Quiere saber dos cosas: ¿cuántas ventas registró en total? y ¿cuál fue la venta más alta (en soles)?",
    "leccion": [
        "En Excel abres un archivo con doble clic. En Python lo abrimos con pandas, una librería para trabajar con tablas.",
        "pd.read_csv('archivo.csv') lee el archivo y lo guarda en una tabla. A esa tabla la llamamos df (de 'data frame').",
        "df.head() muestra las primeras 5 filas, como mirar el inicio de tu hoja.",
        "len(df) te dice cuántas filas tiene la tabla, como ver el número de la última fila en Excel.",
        "df['total'].max() busca el valor más alto de la columna total, igual que =MAX(G:G) en Excel.",
    ],
    "codigo_inicial": "import pandas as pd\n\ndf = pd.read_csv('caso1_ventas_bodega.csv')\ndf.head()\n\n"
                      "# Pregunta 1: ¿cuántas ventas hay?\nrespuesta_1 = ___\n\n"
                      "# Pregunta 2: ¿cuál fue la venta más alta?\nrespuesta_2 = ___\n",
    "pistas": [
        "Para contar filas usa len(df).",
        "Para el valor más alto de una columna: df['nombre_columna'].max()",
        "Casi listo: respuesta_1 = len(df) y respuesta_2 = df['total'].___()",
    ],
    "solucion": "import pandas as pd\ndf = pd.read_csv('caso1_ventas_bodega.csv')\nrespuesta_1 = len(df)\nrespuesta_2 = df['total'].max()\n",
    "respuestas": {"respuesta_1": int(len(c1)), "respuesta_2": float(c1["total"].max())},
    "felicitacion": "¡Excelente primer día! Ya sabes abrir una tabla y sacarle datos con Python.",
})

# ---------- Caso 2: Los pedidos perdidos (ficticio) ----------
ciudades = {"Lima": 0.08, "Bogotá": 0.10, "Ciudad de México": 0.07, "Santiago": 0.09, "Buenos Aires": 0.19}
pesos = np.array([0.24, 0.2, 0.22, 0.16, 0.18])
filas = []
for i in range(1000):
    ciudad = rng.choice(list(ciudades), p=pesos)
    cancelado = rng.random() < ciudades[ciudad]
    fecha = pd.Timestamp("2026-10-01") + pd.Timedelta(days=int(rng.integers(31)), hours=int(rng.integers(10, 23)))
    filas.append({"pedido_id": f"P-{5000 + i}", "fecha": fecha.isoformat(sep=" "), "ciudad": ciudad,
                  "estado": "Cancelado" if cancelado else "Entregado",
                  "monto_usd": round(float(rng.uniform(5, 60)), 2),
                  "minutos_entrega": None if cancelado else int(rng.integers(15, 75))})
c2 = pd.DataFrame(filas)
c2.to_csv(OUT / "caso2_pedidos_delivery.csv", index=False)
canc = c2[c2["estado"] == "Cancelado"]["ciudad"].value_counts()
casos.append({
    "id": 2, "narracion": "Ya me siento en confianza. Carla me reenvió un correo urgente de RápidoYa. Si encuentro dónde se pierden los pedidos, les resuelvo un problema grande.", "titulo": "Los pedidos perdidos", "cliente": "RápidoYa (app de delivery)", "tipo_datos": "ficticio",
    "archivo": "caso2_pedidos_delivery.csv",
    "ticket": "RápidoYa reparte comida en 5 ciudades y está perdiendo clientes por pedidos cancelados. "
              "¿En qué ciudad hubo más pedidos cancelados en octubre, y cuántos fueron?",
    "leccion": [
        "Filtrar en Python es como usar el autofiltro de Excel: te quedas solo con las filas que cumplen una condición.",
        "df[df['estado'] == 'Cancelado'] devuelve solo los pedidos cancelados. Ojo: se usan dos signos igual (==) para comparar.",
        "Guarda el resultado en una tabla nueva, por ejemplo: cancelados = df[df['estado'] == 'Cancelado']",
        "cancelados['ciudad'].value_counts() cuenta cuántas veces aparece cada ciudad, ordenado de mayor a menor. Es como un CONTAR.SI para cada ciudad.",
        "Para leer el primer resultado: .index[0] da el nombre y .iloc[0] da el número.",
    ],
    "codigo_inicial": "import pandas as pd\n\ndf = pd.read_csv('caso2_pedidos_delivery.csv')\n\n"
                      "# Paso 1: quédate solo con los pedidos cancelados\ncancelados = df[df['estado'] == ___]\n\n"
                      "# Paso 2: cuenta los cancelados por ciudad\nconteo = cancelados['ciudad'].___()\nconteo\n\n"
                      "# Paso 3: escribe tus respuestas\nrespuesta_1 = ___   # nombre de la ciudad, entre comillas\nrespuesta_2 = ___   # cantidad de cancelados\n",
    "pistas": [
        "El valor que buscas en la columna estado es 'Cancelado', con comillas y mayúscula inicial.",
        "La función que cuenta valores repetidos es value_counts().",
        "Casi listo: respuesta_1 = conteo.index[0] y respuesta_2 = conteo.iloc[0]",
    ],
    "solucion": "import pandas as pd\ndf = pd.read_csv('caso2_pedidos_delivery.csv')\ncancelados = df[df['estado'] == 'Cancelado']\nconteo = cancelados['ciudad'].value_counts()\nrespuesta_1 = conteo.index[0]\nrespuesta_2 = conteo.iloc[0]\n",
    "respuestas": {"respuesta_1": str(canc.index[0]), "respuesta_2": int(canc.iloc[0])},
    "felicitacion": "¡Bien visto! Filtrar y contar es lo que más vas a hacer como analista.",
})

# ---------- Caso 3: Datos sucios (real, ensuciado a propósito) ----------
pop = pd.read_csv(SRC / "population.csv")
pop = pop[pop["Country Code"].isin(PAISES) & pop["Year"].between(2015, 2024)].copy()
pop["pais"] = pop["Country Code"].map(PAISES)
limpio = pop[["pais", "Year", "Value"]].rename(columns={"Year": "anio", "Value": "poblacion"}).reset_index(drop=True)
sucio = limpio.copy()
sucio["poblacion"] = sucio["poblacion"].map(lambda v: f"{int(v):,}")       # números como texto: "33,845,617"
idx = rng.choice(len(sucio), 40, replace=False)
sucio.loc[idx[:20], "pais"] = sucio.loc[idx[:20], "pais"].map(lambda s: f"  {s} ")   # espacios de más
sucio.loc[idx[20:], "pais"] = sucio.loc[idx[20:], "pais"].str.upper()                # MAYÚSCULAS
dup = sucio.sample(8, random_state=3)                                                   # filas repetidas
vacias = pd.DataFrame([{"pais": None, "anio": None, "poblacion": None}] * 4)            # filas vacías
sucio = pd.concat([sucio, dup, vacias]).sample(frac=1, random_state=4).reset_index(drop=True)
sucio["anio"] = sucio["anio"].astype("Int64")
sucio.to_csv(OUT / "caso3_poblacion_sucia.csv", index=False)
total_2024 = int(limpio[limpio["anio"] == 2024]["poblacion"].sum())
casos.append({
    "id": 3, "narracion": "Hoy me tocó el archivo que nadie quería: población con comas, espacios y filas repetidas. Diego dice que limpiar datos es la mitad del trabajo. Vamos a ver.", "titulo": "Datos sucios", "cliente": "Red de municipios de América Latina", "tipo_datos": "real",
    "fuente": "Población total por país, Banco Mundial (vía github.com/datasets/population). Ensuciado a propósito para el ejercicio.",
    "archivo": "caso3_poblacion_sucia.csv",
    "ticket": "Nos pasaron la población de 19 países de América Latina (2015 a 2024), pero el sistema que la exportó la dejó hecha un desastre. "
              "Antes de usarla hay que limpiarla. Después responde: ¿cuántos países distintos hay? y ¿cuál fue la población total de todos ellos en 2024?",
    "leccion": [
        "Casi todos los datos reales vienen sucios. Limpiar es normal, no es un error tuyo.",
        "df.info() te muestra qué tipo tiene cada columna. Si poblacion sale como 'object', es texto y no se puede sumar.",
        "df = df.dropna() borra las filas vacías, como eliminar filas en blanco en Excel.",
        "df['pais'] = df['pais'].str.strip().str.title() quita espacios sobrantes y deja los nombres en formato Título (como ESPACIOS() y NOMPROPIO() en Excel).",
        "df['poblacion'] = df['poblacion'].str.replace(',', '').astype(int) quita las comas y convierte el texto en número.",
        "df = df.drop_duplicates() borra las filas repetidas, como 'Quitar duplicados' en Excel. Hazlo después de limpiar los nombres.",
    ],
    "codigo_inicial": "import pandas as pd\n\ndf = pd.read_csv('caso3_poblacion_sucia.csv')\ndf.info()\n\n"
                      "# Paso 1: borra las filas vacías\ndf = df.___()\n\n"
                      "# Paso 2: limpia los nombres de los países\ndf['pais'] = df['pais'].str.strip().str.___()\n\n"
                      "# Paso 3: convierte la población en número\ndf['poblacion'] = df['poblacion'].str.replace(',', '').astype(___)\n\n"
                      "# Paso 4: borra las filas repetidas\ndf = df.___()\n\n"
                      "# Respuestas\nrespuesta_1 = df['pais'].nunique()\nrespuesta_2 = df[df['anio'] == 2024]['poblacion'].___()\n",
    "pistas": [
        "Los nombres de las funciones están en la lección: dropna, title, int y drop_duplicates.",
        "Para sumar una columna se usa .sum(), igual que =SUMA() en Excel.",
        "Si respuesta_1 te da más de 19, revisa el paso 2: algún nombre sigue con espacios o en MAYÚSCULAS.",
    ],
    "solucion": "import pandas as pd\ndf = pd.read_csv('caso3_poblacion_sucia.csv')\ndf = df.dropna()\ndf['pais'] = df['pais'].str.strip().str.title()\ndf['poblacion'] = df['poblacion'].str.replace(',', '').astype(int)\ndf = df.drop_duplicates()\nrespuesta_1 = df['pais'].nunique()\nrespuesta_2 = df[df['anio'] == 2024]['poblacion'].sum()\n",
    "respuestas": {"respuesta_1": int(limpio["pais"].nunique()), "respuesta_2": total_2024},
    "felicitacion": "¡Datos limpios! Esta es la parte del trabajo que nadie ve, pero de la que depende todo lo demás.",
})

# ---------- Caso 4: El precio de la canasta (real) ----------
cpi = pd.read_csv(SRC / "cpi.csv")
cpi = cpi[cpi["Country Code"].isin(PAISES) & cpi["Year"].between(2015, 2024)].copy()
cpi["pais"] = cpi["Country Code"].map(PAISES)
c4 = cpi[["pais", "Year", "CPI"]].rename(columns={"Year": "anio", "CPI": "ipc"})
c4["ipc"] = c4["ipc"].round(2)
c4 = c4.sort_values(["pais", "anio"]).reset_index(drop=True)
c4.to_csv(OUT / "caso4_precios_ipc.csv", index=False)
t = c4.pivot_table(index="pais", columns="anio", values="ipc")
t["aumento_pct"] = (t[2024] / t[2019] - 1) * 100
top = t["aumento_pct"].sort_values(ascending=False)
casos.append({
    "id": 4, "narracion": "Me invitaron a una reunión con un cliente de verdad. Quieren saber dónde subieron más los precios. Voy a hacer mi primera tabla dinámica en Python.", "titulo": "El precio de la canasta", "cliente": "Cadena de supermercados regional", "tipo_datos": "real",
    "fuente": "Índice de precios al consumidor (2010 = 100), Banco Mundial (vía github.com/datasets/cpi).",
    "archivo": "caso4_precios_ipc.csv",
    "ticket": "Una cadena de supermercados quiere saber en qué país los precios subieron más en los últimos años, para revisar sus márgenes. "
              "Con el índice de precios (IPC) de cada país, dime: ¿qué país tuvo el mayor aumento de precios entre 2019 y 2024? ¿De cuánto fue, en porcentaje?",
    "leccion": [
        "El IPC mide cuánto cuestan las cosas. Si pasa de 100 a 130, los precios subieron 30%.",
        "La tabla viene 'larga': una fila por país y año. Para comparar años es mejor tenerla 'ancha', con un año por columna.",
        "df.pivot_table(index='pais', columns='anio', values='ipc') hace exactamente eso. Es una tabla dinámica de Excel: filas = país, columnas = año, valores = ipc.",
        "Con la tabla ancha, crea una columna nueva: t['aumento_pct'] = (t[2024] / t[2019] - 1) * 100",
        "t['aumento_pct'].sort_values(ascending=False) ordena de mayor a menor, como ordenar de Z a A en Excel.",
    ],
    "codigo_inicial": "import pandas as pd\n\ndf = pd.read_csv('caso4_precios_ipc.csv')\n\n"
                      "# Paso 1: tabla dinámica con un año por columna\nt = df.pivot_table(index='pais', columns='anio', values=___)\n\n"
                      "# Paso 2: calcula el aumento entre 2019 y 2024\nt['aumento_pct'] = (t[___] / t[___] - 1) * 100\n\n"
                      "# Paso 3: ordena de mayor a menor\nranking = t['aumento_pct'].sort_values(ascending=___)\nranking\n\n"
                      "# Respuestas\nrespuesta_1 = ___   # nombre del país\nrespuesta_2 = ___   # aumento en %, redondeado a 1 decimal\n",
    "pistas": [
        "En el paso 1, values es el nombre de la columna con los números: 'ipc'.",
        "Para ordenar de mayor a menor, ascending=False.",
        "Casi listo: respuesta_1 = ranking.index[0] y respuesta_2 = round(ranking.iloc[0], 1)",
    ],
    "solucion": "import pandas as pd\ndf = pd.read_csv('caso4_precios_ipc.csv')\nt = df.pivot_table(index='pais', columns='anio', values='ipc')\nt['aumento_pct'] = (t[2024] / t[2019] - 1) * 100\nranking = t['aumento_pct'].sort_values(ascending=False)\nrespuesta_1 = ranking.index[0]\nrespuesta_2 = round(ranking.iloc[0], 1)\n",
    "respuestas": {"respuesta_1": str(top.index[0]), "respuesta_2": round(float(top.iloc[0]), 1)},
    "tolerancia": {"respuesta_2": 0.15},
    "felicitacion": "¡Muy bien! Acabas de hacer una tabla dinámica en Python.",
})

# ---------- Caso 5: Informe para la gerencia (real) ----------
gdp = pd.read_csv(SRC / "gdp.csv"); gdp = gdp[gdp["Country Code"].isin(PAISES) & (gdp["Year"] == 2024)]
popn = pd.read_csv(SRC / "population.csv"); popn = popn[popn["Country Code"].isin(PAISES) & (popn["Year"] == 2024)]
c5 = pd.DataFrame({"codigo": list(PAISES)})
c5["pais"] = c5["codigo"].map(PAISES)
c5 = c5.merge(popn[["Country Code", "Value"]].rename(columns={"Country Code": "codigo", "Value": "poblacion"}), how="left")
c5 = c5.merge(gdp[["Country Code", "Value"]].rename(columns={"Country Code": "codigo", "Value": "pib_usd"}), how="left")
c5["pib_usd"] = c5["pib_usd"].round(0)
c5 = c5[["pais", "poblacion", "pib_usd"]]
c5.to_csv(OUT / "caso5_paises_2024.csv", index=False)
x = c5.dropna().copy(); x["pib_per_capita"] = x["pib_usd"] / x["poblacion"]
elegidos = x[x["poblacion"] > 10_000_000].sort_values("pib_per_capita", ascending=False)
casos.append({
    "id": 5, "narracion": "Es mi primer informe para la gerencia. Si mi recomendación convence, quizás me asciendan. Me tiemblan un poco las manos, pero ya sé lo que hago.", "titulo": "Informe para la gerencia", "cliente": "Nubecita (startup de software)", "tipo_datos": "real",
    "fuente": "PIB en dólares corrientes y población total 2024, Banco Mundial (vía github.com/datasets/gdp y github.com/datasets/population).",
    "archivo": "caso5_paises_2024.csv",
    "ticket": "Caso final del bloque. Nubecita quiere abrir su primera oficina fuera de casa. Busca un país grande (más de 10 millones de habitantes) "
              "donde la gente tenga más poder de compra. ¿Qué país les recomiendas según el PIB por persona? Haz un gráfico de barras y escribe tu recomendación en 1 a 3 frases.",
    "leccion": [
        "El PIB per cápita es el PIB dividido entre la población: cuánto produce el país por persona. Sirve para comparar países de distinto tamaño.",
        "Crear una columna calculada es como escribir una fórmula en una columna nueva de Excel: df['pib_per_capita'] = df['pib_usd'] / df['poblacion']",
        "Un país no tiene dato de PIB (está vacío). df.dropna() lo deja fuera para no confundir el cálculo.",
        "Puedes combinar filtro y orden: df[df['poblacion'] > 10_000_000].sort_values('pib_per_capita', ascending=False)",
        "Para graficar: tabla.plot(kind='bar', x='pais', y='pib_per_capita'). Es como insertar un gráfico de columnas en Excel.",
    ],
    "codigo_inicial": "import pandas as pd\n\ndf = pd.read_csv('caso5_paises_2024.csv')\n\n"
                      "# Paso 1: quita el país sin datos\ndf = df.___()\n\n"
                      "# Paso 2: calcula el PIB por persona\ndf['pib_per_capita'] = df['pib_usd'] / df[___]\n\n"
                      "# Paso 3: quédate con los países grandes y ordénalos\ngrandes = df[df['poblacion'] > ___].sort_values('pib_per_capita', ascending=False)\ngrandes\n\n"
                      "# Paso 4: haz el gráfico\ngrandes.plot(kind='bar', x='pais', y='pib_per_capita')\n\n"
                      "# Respuesta y recomendación\nrespuesta_1 = ___   # nombre del país\nrecomendacion = \"___\"\n",
    "pistas": [
        "10 millones se escribe 10_000_000 (los guiones bajos solo ayudan a leer el número).",
        "La población está en la columna 'poblacion'.",
        "Casi listo: respuesta_1 = grandes['pais'].iloc[0]. En la recomendación menciona el país y su PIB por persona.",
    ],
    "solucion": "import pandas as pd\ndf = pd.read_csv('caso5_paises_2024.csv')\ndf = df.dropna()\ndf['pib_per_capita'] = df['pib_usd'] / df['poblacion']\ngrandes = df[df['poblacion'] > 10_000_000].sort_values('pib_per_capita', ascending=False)\ngrandes.plot(kind='bar', x='pais', y='pib_per_capita')\nrespuesta_1 = grandes['pais'].iloc[0]\n",
    "respuestas": {"respuesta_1": str(elegidos["pais"].iloc[0])},
    "bonus_recomendacion": {"debe_mencionar": [str(elegidos["pais"].iloc[0])], "puntos": 20},
    "felicitacion": "¡Terminaste el primer bloque! Entregaste tu primer informe a la gerencia.",
})

(OUT / "casos.json").write_text(json.dumps(casos, ensure_ascii=False, indent=2), encoding="utf-8")
for c in casos:
    print(c["id"], c["titulo"], c["respuestas"])
print("Ranking caso 4:\n", top.round(1).head(5))
print("Ranking caso 5:\n", elegidos[["pais", "poblacion", "pib_per_capita"]].head(5).round(0))
print("Sin PIB:", c5[c5["pib_usd"].isna()]["pais"].tolist())
print("Cancelados por ciudad:\n", canc)
