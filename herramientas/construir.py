"""Une la plantilla con los casos y sus datos en un solo index.html jugable."""
import json, sys
from pathlib import Path
raiz = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent.parent
casos = json.loads((raiz / "casos" / "casos.json").read_text(encoding="utf-8"))
archivos = {c["archivo"]: (raiz / "casos" / c["archivo"]).read_text(encoding="utf-8") for c in casos}
datos = json.dumps({"casos": casos, "archivos": archivos}, ensure_ascii=False).replace("</", "<\\/")
three = (raiz / "vendor" / "three.module.min.js").read_text(encoding="utf-8")
oficina = (raiz / "src" / "oficina3d.js").read_text(encoding="utf-8")
for nombre, txt in (("three", three), ("oficina3d", oficina)):
    assert "</script" not in txt.lower() and "<!--" not in txt, nombre
html = ((raiz / "src" / "plantilla.html").read_text(encoding="utf-8")
        .replace("__THREE__", three).replace("__OFICINA3D__", oficina).replace("__DATOS__", datos))
(raiz / "index.html").write_text(html, encoding="utf-8")
print("index.html:", len(html.encode()) // 1024, "KB")
