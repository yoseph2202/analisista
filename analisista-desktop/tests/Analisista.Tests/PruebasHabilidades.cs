using System.Collections.Generic;
using System.IO;
using System.Linq;
using Analisista.Core;
using Analisista.Core.Soporte;
using Xunit;

namespace Analisista.Tests;

/// <summary>Fase 8: árbol de habilidades (puntos, compra, reinicio, guardado y efectos sobre el motor).</summary>
public class PruebasHabilidades
{
    static string Datos(params string[] p) => Path.Combine(new[] { System.AppContext.BaseDirectory, "data" }.Concat(p).ToArray());
    static readonly CatalogoHabilidades Arbol = CatalogoHabilidades.Leer(File.ReadAllText(Datos("habilidades.json")));
    static readonly Catalogo Cat = Catalogo.Leer(File.ReadAllText(Datos("soporte", "catalogo.json")));
    static readonly List<Caso> Casos = RepositorioCasos.Leer(File.ReadAllText(Datos("cases.json")));

    static Estado ConMisiones(int n, bool sinUltimaPista = true)
    {
        var e = new Estado();
        for (var i = 1; i <= n; i++) { var s = e.Est(i); s.Hecho = true; s.Puntos = 100; s.Pistas = sinUltimaPista ? 0 : Casos[i - 1].Pistas.Count; }
        return e;
    }

    [Fact]
    public void El_arbol_es_valido_y_tiene_cuatro_ramas_con_tres_habilidades()
    {
        Assert.Equal(4, Arbol.Ramas.Count);
        foreach (var r in Arbol.Ramas) Assert.Equal(3, Arbol.DeRama(r.Id).Count());
        // cada rama tiene una habilidad de entrada (sin requisitos ni especialidad)
        foreach (var r in Arbol.Ramas) Assert.Contains(Arbol.DeRama(r.Id), h => h.Requiere.Count == 0 && h.Especialidad is null);
        foreach (var h in Arbol.Habilidades.Where(h => h.Especialidad is not null)) Assert.Contains(h.Especialidad!, Cat.Especialidades.Keys);
    }

    [Fact]
    public void Primer_vistazo_tiene_texto_para_cada_grupo_de_fallas()
    {
        var textos = Arbol.Def("primer_vistazo")!.Textos;
        foreach (var f in Cat.Fallas) Assert.True(textos.ContainsKey($"{f.Equipo}.{f.Grupo}"), $"falta el texto de {f.Equipo}.{f.Grupo}");
        var t = new Ticket { Fallas = new() { Cat.Fallas.First(f => f.Equipo == "pc" && f.Grupo == "ram").Id } };
        Assert.Equal("las memorias RAM", Habilidades.PrimerVistazo(Arbol, Cat, t));
    }

    [Fact]
    public void Los_puntos_salen_de_misiones_soporte_ascensos_y_logros()
    {
        var e = ConMisiones(2);
        Assert.Equal(4, Habilidades.Ganados(e, Casos));   // 2 misiones + 2 sin la última pista
        Assert.Equal(2, Habilidades.Ganados(ConMisiones(2, sinUltimaPista: false), Casos));
        e.Soporte = DatosSoporte.Nuevo(Cat, 3);
        e.Soporte.Xp["redes"] = DatosSoporte.Niveles[2].xp;   // nivel 2 en redes
        e.Soporte.NivelFelicitado = 1;
        Assert.Equal(4 + 2 + 2, Habilidades.Ganados(e, Casos));
        // logro: tres jornadas seguidas sin reaperturas
        for (var d = 1; d <= 3; d++) e.Soporte.Evaluaciones.Add(new Evaluacion { Dia = d, Resueltos = 2, Reabiertos = 0 });
        Assert.Equal(new[] { "sin_reaperturas" }, Habilidades.RevisarLogros(e));
        Assert.Empty(Habilidades.RevisarLogros(e));   // una sola vez
        Assert.Equal(9, Habilidades.Ganados(e, Casos));
    }

    [Fact]
    public void Comprar_respeta_costo_requisitos_y_especialidad()
    {
        var e = ConMisiones(3);   // 6 puntos
        Assert.Equal(6, Habilidades.Disponibles(e, Casos));
        Assert.NotNull(Habilidades.Impedimento(e, Arbol, Casos, "autocompletar"));   // pide «Ojo para los datos»
        Assert.True(Habilidades.Mejorar(e, Arbol, Casos, "ojo_datos"));
        Assert.True(Habilidades.Mejorar(e, Arbol, Casos, "autocompletar"));
        Assert.False(Habilidades.Mejorar(e, Arbol, Casos, "autocompletar"));   // ya al máximo
        Assert.True(Habilidades.Mejorar(e, Arbol, Casos, "paso_ligero"));       // nivel 1: 1 punto
        Assert.True(Habilidades.Mejorar(e, Arbol, Casos, "paso_ligero"));       // nivel 2: 2 puntos
        Assert.Equal(1, Habilidades.Disponibles(e, Casos));
        Assert.Contains("Cuesta 3", Habilidades.Impedimento(e, Arbol, Casos, "paso_ligero"));
        // «Almacén al día» pide nivel 1 en hardware
        Assert.True(Habilidades.Mejorar(e, Arbol, Casos, "primer_vistazo"));
        Assert.Contains("Hardware", Habilidades.Impedimento(ConMisiones(5).Also(x => x.Hab.Niveles["primer_vistazo"] = 1), Arbol, Casos, "reposicion"));
    }

    [Fact]
    public void Reiniciar_devuelve_todo_y_conserva_los_fragmentos()
    {
        var e = ConMisiones(5);
        Habilidades.Mejorar(e, Arbol, Casos, "ojo_datos");
        Habilidades.Mejorar(e, Arbol, Casos, "fragmentos");
        Habilidades.Mejorar(e, Arbol, Casos, "fragmentos");
        e.Hab.Fragmentos["leer"] = "df = pd.read_csv('x.csv')";
        Assert.Equal(4, Habilidades.Gastados(e));
        Assert.Equal(4, Habilidades.Reiniciar(e));
        Assert.Equal(10, Habilidades.Disponibles(e, Casos));
        Assert.Equal(0, e.Nivel("fragmentos"));
        Assert.Single(e.Hab.Fragmentos);
    }

    [Fact]
    public void Partida_071_migra_a_v4_y_el_arbol_se_guarda()
    {
        const string v3 = "{\"version\":3,\"actual\":2,\"casos\":{\"1\":{\"intentos\":1,\"pistas\":0,\"hecho\":true,\"puntos\":110}},\"bonos\":{}}";
        var e = Estado.DesdeJson(v3);
        Assert.Equal(4, e.Version);
        Assert.NotNull(e.Hab);
        Assert.Equal(2, Habilidades.Disponibles(e, Casos));
        Habilidades.Mejorar(e, Arbol, Casos, "priorizar");
        e.Hab.Fragmentos["a"] = "print(1)";
        var r = Estado.DesdeJson(e.AJson());
        Assert.Equal(1, r.Nivel("priorizar"));
        Assert.Equal("print(1)", r.Hab.Fragmentos["a"]);
        // un archivo con "habilidades": null tampoco rompe nada
        Assert.NotNull(Estado.DesdeJson("{\"version\":4,\"habilidades\":null}").Hab);
    }

    [Fact]
    public void Las_habilidades_cambian_plazos_pedidos_y_reponen_el_almacen()
    {
        var e = ConMisiones(5);
        var motor = new MotorIncidentes(Cat) { Mods = () => Habilidades.Mods(e, Arbol) };
        var falla = Cat.Fallas.First(f => f.Equipo == "red").Id;
        var antes = motor.Generar(1, new OpcionesTicket { Fallas = new() { falla } })!.ObjetivoMin;
        e.Hab.Niveles["priorizar"] = 1; e.Hab.Niveles["tiempo"] = 2;   // +30 %
        Assert.Equal((int)System.Math.Round(antes * 1.3), motor.Generar(1, new OpcionesTicket { Fallas = new() { falla } })!.ObjetivoMin);

        var s = DatosSoporte.Nuevo(Cat, 5);
        s.Aprendizaje = false;
        var normal = new MotorIncidentes(Cat).Pedir(s, "ram", 1, 0);
        e.Hab.Niveles["primer_vistazo"] = 1; e.Hab.Niveles["proveedor"] = 2;   // 50 % antes
        var rapido = motor.Pedir(s, "ram", 1, 0);
        Assert.Equal(normal.LlegaMin / 2, rapido.LlegaMin, 0);

        // «Almacén al día»: lo que llega a 0 se pide solo, una vez
        var s2 = DatosSoporte.Nuevo(Cat, 6);
        s2.VioIntro = true;
        s2.Inventario["ssd_480"] = 0;
        Assert.DoesNotContain(Jornada.Avanzar(s2, motor, 1, generar: false), a => a.Tipo == "pedido_auto");
        e.Hab.Niveles["reposicion"] = 1;
        var avisos = Jornada.Avanzar(s2, motor, 1, generar: false);
        Assert.Single(avisos, a => a.Tipo == "pedido_auto");
        Assert.Single(s2.Pedidos, p => p.Item == "ssd_480");
        Assert.DoesNotContain(Jornada.Avanzar(s2, motor, 1, generar: false), a => a.Tipo == "pedido_auto");
    }

    [Fact]
    public void Priorizar_elige_la_prioridad_mas_alta_y_lo_mas_apurado()
    {
        var s = DatosSoporte.Nuevo(Cat, 7);
        s.Tickets.Add(new Ticket { Id = "HD-1", Prioridad = "media", ObjetivoMin = 60, Estado = EstadoTicket.Nuevo });
        s.Tickets.Add(new Ticket { Id = "HD-2", Prioridad = "alta", ObjetivoMin = 240, Estado = EstadoTicket.Nuevo });
        s.Tickets.Add(new Ticket { Id = "HD-3", Prioridad = "alta", ObjetivoMin = 90, Estado = EstadoTicket.Nuevo });
        s.Tickets.Add(new Ticket { Id = "HD-4", Prioridad = "critica", ObjetivoMin = 30, Estado = EstadoTicket.Escalado });
        Assert.Equal("HD-3", Habilidades.MasUrgente(s)!.Id);
    }

    [Fact]
    public void La_lectura_de_registros_distingue_errores_y_advertencias()
    {
        Assert.Equal(2, Habilidades.Gravedad("Dec 20 10:01 smbd[812]: Failed to start Samba SMB Daemon"));
        Assert.Equal(2, Habilidades.Gravedad("10:42  jperez  FALLÓ  contraseña incorrecta"));
        Assert.Equal(1, Habilidades.Gravedad("08:57 éxito desde otro país"));
        Assert.Equal(0, Habilidades.Gravedad("08:05  jperez  ÉXITO  desde 192.168.1.20"));
    }
}

static class Ext
{
    public static T Also<T>(this T x, System.Action<T> f) { f(x); return x; }
}
