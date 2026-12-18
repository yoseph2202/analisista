using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 7.1: rutina de una persona que se mueve entre oficinas con NavigationAgent3D sobre la malla horneada
/// por <see cref="Oficina"/>. Cada persona tiene una agenda (trabajar en su puesto, ir a ver a un colega y
/// conversar, tomar café, revisar un equipo). Camina a <see cref="Persona.VelocidadPaso"/> para que los pies
/// no patinen, se detiene si el jugador le habla, durante un sismo o en pausa, y retoma después.
/// </summary>
public partial class VidaOficina : Node
{
    public Main M = null!;
    public Persona Quien = null!;

    /// <summary>Una parada de la agenda: a dónde ir, hacia dónde mirar al llegar, cuánto quedarse y con quién conversar.</summary>
    public sealed record Actividad(string Nombre, Vector3 Lugar, float Giro, float MinSeg, float MaxSeg, string? ConQuien = null);

    public readonly List<Actividad> Agenda = new();
    NavigationAgent3D _agente = null!;
    readonly RandomNumberGenerator _rng = new();
    int _i = -1;
    float _espera;
    bool _yendo;
    float _tHabla;
    Persona? _companero;
    float _giroCompanero;
    Vector3 _ultimaPos;
    /// <summary>Quienes están conversando ahora entre ellos (el que fue de visita y el visitado).</summary>
    static readonly HashSet<Persona> EnCharla = new();
    float _atascado;

    /// <summary>Para pruebas: tiempos cortos.</summary>
    public bool Rapido;
    /// <summary>En la prueba automática empiezan quietas, para no estorbar las otras pruebas.</summary>
    public bool Activa = true;
    public ulong Semilla = 7;
    public string Haciendo => _i < 0 ? "" : (_yendo ? "yendo a " : "") + Agenda[_i].Nombre;
    public bool Caminando => _yendo && Quien.Velocidad > 0.05f;
    public int Llegadas { get; private set; }
    public int Conversaciones { get; private set; }

    public override void _Ready()
    {
        _rng.Seed = Semilla;
        _agente = new NavigationAgent3D
        {
            Name = "Agente", PathDesiredDistance = 0.35f, TargetDesiredDistance = 0.25f, Radius = 0.32f, Height = 1.75f,
            PathPostprocessing = NavigationPathQueryParameters3D.PathPostProcessing.Corridorfunnel, AvoidanceEnabled = false,
        };
        Quien.AddChild(_agente);
        Quien.AddToGroup("caminantes");
        _espera = Rapido ? 0.5f : _rng.RandfRange(8, 20);
    }

    bool Detenido => M.Ahora is not (Main.Modo.Oficina or Main.Modo.Computadora or Main.Modo.Taller) || Quien.EnConversacion || M.Inc.FaseSismo != 0 || GetTree().Paused;

    public void SalirYa() { if (!_yendo) _espera = 0; }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        if (Detenido || !Activa) { Quien.Velocidad = 0; if (_companero is not null || !Activa) Quien.Hablando = false; return; }
        if (_yendo) { Caminar(dt); return; }
        _espera -= dt;
        if (_companero is not null) Charlar(dt);
        if (_espera > 0 || Agenda.Count == 0) return;
        if (_companero is null && EnCharla.Contains(Quien)) return;   // me están visitando: no me voy a mitad de la charla
        TerminarCharla();
        _i = (_i + 1) % Agenda.Count;
        _agente.TargetPosition = Agenda[_i].Lugar;
        _yendo = true;
        _atascado = 0;
        _ultimaPos = Quien.GlobalPosition;
    }

    void Caminar(float dt)
    {
        var a = Agenda[_i];
        var p = Quien.GlobalPosition;
        var plano = new Vector2(a.Lugar.X - p.X, a.Lugar.Z - p.Z);
        if (_agente.IsNavigationFinished() || plano.Length() < 0.2f)
        {
            Llegar(a);
            return;
        }
        var siguiente = _agente.GetNextPathPosition();
        var d = new Vector3(siguiente.X - p.X, 0, siguiente.Z - p.Z);
        if (d.LengthSquared() < 1e-6f) { Quien.Velocidad = 0; return; }
        var vel = Quien.VelocidadPaso;
        if (plano.Length() < 0.7f) vel *= Mathf.Clamp(plano.Length() / 0.7f, 0.4f, 1);   // frena al llegar
        var paso = Mathf.Min(vel * dt, d.Length());
        var dir = d.Normalized();
        Quien.GlobalPosition = new Vector3(p.X + dir.X * paso, p.Y, p.Z + dir.Z * paso);
        Quien.Velocidad = vel;
        Quien.GiroBase = Mathf.Atan2(-dir.X, -dir.Z);   // la persona mira hacia -Z local
        // si algo la tapa (por ejemplo el jugador en una puerta), se rinde a los pocos segundos y sigue con la agenda
        _atascado = (Quien.GlobalPosition - _ultimaPos).Length() < 0.002f ? _atascado + dt : 0;
        _ultimaPos = Quien.GlobalPosition;
        if (_atascado > 4) Llegar(a);
    }

    void Llegar(Actividad a)
    {
        _yendo = false;
        Quien.Velocidad = 0;
        Quien.GiroBase = a.Giro;
        Llegadas++;
        _espera = Rapido ? 1.5f : _rng.RandfRange(a.MinSeg, a.MaxSeg);
        if (a.ConQuien is not null && M.Personas.TryGetValue(a.ConQuien, out var otro) && !otro.EnConversacion && otro.Velocidad < 0.05f
            && (otro.GlobalPosition - Quien.GlobalPosition).Length() < 2.5f)
        {
            _companero = otro;
            _giroCompanero = otro.GiroBase;
            var h = Quien.GlobalPosition - otro.GlobalPosition;
            if (!otro.Sentado) otro.GiroBase = Mathf.Atan2(-h.X, -h.Z);
            var h2 = otro.GlobalPosition - Quien.GlobalPosition;
            Quien.GiroBase = Mathf.Atan2(-h2.X, -h2.Z);
            _tHabla = 0;
            Conversaciones++;
            EnCharla.Add(Quien);
            EnCharla.Add(otro);
        }
    }

    void Charlar(float dt)
    {
        if (_companero is null) return;
        if (_companero.EnConversacion || _companero.Velocidad > 0.05f) { TerminarCharla(); return; }
        _tHabla += dt;
        // turnos de unos 3 segundos, con una pausa breve entre uno y otro
        var turno = (int)(_tHabla / 3.2f);
        var enTurno = _tHabla % 3.2f < 2.7f;
        Quien.Hablando = enTurno && turno % 2 == 0;
        _companero.Hablando = enTurno && turno % 2 == 1;
    }

    void TerminarCharla()
    {
        if (_companero is null) return;
        _companero.Hablando = false;
        if (!_companero.Sentado) _companero.GiroBase = _giroCompanero;
        Quien.Hablando = false;
        EnCharla.Remove(Quien);
        EnCharla.Remove(_companero);
        _companero = null;
    }
}
