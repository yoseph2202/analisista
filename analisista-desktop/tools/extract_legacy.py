"""Extrae los datos y modelos 3D del juego HTML original SIN ejecutarlo.

Lee el HTML como texto, busca los bloques <script id="datos"> y <script id="modelosSrc">,
y escribe:
  data/cases.json                         los 5 casos, tal cual estaban
  data/csv/*.csv                          los CSV, byte a byte
  assets/models/original-extracted/*.glb  los 16 modelos GLB
  data/manifest-legacy.json               inventario con SHA-256, tamaños y datos de cada GLB

Uso:
  python tools/extract_legacy.py RUTA/analisista-3d.html [--comparar RUTA/repo_original]

Con --comparar verifica que lo extraído sea idéntico a casos/ y modelos/ del prototipo.
Sale con código 1 si algo no coincide.
"""
import argparse
import base64
import hashlib
import json
import re
import struct
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent


def sha256(b: bytes) -> str:
    return hashlib.sha256(b).hexdigest()


def bloque(html: str, ident: str) -> str:
    m = re.search(r'<script[^>]*\bid="%s"[^>]*>' % re.escape(ident), html)
    if not m:
        raise SystemExit(f"No encontré <script id=\"{ident}\"> en el HTML")
    fin = html.find("</script>", m.end())
    return html[m.end():fin]


def info_glb(b: bytes) -> dict:
    """Valida la cabecera GLB y resume su contenido (sin depender de librerías externas)."""
    if len(b) < 20 or b[:4] != b"glTF":
        return {"valido": False, "error": "no empieza con 'glTF'"}
    version, largo = struct.unpack("<II", b[4:12])
    if version != 2:
        return {"valido": False, "error": f"versión {version}, se esperaba 2"}
    if largo != len(b):
        return {"valido": False, "error": f"largo declarado {largo} != real {len(b)}"}
    n, tipo = struct.unpack("<II", b[12:20])
    if tipo != 0x4E4F534A:
        return {"valido": False, "error": "el primer bloque no es JSON"}
    j = json.loads(b[20:20 + n])
    acc = j.get("accessors", [])
    tris = 0
    minimo, maximo = [1e9] * 3, [-1e9] * 3
    for m in j.get("meshes", []):
        for p in m.get("primitives", []):
            if p.get("mode", 4) != 4:
                continue
            if "indices" in p:
                tris += acc[p["indices"]]["count"] // 3
            else:
                tris += acc[p["attributes"]["POSITION"]]["count"] // 3
            a = acc[p["attributes"]["POSITION"]]
            if "min" in a and "max" in a:
                minimo = [min(x, y) for x, y in zip(minimo, a["min"])]
                maximo = [max(x, y) for x, y in zip(maximo, a["max"])]
    imgs = j.get("images", [])
    return {
        "valido": True,
        "generador": j.get("asset", {}).get("generator", ""),
        "mallas": len(j.get("meshes", [])),
        "materiales": [m.get("name", "") for m in j.get("materials", [])],
        "texturas": len(j.get("textures", [])),
        "imagenes": [i.get("mimeType", "") for i in imgs],
        "animaciones": [a.get("name", "") for a in j.get("animations", [])],
        "esqueletos": len(j.get("skins", [])),
        "huesos": sum(len(s.get("joints", [])) for s in j.get("skins", [])),
        "triangulos": tris,
        "caja_local_m": {"min": [round(v, 3) for v in minimo], "max": [round(v, 3) for v in maximo]} if tris else None,
    }


# Procedencia conocida de cada modelo (ver modelos/LICENCIAS.md del prototipo)
ORIGEN = {
    "potted_plant_02": ("Poly Haven", "Potted Plant 02", "Rico Cilliers"),
    "sofa_02": ("Poly Haven", "Sofa 02", "Kirill Sannikov"),
    "modern_coffee_table_01": ("Poly Haven", "Modern Coffee Table 01", "Amin"),
    "modern_arm_chair_01": ("Poly Haven", "Modern Arm Chair 01", "Vibrant Nordic"),
    "drawer_cabinet": ("Poly Haven", "Drawer Cabinet", "Ulan Cabanilla"),
    "steel_frame_shelves_01": ("Poly Haven", "Steel Frame Shelves 01", "James Ray Cock"),
    "fire_alarm": ("Poly Haven", "Fire Alarm", "Slinc"),
    "WetFloorSign_01": ("Poly Haven", "Wet Floor Sign 01", "Fran Calvente"),
    "stationery_supplies": ("Poly Haven", "Stationery Supplies", "Mateusz Sadek"),
    "persona_hombre": ("Quaternius", "Universal Base Characters (Standard): Superhero_Male_FullBody", "Quaternius"),
    "persona_mujer": ("Quaternius", "Universal Base Characters (Standard): Superhero_Female_FullBody", "Quaternius"),
}


def origen(nombre: str):
    if nombre.startswith("pelo_"):
        return ("Quaternius", "Universal Base Characters (Standard): " + nombre[5:], "Quaternius")
    return ORIGEN.get(nombre, ("DESCONOCIDO", nombre, "?"))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("html", type=Path)
    ap.add_argument("--salida", type=Path, default=RAIZ)
    ap.add_argument("--comparar", type=Path, help="carpeta del prototipo con casos/ y modelos/")
    a = ap.parse_args()

    crudo = a.html.read_bytes()
    html = crudo.decode("utf-8")
    datos = json.loads(bloque(html, "datos"))
    modelos = json.loads(bloque(html, "modelosSrc"))

    out = a.salida
    (out / "data" / "csv").mkdir(parents=True, exist_ok=True)
    (out / "assets" / "models" / "original-extracted").mkdir(parents=True, exist_ok=True)

    manifiesto = {"fuente": {"archivo": a.html.name, "bytes": len(crudo), "sha256": sha256(crudo)},
                  "casos": [], "csv": {}, "modelos": {}}

    casos = datos["casos"]
    texto_casos = json.dumps(casos, ensure_ascii=False, indent=2) + "\n"
    (out / "data" / "cases.json").write_text(texto_casos, encoding="utf-8")
    manifiesto["cases_json_sha256"] = sha256(texto_casos.encode("utf-8"))
    for c in casos:
        manifiesto["casos"].append({"id": c["id"], "titulo": c["titulo"], "archivo": c["archivo"],
                                    "respuestas": c["respuestas"], "tolerancia": c.get("tolerancia", {}),
                                    "bonus_recomendacion": c.get("bonus_recomendacion"),
                                    "lecciones": len(c["leccion"]), "pistas": len(c["pistas"])})
    for nombre, txt in datos["archivos"].items():
        b = txt.encode("utf-8")
        (out / "data" / "csv" / nombre).write_bytes(b)
        manifiesto["csv"][nombre] = {"bytes": len(b), "filas": txt.count("\n"), "sha256": sha256(b)}

    for nombre, b64 in sorted(modelos.items()):
        b = base64.b64decode(b64)
        (out / "assets" / "models" / "original-extracted" / f"{nombre}.glb").write_bytes(b)
        o = origen(nombre)
        manifiesto["modelos"][nombre] = {"bytes": len(b), "sha256": sha256(b), "origen": o[0], "titulo": o[1],
                                         "autor": o[2], "licencia": "CC0 1.0" if o[0] != "DESCONOCIDO" else "?",
                                         **info_glb(b)}

    (out / "data" / "manifest-legacy.json").write_text(json.dumps(manifiesto, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    problemas = []
    for n, m in manifiesto["modelos"].items():
        if not m["valido"]:
            problemas.append(f"modelo {n}: {m['error']}")
        if m["origen"] == "DESCONOCIDO":
            problemas.append(f"modelo {n}: origen desconocido")
    if len(casos) != 5:
        problemas.append(f"se esperaban 5 casos y hay {len(casos)}")
    for c in casos:
        if c["archivo"] not in datos["archivos"]:
            problemas.append(f"el caso {c['id']} usa {c['archivo']}, que no está en el HTML")

    if a.comparar:
        orig = json.loads((a.comparar / "casos" / "casos.json").read_text(encoding="utf-8"))
        if orig != casos:
            problemas.append("cases.json no coincide con casos/casos.json del prototipo")
        for nombre in datos["archivos"]:
            p = a.comparar / "casos" / nombre
            if sha256(p.read_bytes()) != manifiesto["csv"][nombre]["sha256"]:
                problemas.append(f"{nombre} no coincide con el original")
        for nombre, m in manifiesto["modelos"].items():
            p = a.comparar / "modelos" / f"{nombre}.glb"
            if not p.exists() or sha256(p.read_bytes()) != m["sha256"]:
                problemas.append(f"{nombre}.glb no coincide con modelos/ del prototipo")

    print(f"Casos: {len(casos)} · CSV: {len(datos['archivos'])} · Modelos GLB: {len(modelos)} "
          f"({sum(m['bytes'] for m in manifiesto['modelos'].values()) / 1048576:.1f} MB)")
    for n, m in manifiesto["modelos"].items():
        print(f"  {n:24s} {m['bytes'] / 1024:8.0f} KB  {m.get('triangulos', 0):7d} tris  "
              f"huesos={m.get('huesos', 0):3d}  anim={len(m.get('animaciones', []))}  {m['origen']}")
    if problemas:
        print("PROBLEMAS:")
        for p in problemas:
            print("  -", p)
        sys.exit(1)
    print("Todo verificado." if a.comparar else "Extracción completa.")


if __name__ == "__main__":
    main()
