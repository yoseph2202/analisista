"""Pruebas del proceso de Python. Correr con:  python -m pytest python_worker/tests -q"""
import json
import os
import subprocess
import sys
import time
from pathlib import Path

import pytest

RAIZ = Path(__file__).resolve().parents[2]
WORKER = RAIZ / "python_worker" / "worker.py"
DATOS = RAIZ / "data" / "csv"
CASOS = json.loads((RAIZ / "data" / "cases.json").read_text(encoding="utf-8"))
# Para probar el Python incluido en el juego: ANALISISTA_TEST_PYTHON=ruta/a/python.exe
PYTHON = os.environ.get("ANALISISTA_TEST_PYTHON") or sys.executable


class Worker:
    def __init__(self, env=None):
        entorno = {**os.environ, "PYTHONUTF8": "1", "PYTHONIOENCODING": "utf-8", **(env or {})}
        self.p = subprocess.Popen([PYTHON, "-I", "-X", "utf8", "-u", str(WORKER)], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                  stderr=subprocess.DEVNULL, text=True, encoding="utf-8", bufsize=1, env=entorno)
        self.n = 0

    def pedir(self, tipo, **kw):
        self.n += 1
        self.p.stdin.write(json.dumps({"v": 1, "id": self.n, "tipo": tipo, **kw}) + "\n")
        self.p.stdin.flush()
        r = json.loads(self.p.stdout.readline())
        assert r["id"] == self.n and r["v"] == 1
        return r

    def ejecutar(self, codigo):
        return self.pedir("ejecutar", codigo=codigo, datos=str(DATOS))

    def cerrar(self):
        self.p.kill()
        self.p.wait()


@pytest.fixture(scope="module")
def w():
    x = Worker()
    yield x
    x.cerrar()


def compara(esperado, dado, tol):
    if isinstance(esperado, (int, float)):
        return abs(float(dado) - esperado) <= tol
    return str(dado).strip().lower() == str(esperado).strip().lower()


def test_acentos_ida_y_vuelta(w):
    r = w.ejecutar("print('Pequeño café en Perú: ñ á é í ó ú ü ¿¡')\nrespuesta_1 = 'año'")
    assert r["salidas"][0]["texto"] == "Pequeño café en Perú: ñ á é í ó ú ü ¿¡"
    assert r["vars"]["respuesta_1"] == "año"


def test_hola(w):
    r = w.pedir("hola")
    assert r["estado"] == "done" and r["pandas"]


@pytest.mark.parametrize("caso", CASOS, ids=[f"caso{c['id']}" for c in CASOS])
def test_solucion_de_cada_caso_da_las_respuestas(w, caso):
    r = w.ejecutar(caso["solucion"])
    assert r["error"] is None, r["error"]
    for k, esperado in caso["respuestas"].items():
        tol = caso.get("tolerancia", {}).get(k, max(0.01, abs(esperado) * 1e-6) if isinstance(esperado, (int, float)) else 0)
        assert compara(esperado, r["vars"][k], tol), (k, r["vars"].get(k), esperado)


@pytest.mark.parametrize("caso", CASOS, ids=[f"caso{c['id']}" for c in CASOS])
def test_codigo_inicial_avisa_el_espacio_vacio(w, caso):
    r = w.ejecutar(caso["codigo_inicial"])
    # el código inicial tiene ___ : debe dar un error explicable con número de línea, nunca colgarse
    assert r["error"] is not None and r["error"]["linea"], r


def test_tabla_y_print(w):
    r = w.ejecutar("import pandas as pd\ndf = pd.read_csv('caso1_ventas_bodega.csv')\nprint('hola')\ndf")
    tipos = [s["tipo"] for s in r["salidas"]]
    assert tipos == ["texto", "tabla"]
    assert len(r["salidas"][1]["filas"]) == 50 and "200" in r["salidas"][1]["nota"]


def test_error_con_linea(w):
    r = w.ejecutar("x = 1\ny = x + 'a'\n")
    assert r["error"]["tipo"] == "TypeError" and r["error"]["linea"] == 2


def test_error_de_sintaxis(w):
    r = w.ejecutar("print('hola'\n")
    assert r["error"]["tipo"] == "SyntaxError" and r["error"]["linea"] == 1


def test_archivo_inexistente(w):
    r = w.ejecutar("import pandas as pd\npd.read_csv('no_existe.csv')")
    assert r["error"]["tipo"] == "FileNotFoundError"


def test_print_masivo_se_corta(w):
    r = w.ejecutar("for i in range(200000):\n    print('fila', i)")
    assert len(r["salidas"][0]["texto"]) < 21_000


def test_grafico(w):
    r = w.ejecutar("import pandas as pd\ndf = pd.read_csv('caso1_ventas_bodega.csv')\ndf['total'].plot()")
    assert any(s["tipo"] == "imagen" for s in r["salidas"]), r


def test_no_escribe_en_la_carpeta_de_datos(w):
    antes = sorted(p.name for p in DATOS.iterdir())
    w.ejecutar("open('basura.txt','w').write('x')")
    assert sorted(p.name for p in DATOS.iterdir()) == antes


def test_bucle_infinito_se_cancela_matando_el_proceso():
    x = Worker()
    x.n += 1
    x.p.stdin.write(json.dumps({"v": 1, "id": x.n, "tipo": "ejecutar", "codigo": "while True: pass"}) + "\n")
    x.p.stdin.flush()
    time.sleep(1.0)
    assert x.p.poll() is None      # sigue corriendo: el juego debe matarlo
    x.cerrar()
    assert x.p.poll() is not None
    y = Worker()                   # y uno nuevo funciona
    assert y.pedir("hola")["estado"] == "done"
    y.cerrar()


def test_cierre_inesperado_se_detecta():
    x = Worker()
    x.p.stdin.write(json.dumps({"v": 1, "id": 1, "tipo": "ejecutar", "codigo": "import os\nos._exit(3)"}) + "\n")
    x.p.stdin.flush()
    assert x.p.stdout.readline() == ""   # EOF: el juego lo detecta y reinicia
    x.p.wait()
    assert x.p.returncode == 3


# ---------- protecciones (Fase 2) ----------

def test_no_se_pueden_tocar_los_csv_originales(w):
    datos = str(DATOS)
    r = w.ejecutar(f"import os\nopen(r'{os.path.join(datos, 'caso1_ventas_bodega.csv')}', 'w').write('x')")
    assert r["error"]["tipo"] == "PermissionError"
    assert "protegida" in r["error"]["mensaje"]
    r = w.ejecutar(f"import os\nos.remove(r'{os.path.join(datos, 'caso1_ventas_bodega.csv')}')")
    assert r["error"]["tipo"] == "PermissionError"
    r = w.ejecutar(f"import pandas as pd\npd.read_csv(r'{os.path.join(datos, 'caso1_ventas_bodega.csv')}')")
    assert r["error"]["tipo"] == "PermissionError"
    # la copia de trabajo sí se puede usar, y hasta sobrescribir
    r = w.ejecutar("import pandas as pd\ndf = pd.read_csv('caso1_ventas_bodega.csv')\ndf.head(1).to_csv('caso1_ventas_bodega.csv')\nrespuesta_1 = len(pd.read_csv('caso1_ventas_bodega.csv'))")
    assert r["error"] is None and r["vars"]["respuesta_1"] == 1
    # y el original sigue intacto
    r = w.ejecutar("import pandas as pd\nrespuesta_1 = len(pd.read_csv('caso1_ventas_bodega.csv'))")
    assert r["vars"]["respuesta_1"] == 200


def test_temporales_dentro_de_la_base_y_se_borran(tmp_path):
    base = tmp_path / "tmpbase"
    w = Worker(env={"ANALISISTA_TMP": str(base)})
    try:
        r = w.ejecutar("import os\nrespuesta_1 = os.getcwd()")
        assert str(base) in r["vars"]["respuesta_1"]
        assert base.exists() and list(base.iterdir()) == []   # la carpeta de la ejecución ya se borró
        w.pedir("adios")
        w.p.wait(timeout=10)
    finally:
        w.cerrar()
    assert not base.exists()   # al despedirse borra su carpeta temporal


def test_el_worker_muere_si_el_juego_desaparece(tmp_path):
    padre = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(60)"])
    w = Worker(env={"ANALISISTA_PADRE": str(padre.pid)})
    try:
        w.p.stdin.write(json.dumps({"v": 1, "id": 1, "tipo": "ejecutar", "codigo": "while True: pass", "datos": str(DATOS)}) + "\n")
        w.p.stdin.flush()
        padre.kill()
        padre.wait()
        w.p.wait(timeout=10)
        assert w.p.returncode == 0
    finally:
        if w.p.poll() is None:
            w.p.kill()
