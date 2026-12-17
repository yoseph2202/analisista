using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Sonido ambiental de la oficina (Fase 3). Todos los sonidos son sintetizados por
/// tools/generar_sonidos.py, así que no dependen de grabaciones de terceros.
///  - aire acondicionado de fondo (en todo el piso)
///  - ciudad de Lima detrás del ventanal (posicional)
///  - teclados de quienes trabajan sentados (posicional)
///  - ventiladores del cuarto de servidores (posicional)
///  - tic del reloj de pared y pasos del jugador
/// El volumen general sale de Opciones (bus Master). En la computadora se atenúa la oficina.
/// Los fondos no llevan siseo agudo (sonaba a estática) y se importan sin compresión.
/// </summary>
public partial class Sonidos : Node
{
    const string Ruta = "res://assets/audio/";
    readonly List<AudioStreamPlayer3D> _oficina3D = new();
    AudioStreamPlayer? _aire;
    readonly AudioStreamWav?[] _pasos = new AudioStreamWav?[4];
    AudioStreamPlayer? _jugadorPasos;
    readonly RandomNumberGenerator _rng = new();

    static AudioStreamWav? Cargar(string nombre, bool enBucle)
    {
        var s = GD.Load<AudioStreamWav>(Ruta + nombre);
        if (s is null) return null;
        if (enBucle)
        {
            s = (AudioStreamWav)s.Duplicate();
            s.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            s.LoopBegin = 0;
            s.LoopEnd = (int)(s.GetLength() * s.MixRate);
        }
        return s;
    }

    AudioStreamPlayer3D? En(Node3D padre, Vector3 pos, string nombre, float db, float alcance, float desfase = 0)
    {
        var s = Cargar(nombre, true);
        if (s is null) return null;
        var p = new AudioStreamPlayer3D
        {
            Stream = s, Position = pos, VolumeDb = db, MaxDistance = alcance, UnitSize = 1.6f,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance, Autoplay = true,
        };
        padre.AddChild(p);
        p.Play(desfase % (float)s.GetLength());
        _oficina3D.Add(p);
        return p;
    }

    public void Armar(Oficina o, IReadOnlyDictionary<string, Persona> personas, Jugador yo)
    {
        if (DisplayServer.GetName() == "headless") return;   // pruebas sin sonido
        _rng.Seed = 7;
        _aire = new AudioStreamPlayer { Stream = Cargar("aire_acondicionado.wav", true), VolumeDb = -22, Autoplay = true };
        AddChild(_aire);
        // ventanal (pared norte)
        En(o, new Vector3(-4f, 1.6f, -Oficina.FO + 0.3f), "ciudad.wav", -17, 12);
        En(o, new Vector3(4f, 1.6f, -Oficina.FO + 0.3f), "ciudad.wav", -17, 12, 9.3f);
        // teclados de quienes están sentados (cada uno en otro punto del bucle)
        var k = 0f;
        foreach (var p in personas.Values)
            if (p.Sentado) { En(p, new Vector3(0, 0.8f, -0.35f), "teclado.wav", -24, 6, k); k += 2.7f; }
        // cuarto de servidores y reloj
        if (Oficina.Lugares.TryGetValue("servidor", out var srv)) En(o, new Vector3(srv.Mira.X, 1.2f, srv.Mira.Y), "servidor.wav", -15, 7);
        En(o, new Vector3(Oficina.AN - 0.1f, 2.2f, -2.5f), "reloj.wav", -26, 4);

        for (var i = 0; i < 4; i++) _pasos[i] = Cargar($"paso_{i + 1}.wav", false);
        _jugadorPasos = new AudioStreamPlayer { VolumeDb = -17 };
        AddChild(_jugadorPasos);
        yo.Paso += () =>
        {
            if (_jugadorPasos is null) return;
            _jugadorPasos.Stream = _pasos[_rng.RandiRange(0, 3)];
            _jugadorPasos.PitchScale = _rng.RandfRange(0.92f, 1.08f);
            _jugadorPasos.Play();
        };
    }

    AudioStreamPlayer? _sirena;

    /// <summary>Un sonido corto (pitido, generador, retumbe, éxito), opcionalmente con demora.</summary>
    public async void Efecto(string nombre, float db = -10, float demora = 0)
    {
        if (DisplayServer.GetName() == "headless") return;
        if (demora > 0) await ToSignal(GetTree().CreateTimer(demora), SceneTreeTimer.SignalName.Timeout);
        var s = Cargar(nombre + ".wav", false);
        if (s is null) return;
        var p = new AudioStreamPlayer { Stream = s, VolumeDb = db };
        AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
    }

    public void Sirena(bool si)
    {
        if (DisplayServer.GetName() == "headless") return;
        if (si && _sirena is null)
        {
            _sirena = new AudioStreamPlayer { Stream = Cargar("sirena.wav", true), VolumeDb = -16 };
            AddChild(_sirena);
            _sirena.Play();
        }
        else if (!si && _sirena is not null) { _sirena.QueueFree(); _sirena = null; }
    }

    /// <summary>En la computadora la oficina suena más baja (como con audífonos puestos).</summary>
    public void EnComputadora(bool si)
    {
        var tw = CreateTween().SetParallel();
        foreach (var p in _oficina3D) tw.TweenProperty(p, "volume_db", p.VolumeDb + (si ? -8 : 8), 0.6);
        if (_aire is not null) tw.TweenProperty(_aire, "volume_db", si ? -29 : -22, 0.6);
    }
}
