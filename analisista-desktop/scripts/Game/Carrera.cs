using Analisista.Core;

namespace Analisista.Game;

/// <summary>
/// Fase 8 en la escena: avisa cuando se ganan puntos de habilidad (misiones, niveles de soporte, ascensos o
/// logros) y lleva al jugador a la app «Mi carrera». Las reglas están en Core/Habilidades.cs.
/// </summary>
public partial class Main
{
    bool _revisandoHabilidades;

    void RevisarHabilidades()
    {
        if (_revisandoHabilidades) return;
        _revisandoHabilidades = true;
        try
        {
            var e = Juego.I.E;
            var logros = Habilidades.RevisarLogros(e);
            var ganados = Habilidades.Ganados(e, Juego.I.Casos);
            if (ganados <= e.Hab.Avisados && logros.Count == 0) return;
            var nuevos = ganados - e.Hab.Avisados;
            e.Hab.Avisados = ganados;
            Juego.I.Guardar();
            if (nuevos <= 0) return;
            var disp = Habilidades.Disponibles(e, Juego.I.Casos);
            var titulo = nuevos == 1 ? "Ganaste 1 punto de habilidad" : $"Ganaste {nuevos} puntos de habilidad";
            var texto = $"Tienes {disp} para gastar en «Mi carrera», en tu computadora.";
            if (Pc.Abierto) { Pc.Avisar(titulo, texto); Pc.Carrera.Pintar(); }
            else Hud.Notificar(titulo, texto);
        }
        finally { _revisandoHabilidades = false; }
    }
}
