"""Proceso de Python del juego Analisista.

El juego (Godot) lo inicia como un proceso aparte y le habla con una línea JSON por mensaje:

  entrada (stdin):  {"v": 1, "id": 7, "tipo": "ejecutar", "codigo": "...", "datos": "C:/.../data/csv"}
  salida (stdout):  {"v": 1, "id": 7, "estado": "done", "salidas": [...], "error": null, "vars": {...}}

Tipos de mensaje: "hola" (devuelve versiones), "ejecutar", "adios" (termina).
El código del jugador corre en una carpeta temporal que tiene una copia de los CSV.
El límite de tiempo lo pone el juego: si se pasa, mata este proceso y abre otro.

Protecciones contra accidentes (no contra alguien que quiera saltárselas):
  - Los CSV originales y la carpeta del worker no se pueden abrir, borrar ni renombrar desde el código
    del jugador (gancho de auditoría de Python): se trabaja sobre copias.
  - Las carpetas temporales viven dentro de ANALISISTA_TMP y se borran al terminar cada ejecución;
    las que deja un proceso matado las borra el juego al arrancar o al reiniciar Python.
  - Si el juego se cierra (incluso si se cuelga), el worker se termina solo (ANALISISTA_PADRE).

Esto NO es un sandbox de seguridad: el código corre con los permisos del usuario. Ver docs/arquitectura.md.
"""
import ast
import base64
import io
import json
import os
import shutil
import sys
import tempfile
import threading
import time
import traceback

PROTOCOLO = 1
MAX_TEXTO = 20_000        # caracteres de print por ejecución
MAX_FILAS = 50            # filas de tabla que se mandan al juego
MAX_COLS = 30
MAX_IMAGENES = 4
MAX_PNG = 3_000_000       # bytes por imagen
_ARCH = "<tu código>"

# El protocolo es siempre UTF-8 con fin de línea \n. Con -I (aislado) Python ignora PYTHONUTF8 y
# PYTHONIOENCODING, y en Windows usaría la página de códigos del sistema (cp1252): se fija aquí.
sys.stdin.reconfigure(encoding="utf-8", errors="replace")
sys.stdout.reconfigure(encoding="utf-8", newline="\n")

# Canal del protocolo: se guarda antes de que el código del jugador toque sys.stdout
_canal = sys.stdout
sys.stdout = io.StringIO()

np = None
pd = None
_mpl = None
plt = None


def _cargar_pandas():
    global np, pd
    if pd is None:
        import numpy
        import pandas
        np, pd = numpy, pandas
        pd.set_option("display.max_columns", MAX_COLS)
        pd.set_option("display.width", 200)


def _activar_mpl():
    global _mpl, plt
    if _mpl is None:
        import matplotlib
        matplotlib.use("Agg")
        import matplotlib.pyplot
        import matplotlib.axes
        import matplotlib.figure
        plt = matplotlib.pyplot
        _mpl = matplotlib


def _celda(v):
    if v is None:
        return None
    if isinstance(v, np.generic):
        v = v.item()
    if isinstance(v, float) and v != v:
        return None  # NaN -> vacío
    if isinstance(v, (bool, int, float, str)):
        return v
    return str(v)


def _tabla(df, nota):
    vista = df.iloc[:MAX_FILAS, :MAX_COLS]
    return {"tipo": "tabla",
            "columnas": [str(c) for c in vista.columns],
            "indice": [str(i) for i in vista.index],
            "filas": [[_celda(x) for x in fila] for fila in vista.itertuples(index=False, name=None)],
            "nota": nota}


def _render(v):
    if v is None:
        return None
    if pd is not None and isinstance(v, pd.DataFrame):
        n = len(v)
        nota = (f"Mostrando {MAX_FILAS} de {n} filas" if n > MAX_FILAS else f"{n} filas") + f" × {v.shape[1]} columnas"
        return _tabla(v, nota)
    if pd is not None and isinstance(v, pd.Series):
        n = len(v)
        return _tabla(v.to_frame(), f"Mostrando {MAX_FILAS} de {n} valores" if n > MAX_FILAS else f"{n} valores")
    if _mpl is not None and isinstance(v, (_mpl.axes.Axes, _mpl.figure.Figure)):
        return None
    if np is not None and isinstance(v, np.ndarray) and v.dtype == object:
        return {"tipo": "texto", "texto": repr(v.tolist())[:MAX_TEXTO]}
    if np is not None and isinstance(v, np.generic):
        v = v.item()
    return {"tipo": "texto", "texto": repr(v)[:MAX_TEXTO]}


def _plano(v):
    if np is not None and isinstance(v, np.generic):
        v = v.item()
    if isinstance(v, (bool, int, float, str)) or v is None:
        return v
    if pd is not None and isinstance(v, (pd.DataFrame, pd.Series)):
        return {"_tipo": "tabla"}
    return str(v)


class _Salida(io.StringIO):
    """Junta lo que imprime el jugador, con un tope para que un print en bucle no llene la memoria."""
    def __init__(self):
        super().__init__()
        self.cortado = False

    def write(self, s):
        if self.tell() >= MAX_TEXTO:
            self.cortado = True
            return len(s)
        return super().write(s[:MAX_TEXTO - self.tell()])


def _vaciar(buf, salidas):
    t = buf.getvalue()
    if t:
        if buf.cortado:
            t += f"\n… (se muestran solo los primeros {MAX_TEXTO} caracteres)"
        salidas.append({"tipo": "texto", "texto": t.rstrip()})
        buf.seek(0)
        buf.truncate()
        buf.cortado = False


# ---------- protecciones ----------

_protegidas = set()     # carpetas reales (normalizadas) que el código del jugador no puede tocar
_jugando = False        # True solo mientras corre el código del jugador


def _norm(p):
    try:
        return os.path.normcase(os.path.realpath(os.fsdecode(p)))
    except (TypeError, ValueError, OSError):
        return ""


def proteger(ruta):
    """Protege una carpeta (con todo lo que tiene) o un archivo."""
    if ruta and os.path.exists(ruta):
        _protegidas.add(_norm(ruta))


def _dentro(p):
    r = _norm(p)
    return any(r == c or r.startswith(c + os.sep) for c in _protegidas)


_EVENTOS = {"open": 0, "os.remove": 0, "os.rmdir": 0, "os.rename": 0, "os.replace": 0, "os.chmod": 0,
            "os.truncate": 0, "shutil.rmtree": 0, "shutil.move": 0, "shutil.copyfile": 1, "os.listdir": 0,
            "os.scandir": 0, "os.mkdir": 0, "os.symlink": 1, "os.link": 1}


def _auditor(evento, args):
    if not _jugando or evento not in _EVENTOS or not args:
        return
    i = _EVENTOS[evento]
    destinos = [args[0]] + ([args[1]] if evento in ("os.rename", "os.replace", "shutil.move", "shutil.copyfile") and len(args) > 1 else [])
    if i < len(args):
        destinos.append(args[i])
    for d in destinos:
        if isinstance(d, (str, bytes, os.PathLike)) and _dentro(d):
            raise PermissionError("Esa carpeta es del juego y está protegida. Trabaja con los archivos de tu "
                                  "carpeta actual, por ejemplo pd.read_csv('" + "nombre.csv')")


sys.addaudithook(_auditor)


def _vigilar_padre():
    """Termina el worker si el juego desaparece (por ejemplo, si se cerró de golpe)."""
    try:
        pid = int(os.environ.get("ANALISISTA_PADRE", "0"))
    except ValueError:
        return
    if pid <= 0:
        return

    def vivo():
        if os.name == "nt":
            import ctypes
            k = ctypes.windll.kernel32
            h = k.OpenProcess(0x00100000, False, pid)  # SYNCHRONIZE
            if not h:
                return False
            r = k.WaitForSingleObject(h, 0)
            k.CloseHandle(h)
            return r == 0x102  # WAIT_TIMEOUT: sigue vivo
        try:
            os.kill(pid, 0)
            return True
        except ProcessLookupError:
            return False
        except PermissionError:
            return True

    def bucle():
        while True:
            time.sleep(1.0)
            if not vivo():
                _limpiar_base()
                os._exit(0)

    threading.Thread(target=bucle, daemon=True).start()


def _base_temporal():
    b = os.environ.get("ANALISISTA_TMP")
    if b:
        os.makedirs(b, exist_ok=True)
        return b
    return None


_BASE = None


def _limpiar_base():
    if _BASE and os.environ.get("ANALISISTA_TMP"):
        shutil.rmtree(_BASE, ignore_errors=True)


def _carpeta_trabajo(datos):
    d = tempfile.mkdtemp(prefix="trabajo-", dir=_BASE)
    if datos and os.path.isdir(datos):
        proteger(datos)
        for n in os.listdir(datos):
            if n.lower().endswith(".csv"):
                shutil.copy(os.path.join(datos, n), d)
    return d


def ejecutar(codigo, datos):
    if any(k in codigo for k in ("pandas", "pd.", "numpy", "np.")):
        _cargar_pandas()
    if any(k in codigo for k in ("plot", "plt", "matplotlib")):
        _cargar_pandas()
        _activar_mpl()
    if plt is not None:
        plt.close("all")
    salidas, error, ns = [], None, {"__name__": "__main__"}
    lineas = codigo.splitlines()
    try:
        arbol = ast.parse(codigo, _ARCH)
    except SyntaxError as e:
        n = e.lineno or 0
        return {"salidas": [], "vars": {}, "error": {"tipo": type(e).__name__, "linea": n, "mensaje": str(e.msg),
                                                       "texto": lineas[n - 1].strip() if 0 < n <= len(lineas) else ""}}
    cwd = os.getcwd()
    trabajo = _carpeta_trabajo(datos)
    os.chdir(trabajo)
    buf = _Salida()
    viejo = sys.stdout, sys.stderr
    sys.stdout = sys.stderr = buf
    global _jugando
    _jugando = True
    try:
        for nodo in arbol.body:
            if isinstance(nodo, ast.Expr):
                v = eval(compile(ast.Expression(nodo.value), _ARCH, "eval"), ns)
                _vaciar(buf, salidas)
                r = _render(v)
                if r:
                    salidas.append(r)
            else:
                exec(compile(ast.Module([nodo], type_ignores=[]), _ARCH, "exec"), ns)
                _vaciar(buf, salidas)
    except Exception as e:  # noqa: BLE001 - cualquier error del jugador se explica, no se cae
        _vaciar(buf, salidas)
        n = None
        for fr in traceback.extract_tb(e.__traceback__):
            if fr.filename == _ARCH:
                n = fr.lineno
        error = {"tipo": type(e).__name__, "linea": n, "mensaje": str(e),
                 "texto": lineas[n - 1].strip() if n and n <= len(lineas) else ""}
    finally:
        _jugando = False
        sys.stdout, sys.stderr = viejo
        os.chdir(cwd)
    if pd is None and "pd" in ns:
        _cargar_pandas()
    for num in (plt.get_fignums() if plt is not None else [])[:MAX_IMAGENES]:
        fig = plt.figure(num)
        w, h = fig.get_size_inches()
        if w * h > 400:  # figuras gigantes: se achican
            fig.set_size_inches(min(w, 20), min(h, 20))
        b = io.BytesIO()
        fig.savefig(b, format="png", dpi=110, bbox_inches="tight")
        if b.tell() <= MAX_PNG:
            salidas.append({"tipo": "imagen", "png": base64.b64encode(b.getvalue()).decode()})
    if plt is not None:
        plt.close("all")
    shutil.rmtree(trabajo, ignore_errors=True)
    vs = {k: _plano(v) for k, v in ns.items() if k.startswith("respuesta_") or k == "recomendacion"}
    return {"salidas": salidas, "error": error, "vars": vs}


def responder(msg):
    _canal.write(json.dumps(msg, ensure_ascii=False, default=str) + "\n")
    _canal.flush()


def main():
    global _BASE
    _BASE = _base_temporal()
    proteger(os.path.abspath(__file__))
    for extra in os.environ.get("ANALISISTA_PROTEGER", "").split(os.pathsep):
        proteger(extra)
    _vigilar_padre()
    try:
        _bucle()
    finally:
        _limpiar_base()


def _bucle():
    for linea in sys.stdin:
        linea = linea.strip()
        if not linea:
            continue
        try:
            m = json.loads(linea)
        except json.JSONDecodeError:
            responder({"v": PROTOCOLO, "id": None, "estado": "error", "mensaje": "mensaje no es JSON"})
            continue
        ident, tipo = m.get("id"), m.get("tipo")
        try:
            if tipo == "hola":
                _cargar_pandas()
                import matplotlib
                responder({"v": PROTOCOLO, "id": ident, "estado": "done", "python": sys.version.split()[0],
                           "pandas": pd.__version__, "numpy": np.__version__, "matplotlib": matplotlib.__version__})
            elif tipo == "ejecutar":
                r = ejecutar(m.get("codigo", ""), m.get("datos"))
                responder({"v": PROTOCOLO, "id": ident, "estado": "done", **r})
            elif tipo == "adios":
                responder({"v": PROTOCOLO, "id": ident, "estado": "done"})
                return
            else:
                responder({"v": PROTOCOLO, "id": ident, "estado": "error", "mensaje": f"tipo desconocido: {tipo}"})
        except Exception as e:  # noqa: BLE001 - el worker nunca se cae por un mensaje
            responder({"v": PROTOCOLO, "id": ident, "estado": "error", "mensaje": f"{type(e).__name__}: {e}"})


if __name__ == "__main__":
    main()
