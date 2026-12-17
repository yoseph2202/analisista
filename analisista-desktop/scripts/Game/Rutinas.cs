using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 4: vida en la oficina. De vez en cuando Diego se levanta, va a la cafetera por el pasillo,
/// se sirve un café y vuelve a su sitio. Camina a <see cref="Persona.VelocidadPaso"/> para que el ciclo
/// de pasos no patine. Se detiene si el jugador le habla, durante un sismo o con el juego en pausa,
/// y retoma después. La ruta va por pasillos libres (la prueba de humo la revisa contra las colisiones).
/// </summary>
public partial class Rutinas : Node
{
    public Main M = null!;
    public Persona Quien = null!;

    /// <summary>Ida desde el sitio de Diego hasta la cafetera (la vuelta es la misma al revés).</summary>
    public static readonly Vector3[] RutaCafe =
    {
        new(5.2f, 0, -3.95f), new(5.25f, 0, -2.7f), new(5.7f, 0, -1.6f), new(5.7f, 0, 1.3f), new(4.6f, 0, 2.1f), new(4.3f, 0, 3.4f), new(-1.0f, 0, 3.7f), new(-6.0f, 0, 3.9f), new(-7.15f, 0, 4.0f),
    };

    enum Fase { Quieto, Ida, Cafe, Vuelta }
    Fase _fase = Fase.Quieto;
    float _espera;
    int _punto;
    float _giroCasa;
    readonly RandomNumberGenerator _rng = new();
    /// <summary>Para pruebas: sale enseguida.</summary>
    public bool Rapido;

    public bool Caminando => _fase is Fase.Ida or Fase.Vuelta;
    public bool EnCafe => _fase == Fase.Cafe;
    public int Paseos { get; private set; }

    public override void _Ready()
    {
        _rng.Seed = 20261216;
        _giroCasa = Quien.GiroBase;
        _espera = _rng.RandfRange(40, 70);
    }

    bool Detenido => M.Ahora is not (Main.Modo.Oficina or Main.Modo.Computadora or Main.Modo.Taller) || Quien.EnConversacion || M.Inc.FaseSismo != 0 || GetTree().Paused;

    public void SalirYa() { if (_fase == Fase.Quieto) _espera = 0; }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        if (Detenido) { Quien.Velocidad = 0; return; }
        switch (_fase)
        {
            case Fase.Quieto:
                _espera -= dt;
                if (_espera <= 0) { _fase = Fase.Ida; _punto = 1; }
                break;
            case Fase.Cafe:
                _espera -= dt;
                if (_espera <= 0) { _fase = Fase.Vuelta; _punto = RutaCafe.Length - 2; }
                break;
            default:
                Caminar(dt);
                break;
        }
    }

    void Caminar(float dt)
    {
        var meta = RutaCafe[_punto];
        var p = Quien.GlobalPosition;
        var d = new Vector3(meta.X - p.X, 0, meta.Z - p.Z);
        var vel = Quien.VelocidadPaso;
        // frena un poco al llegar al final
        var final = _fase == Fase.Ida ? _punto == RutaCafe.Length - 1 : _punto == 0;
        if (final) vel *= Mathf.Clamp(d.Length() / 0.6f, 0.35f, 1);
        var paso = vel * dt;
        if (d.Length() <= paso)
        {
            Quien.GlobalPosition = new Vector3(meta.X, p.Y, meta.Z);
            if (!final) { _punto += _fase == Fase.Ida ? 1 : -1; return; }
            Quien.Velocidad = 0;
            if (_fase == Fase.Ida) { _fase = Fase.Cafe; _espera = Rapido ? 0.5f : 7f; Quien.GiroBase = Mathf.Pi / 2; }   // de cara a la cafetera (-X)
            else { _fase = Fase.Quieto; Paseos++; Quien.GiroBase = _giroCasa; _espera = Rapido ? 999 : _rng.RandfRange(80, 150); }
            return;
        }
        var dir = d.Normalized();
        Quien.GlobalPosition = p + dir * paso;
        Quien.Velocidad = vel;
        Quien.GiroBase = Mathf.Atan2(-dir.X, -dir.Z);   // la persona mira hacia -Z local
    }
}
