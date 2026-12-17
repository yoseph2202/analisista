#!/usr/bin/env python3
"""Genera los sonidos ambientales del juego (sintetizados aquí, sin grabaciones de terceros).

  python3 tools/generar_sonidos.py      -> assets/audio/*.wav (mono, 16 bits, 44,1 kHz)

Mismo resultado siempre (semilla fija). Los bucles empalman sin clic (fundido cruzado del final
con el principio). Licencia: parte del juego (CC0, como los demás recursos propios).
"""
from pathlib import Path
import wave

import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parents[1] / "assets" / "audio"
rng = np.random.default_rng(20261215)


def pasabajos(x, corte):
    a = np.exp(-2 * np.pi * corte / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):          # filtro de un polo (suficiente y simple)
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def pasabajos_rapido(x, corte):
    # mismo filtro, vectorizado por bloques con scipy si está; si no, el lento
    try:
        from scipy.signal import lfilter
        a = np.exp(-2 * np.pi * corte / SR)
        return lfilter([1 - a], [1, -a], x)
    except ImportError:
        return pasabajos(x, corte)


def suave(x, corte, orden=4):
    """Pasabajos Butterworth en frecuencia (sin scipy): corta el siseo, que suena a estática."""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(X / np.sqrt(1 + (f / corte) ** (2 * orden)), len(x))


def pasaaltos(x, corte):
    return x - pasabajos_rapido(x, corte)


def bucle(x, fundido=1.0):
    """Hace que el final empalme con el principio."""
    n = int(fundido * SR)
    cola, cabeza = x[-n:], x[:n]
    t = np.linspace(0, 1, n)
    x = x[:-n].copy()
    x[:n] = cabeza * t + cola * (1 - t)
    return x


def normal(x, pico):
    return x / (np.max(np.abs(x)) + 1e-9) * pico


def guardar(nombre, x):
    OUT.mkdir(parents=True, exist_ok=True)
    datos = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(str(OUT / nombre), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(datos.tobytes())
    print(f"  {nombre}: {len(x) / SR:.1f} s")


def aire_acondicionado(seg=12):
    # rumor grave y suave (sin siseo): ruido marrón + soplo filtrado con pendiente fuerte + zumbido
    n = int((seg + 1) * SR)
    marron = pasaaltos(np.cumsum(rng.normal(0, 1, n)), 25)
    soplo = suave(rng.normal(0, 1, n), 380) * 0.5
    t = np.arange(n) / SR
    zumbido = 0.04 * np.sin(2 * np.pi * 120 * t) + 0.015 * np.sin(2 * np.pi * 240 * t)
    x = suave(normal(marron, 0.5) + normal(soplo, 0.35), 600) + zumbido
    return normal(bucle(x), 0.3)


def ciudad(seg=20):
    n = int((seg + 1) * SR)
    t = np.arange(n) / SR
    rumor = suave(rng.normal(0, 1, n), 220)
    rumor *= 1 + 0.35 * np.sin(2 * np.pi * t / 7.0)
    x = normal(rumor, 0.6)
    # bocinas lejanas y motos que pasan
    for inicio, f in ((3.2, 420), (11.7, 380), (15.1, 460)):
        i = int(inicio * SR); d = int(0.35 * SR)
        env = np.sin(np.linspace(0, np.pi, d)) ** 2
        b = (np.sin(2 * np.pi * f * t[:d]) + 0.4 * np.sin(2 * np.pi * f * 1.5 * t[:d])) * env * 0.08
        x[i:i + d] += pasabajos_rapido(b, 1500)
    for inicio in (6.0, 13.5):
        i = int(inicio * SR); d = int(2.5 * SR)
        f = 90 + 30 * np.sin(np.linspace(0, np.pi, d))
        fase = np.cumsum(2 * np.pi * f / SR)
        env = np.sin(np.linspace(0, np.pi, d)) ** 3
        x[i:i + d] += pasabajos_rapido(np.sign(np.sin(fase)) * env * 0.12, 600)
    return normal(bucle(suave(x, 1800, 3)), 0.4)


def clic(dur=0.03, tono=None):
    n = int(dur * SR)
    t = np.arange(n) / SR
    ruido = rng.normal(0, 1, n) * np.exp(-t * 300)
    golpe = np.sin(2 * np.pi * (tono or rng.uniform(1800, 2600)) * t) * np.exp(-t * 500) * 0.5
    return pasaaltos(ruido + golpe, 600)


def teclado(seg=8):
    n = int(seg * SR)
    x = np.zeros(n)
    t = 0.3
    while t < seg - 0.4:
        if rng.random() < 0.07:
            t += rng.uniform(0.4, 1.2)          # pausa para pensar
            continue
        c = clic(0.04) * rng.uniform(0.5, 1.0)
        if rng.random() < 0.08:
            c = clic(0.07, 900) * 1.2           # barra espaciadora
        i = int(t * SR)
        x[i:i + len(c)] += c
        t += rng.uniform(0.07, 0.2)
    return normal(suave(x, 4500, 2), 0.45)


def servidor(seg=10):
    # ventiladores: soplo grave con pendiente fuerte y tonos de motor (antes tenía mucho siseo agudo)
    n = int((seg + 1) * SR)
    t = np.arange(n) / SR
    ventilador = suave(rng.normal(0, 1, n), 650) - suave(rng.normal(0, 1, n), 120) * 0.5
    tonos = sum(a * np.sin(2 * np.pi * f * t) for f, a in ((120, 0.05), (180, 0.05), (362, 0.025), (725, 0.008)))
    x = normal(ventilador, 0.35) + tonos
    return normal(bucle(suave(x, 1500)), 0.35)


def paso(variante):
    n = int(0.22 * SR)
    t = np.arange(n) / SR
    golpe = np.sin(2 * np.pi * (70 + variante * 6) * t) * np.exp(-t * 35)
    roce = pasabajos_rapido(rng.normal(0, 1, n), 1200) * np.exp(-t * 25) * 0.5
    return normal(golpe + roce, 0.6)


def reloj():
    n = int(1.0 * SR)
    x = np.zeros(n)
    c = clic(0.02, 3200) * 0.6
    x[:len(c)] += c
    return x


def sirena(seg=4):
    n = int(seg * SR)
    t = np.arange(n) / SR
    f = 850 + 320 * np.sin(2 * np.pi * 0.5 * t)          # sube y baja (0,5 Hz -> bucle exacto de 4 s)
    fase = np.cumsum(2 * np.pi * f / SR)
    onda = 2 * (fase / (2 * np.pi) % 1) - 1                # diente de sierra
    return normal(pasabajos_rapido(onda, 3500), 0.35)


def pitido(f=1150, dur=0.2):
    n = int(dur * SR)
    t = np.arange(n) / SR
    env = np.minimum(1, t / 0.005) * np.minimum(1, (dur - t) / 0.02)
    return normal(np.sign(np.sin(2 * np.pi * f * t)) * env, 0.25)


def retumbe(seg=18):
    n = int(seg * SR)
    t = np.arange(n) / SR
    x = np.cumsum(rng.normal(0, 1, n))
    x = pasabajos_rapido(pasaaltos(x, 15), 140)
    env = np.minimum(1, t / 1.5) * np.minimum(1, (seg - t) / 3)
    crujidos = np.zeros(n)
    for _ in range(40):                                     # crujidos de estructura y objetos
        i = int(rng.uniform(1.5, seg - 3) * SR)
        c = clic(0.08, rng.uniform(200, 700)) * rng.uniform(0.2, 0.6)
        crujidos[i:i + len(c)] += c
    return normal(normal(x, 1) * env + crujidos * env, 0.8)


def generador(seg=4):
    n = int(seg * SR)
    t = np.arange(n) / SR
    f = 30 + 25 * np.minimum(1, t / 1.5)
    fase = np.cumsum(2 * np.pi * f / SR)
    motor = np.sign(np.sin(fase)) * 0.5 + np.sin(fase * 2) * 0.3
    env = np.minimum(1, t / 0.3) * np.minimum(1, (seg - t) / 1.0)
    return normal(pasabajos_rapido(motor * env, 400), 0.6)


def exito():
    n = int(0.6 * SR)
    t = np.arange(n) / SR
    x = np.zeros(n)
    for i, f in enumerate((880, 1320)):
        d = t - i * 0.14
        x += np.where(d > 0, np.sin(2 * np.pi * f * d) * np.exp(-np.maximum(d, 0) * 6), 0)
    return normal(x, 0.4)


def main():
    print("Sonidos:")
    guardar("aire_acondicionado.wav", aire_acondicionado())
    guardar("ciudad.wav", ciudad())
    guardar("teclado.wav", teclado())
    guardar("servidor.wav", servidor())
    for i in range(4):
        guardar(f"paso_{i + 1}.wav", paso(i))
    guardar("reloj.wav", reloj())
    guardar("sirena.wav", sirena())
    guardar("pitido.wav", pitido())
    guardar("retumbe.wav", retumbe())
    guardar("generador.wav", generador())
    guardar("exito.wav", exito())


if __name__ == "__main__":
    main()
