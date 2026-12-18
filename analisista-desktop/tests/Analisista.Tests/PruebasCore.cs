using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Analisista.Core;
using Xunit;

namespace Analisista.Tests;

public class PruebasCore
{
    static readonly List<Caso> Casos = RepositorioCasos.Leer(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "data", "cases.json")));

    static Dictionary<string, JsonElement> Vars(string json) =>
        JsonDocument.Parse(json).RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());

    static Estado ConJugador() => new() { Jugador = new Jugador { Nombre = "Yoseph" } };

    [Fact]
    public void Cinco_casos_con_respuestas_tolerancias_y_bonus()
    {
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, Casos.Select(c => c.Id));
        Assert.Equal(200, Casos[0].Respuestas["respuesta_1"].Numero);
        Assert.Equal("Buenos Aires", Casos[1].Respuestas["respuesta_1"].Texto);
        Assert.Equal(0.15, Casos[3].Tolerancia["respuesta_2"]);
        Assert.Equal(20, Casos[4].Bonus!.Puntos);
        Assert.All(Casos, c => Assert.Equal(3, c.Pistas.Count));
    }

    [Fact]
    public void Correcto_a_la_primera_da_110_puntos()
    {
        var e = ConJugador();
        var r = Puntaje.Revisar(e, Casos[0], Vars("{\"respuesta_1\":200,\"respuesta_2\":118.8}"));
        Assert.Equal(ResultadoRevision.Tipo.Correcto, r.Resultado);
        Assert.Equal(110, r.PuntosCaso);
        Assert.True(e.Est(1).Hecho);
    }

    [Fact]
    public void Equivocarse_no_resta_y_quita_solo_el_bonus_a_la_primera()
    {
        var e = ConJugador();
        var r1 = Puntaje.Revisar(e, Casos[0], Vars("{\"respuesta_1\":199}"));
        Assert.Equal(ResultadoRevision.Tipo.Incompleto, r1.Resultado);
        Assert.Equal("Todavía no, pero vas por buen camino", r1.Titulo);
        Assert.Equal(0, e.Total());
        var r2 = Puntaje.Revisar(e, Casos[0], Vars("{\"respuesta_1\":200,\"respuesta_2\":\"118.8\"}"));
        Assert.Equal(100, r2.PuntosCaso);
    }

    [Fact]
    public void Ultima_pista_deja_el_caso_en_70()
    {
        var e = ConJugador();
        e.Est(2).Pistas = 3;
        var r = Puntaje.Revisar(e, Casos[1], Vars("{\"respuesta_1\":\"buenos aires \",\"respuesta_2\":27}"));
        Assert.Equal(80, r.PuntosCaso); // 70 + 10 a la primera
    }

    [Fact]
    public void Tolerancia_del_caso_4()
    {
        var e = ConJugador();
        Assert.Equal(ResultadoRevision.Tipo.Correcto, Puntaje.Revisar(e, Casos[3], Vars("{\"respuesta_1\":\"Uruguay\",\"respuesta_2\":43.3}")).Resultado);
        var e2 = ConJugador();
        Assert.Equal(ResultadoRevision.Tipo.Incompleto, Puntaje.Revisar(e2, Casos[3], Vars("{\"respuesta_1\":\"Uruguay\",\"respuesta_2\":43.4}")).Resultado);
    }

    [Fact]
    public void Bonus_de_recomendacion_del_caso_5()
    {
        var e = ConJugador();
        var r = Puntaje.Revisar(e, Casos[4], Vars("{\"respuesta_1\":\"Chile\",\"recomendacion\":\"Abrir en chile por su PIB\"}"));
        Assert.Equal(130, r.PuntosCaso);
        var e2 = ConJugador();
        var r2 = Puntaje.Revisar(e2, Casos[4], Vars("{\"respuesta_1\":\"Chile\",\"recomendacion\":\"___\"}"));
        Assert.Equal(110, r2.PuntosCaso);
        Assert.Contains(r2.Filas, f => f.Puntos == 0);
    }

    [Fact]
    public void Tabla_en_vez_de_valor_se_explica()
    {
        var e = ConJugador();
        var r = Puntaje.Revisar(e, Casos[0], Vars("{\"respuesta_1\":{\"_tipo\":\"tabla\"},\"respuesta_2\":118.8}"));
        Assert.Contains("tabla completa", r.Items[0].Mensaje);
    }

    [Fact]
    public void Cargos_y_ascensos()
    {
        Assert.Equal(0, Puntaje.CargoDe(299));
        Assert.Equal(1, Puntaje.CargoDe(300));
        Assert.Equal(4, Puntaje.CargoDe(9999));
        var e = ConJugador();
        e.Bonos["x"] = 250;
        var r = Puntaje.Revisar(e, Casos[0], Vars("{\"respuesta_1\":200,\"respuesta_2\":118.8}"));
        Assert.True(r.Ascenso);
    }

    [Fact]
    public void Importa_progreso_del_juego_html()
    {
        const string html = "{\"actual\":3,\"casos\":{\"1\":{\"intentos\":1,\"pistas\":0,\"hecho\":true,\"puntos\":110,\"codigo\":null,\"ticket\":true,\"narr\":true,\"paso\":3},\"2\":{\"intentos\":2,\"pistas\":1,\"hecho\":true,\"puntos\":100,\"codigo\":\"x\",\"ticket\":true}},\"vioBienvenida\":true,\"jugador\":{\"nombre\":\"Yoseph\",\"avatar\":2},\"inc\":{\"internet\":2},\"bonos\":{\"internet\":15}}";
        var e = Estado.DesdeJson(html);
        Assert.Equal(Estado.VersionActual, e.Version);   // HTML (v1) → migra a la actual
        Assert.Equal(225, e.Total());
        Assert.Equal(3, e.Pendiente(Casos)!.Id);
        var otra = Estado.DesdeJson(e.AJson());
        Assert.Equal(225, otra.Total());
        Assert.Equal("Yoseph", otra.Jugador!.Nombre);
    }

    [Fact]
    public void Conversacion_con_carla_entrega_el_ticket()
    {
        var e = ConJugador();
        var c = Conversaciones.Interactuar("carla", e, Casos)!;
        Assert.Equal(Conversacion.Accion.EntregarTicket, c.AlTerminar);
        Assert.Contains("Yoseph", c.Lineas[0].Texto);
        Assert.Equal(Casos[0].Ticket, c.Lineas[1].Texto);
        var pc = Conversaciones.Interactuar("pc", e, Casos)!;
        Assert.Equal(Conversacion.Accion.Nada, pc.AlTerminar); // sin ticket, primero Carla
        e.Est(1).Ticket = true;
        Assert.Equal(Conversacion.Accion.AbrirComputadora, Conversaciones.Interactuar("pc", e, Casos)!.AlTerminar);
    }

    [Fact]
    public void Errores_en_espanol_simple()
    {
        var x = Dato.Traducir(new ErrorPython("KeyError", 4, "'totl'", "df['totl']"), Casos[0]);
        Assert.Equal("No existe la columna 'totl' en la línea 4", x.Titulo);
        var y = Dato.Traducir(new ErrorPython("NameError", 6, "name '___' is not defined", "respuesta_1 = ___"), Casos[0]);
        Assert.StartsWith("Falta completar un espacio ___", y.Titulo);
    }

    [Fact]
    public void Dato_guia_paso_a_paso()
    {
        var c = Casos[0];
        var s = new EstadoCaso();
        Assert.Contains("Explícame", Dato.SiguientePaso(c, s, c.CodigoInicial));
        s.Paso = c.Leccion.Count;
        Assert.Contains("línea", Dato.SiguientePaso(c, s, c.CodigoInicial));
        Assert.Equal(1, Dato.PasoActual(c, s, c.CodigoInicial));
        Assert.Equal(2, Dato.PasoActual(c, s, c.Solucion));
    }
}
