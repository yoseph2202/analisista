using System.Collections.Generic;
using System.IO;
using System.Linq;
using Analisista.Core;
using Analisista.Core.Soporte;
using Xunit;
using Xunit.Abstractions;

namespace Analisista.Tests;

/// <summary>Fase 7: catálogo, simuladores, motor de incidentes, tickets, jornada y guardado.</summary>
public class PruebasSoporte
{
    static readonly Catalogo Cat = Catalogo.Leer(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "data", "soporte", "catalogo.json")));
    static readonly MotorIncidentes Motor = new(Cat);
    readonly ITestOutputHelper _out;
    public PruebasSoporte(ITestOutputHelper o) => _out = o;

    static Ticket Con(string falla, int semilla = 1) => Motor.Generar(semilla, new OpcionesTicket { Fallas = new() { falla } })!;
    static Ticket Sano(string equipo, int semilla = 1)
    {
        var t = Con(Cat.Fallas.First(f => f.Equipo == equipo && f.Requiere.Count == 0).Id, semilla);
        Motor.ResolverConReferencia(t);
        return t;
    }

    [Fact]
    public void El_catalogo_es_valido_y_tiene_variedad()
    {
        Assert.Equal(1, Cat.Version);
        foreach (var eq in new[] { "red", "impresora", "pc" })
        {
            Assert.True(Cat.Fallas.Count(f => f.Equipo == eq) >= 10, $"{eq} necesita al menos 10 fallas");
            Assert.Contains(Cat.Fallas, f => f.Equipo == eq && f.Dificultad == 1);
            Assert.Contains(Cat.Fallas, f => f.Equipo == eq && f.Dificultad == 3);
        }
    }

    [Fact]
    public void Cada_falla_rompe_el_equipo_y_su_solucion_lo_arregla()
    {
        foreach (var f in Cat.Fallas)
            for (var semilla = 1; semilla <= 12; semilla++)
            {
                var t = Motor.Generar(semilla, new OpcionesTicket { Fallas = new() { f.Id } });
                if (t is null || !t.Dispositivo.CumpleTodo(f.Requiere, Motor.Sim(f.Equipo))) continue;
                var antes = Motor.Verificar(t);
                Assert.False(antes.Funciona, $"{f.Id} (semilla {semilla}) no rompe nada");
                Assert.Contains(f.Id, antes.FallasPendientes);
                var errores = Motor.ResolverConReferencia(t);
                Assert.True(errores.Count == 0, $"{f.Id}: " + string.Join("; ", errores));
                var v = Motor.Verificar(t);
                Assert.True(v.Funciona, $"{f.Id} (semilla {semilla}) sigue fallando: " + string.Join(" | ", v.Problemas));
                Assert.Contains(f.Id, v.FallasResueltas);
            }
    }

    [Fact]
    public void Generacion_procedural_reproducible_y_con_solucion_alcanzable()
    {
        var combinaciones = new HashSet<string>();
        var dobles = 0;
        for (var semilla = 1; semilla <= 800; semilla++)
        {
            var op = new OpcionesTicket { ProbDoble = 0.5 };
            var t = Motor.Generar(semilla, op)!;
            var otra = Motor.Generar(semilla, new OpcionesTicket { ProbDoble = 0.5 })!;
            Assert.Equal(string.Join(",", t.Fallas), string.Join(",", otra.Fallas));
            Assert.Equal(t.Sintomas, otra.Sintomas);
            Assert.Equal(t.Dispositivo.V.OrderBy(x => x.Key), otra.Dispositivo.V.OrderBy(x => x.Key));
            combinaciones.Add(string.Join("+", t.Fallas.OrderBy(x => x)));
            if (t.Fallas.Count > 1) dobles++;
            Assert.False(Motor.Verificar(t).Funciona, $"semilla {semilla}: {string.Join(",", t.Fallas)} no rompe nada");
            var errores = Motor.ResolverConReferencia(t);
            Assert.True(errores.Count == 0, $"semilla {semilla}: " + string.Join("; ", errores));
            var v = Motor.Verificar(t);
            Assert.True(v.Funciona, $"semilla {semilla} ({string.Join(",", t.Fallas)}): " + string.Join(" | ", v.Problemas));
        }
        _out.WriteLine($"{combinaciones.Count} combinaciones distintas, {dobles} tickets con dos fallas");
        Assert.True(combinaciones.Count > 60);
        Assert.True(dobles > 100);
    }

    [Fact]
    public void Arreglar_solo_una_de_dos_fallas_es_un_diagnostico_parcial()
    {
        var t = Motor.Generar(5, new OpcionesTicket { Fallas = new() { "red_wan_puerto", "red_dns_router" } })!;
        Motor.Ejecutar(t, "red_conectar_wan", new Dictionary<string, string> { ["puerto"] = "wan" }, null, 1, 10);
        var v = Motor.Verificar(t);
        Assert.False(v.Funciona);
        Assert.Contains("red_wan_puerto", v.FallasResueltas);
        Assert.Contains("red_dns_router", v.FallasPendientes);
        Assert.Contains("ping a 8.8.8.8", "ping a 8.8.8.8");
        Assert.Contains("Respuesta desde 8.8.8.8", SimRed.Ping(t.Dispositivo, "8.8.8.8"));
        Assert.Contains("no pudo encontrar el host", SimRed.Ping(t.Dispositivo, "google.com"));
    }

    [Fact]
    public void Una_reparacion_incorrecta_no_arregla_y_se_cuenta()
    {
        var s = DatosSoporte.Nuevo(Cat, 3);
        var t = Con("pc_corriente");
        // cambia la fuente (sana) en vez de enchufar el cable
        Motor.Ejecutar(t, "pc_tapa", new Dictionary<string, string> { ["valor"] = "abierta" }, s, 1, 5);
        var r = Motor.Ejecutar(t, "pc_cambiar_fuente", null, s, 1, 6);
        Assert.True(r.Ok);
        Assert.Equal(1, t.Incorrectas);
        Assert.Equal(Cat.InventarioInicial["fuente_500w"] - 1, s.Stock("fuente_500w"));
        Assert.False(Motor.Verificar(t).Funciona);
        // sin repuestos, la acción no se hace y avisa
        var r2 = Motor.Ejecutar(t, "pc_cambiar_fuente", null, s, 1, 7);
        Assert.False(r2.Ok);
        Assert.True(r2.FaltaRepuesto);
    }

    [Fact]
    public void Una_accion_mal_hecha_puede_romper_algo_que_andaba()
    {
        var t = Sano("red");
        Assert.True(Motor.Verificar(t).Funciona);
        var r = Motor.Ejecutar(t, "red_pc_estatica", new Dictionary<string, string> { ["ip"] = t.Dispositivo.Sustituir("{subred}.60"), ["mascara"] = "255.255.255.0", ["gateway"] = "10.9.9.9", ["dns"] = "8.8.8.8" }, null, 1, 1);
        Assert.True(r.Ok, r.Mensaje);
        Assert.False(Motor.Verificar(t).Funciona);
        Assert.False(Motor.Ejecutar(t, "red_pc_estatica", new Dictionary<string, string> { ["ip"] = "300.1.1.1", ["mascara"] = "255.255.255.0", ["gateway"] = "1.1.1.1", ["dns"] = "8.8.8.8" }, null, 1, 2).Ok);
        Assert.False(Motor.Ejecutar(t, "red_pc_estatica", new Dictionary<string, string> { ["ip"] = "192.168.1.9", ["mascara"] = "255.0.255.0", ["gateway"] = "1.1.1.1", ["dns"] = "8.8.8.8" }, null, 1, 3).Ok);
    }

    [Fact]
    public void Diagnosticos_de_red_coherentes()
    {
        var t = Con("red_dhcp_apagado");
        var e = t.Dispositivo;
        Assert.Contains("169.254.", SimRed.Ipconfig(e, false));
        Assert.Contains("Error general", SimRed.Ping(Con("red_cable_cliente").Dispositivo, "8.8.8.8"));
        Assert.Contains("medios desconectados", SimRed.Ipconfig(Con("red_cable_cliente").Dispositivo, true));
        var colgado = Con("red_router_colgado").Dispositivo;
        Assert.All(SimRed.LucesRouter(colgado).Values, v => Assert.Equal("ambar", v));
        var wan = Con("red_wan_puerto").Dispositivo;
        Assert.Equal("apagado", SimRed.LucesRouter(wan)["internet"]);
        Assert.Contains("Respuesta desde " + wan["router.lan.ip"], SimRed.Ping(wan, wan["router.lan.ip"]));
        Assert.Contains("Tiempo de espera agotado", SimRed.Ping(wan, "8.8.8.8"));
        Assert.Contains("Traza incompleta", SimRed.Tracert(wan, "8.8.8.8"));
        Assert.Contains("FALLA", SimRed.ProbarCable(Con("red_wan_cable").Dispositivo, "wan"));
        Assert.Contains("Duplicado", SimRed.Ipconfig(Con("red_conflicto_ip").Dispositivo, false));
        Assert.Contains("inaccesible", SimRed.Ping(Con("red_mascara").Dispositivo, "8.8.8.8"));
        Assert.Contains("Server failed", SimRed.Nslookup(Con("red_dns_router").Dispositivo, "google.com"));
        Assert.Contains("no se reconoce", SimRed.Terminal(e, "format c:"));
        var sano = Sano("red");
        Assert.Contains("Traza completa", SimRed.Tracert(sano.Dispositivo, "google.com"));
        Assert.Contains("recibidos = 4", SimRed.Ping(sano.Dispositivo, "google.com"));
    }

    [Fact]
    public void Impresora_atascos_por_zona_y_cinta_de_sellado()
    {
        var t = Con("imp_atasco", 2);
        var zona = t.Dispositivo["imp.atasco"];
        Assert.StartsWith("Atasco de papel", SimImpresora.Panel(t.Dispositivo));
        var otra = new[] { "bandeja", "trasera", "interior" }.First(z => z != zona);
        Motor.Ejecutar(t, "imp_bandeja", new Dictionary<string, string> { ["valor"] = "abierta" }, null, 1, 1);
        Motor.Ejecutar(t, "imp_trasera", new Dictionary<string, string> { ["valor"] = "abierta" }, null, 1, 1);
        Motor.Ejecutar(t, "imp_puerta", new Dictionary<string, string> { ["valor"] = "abierta" }, null, 1, 1);
        Motor.Ejecutar(t, "imp_sacar_toner", null, null, 1, 1);
        var r = Motor.Ejecutar(t, "imp_retirar_atasco", new Dictionary<string, string> { ["zona"] = otra }, null, 1, 2);
        Assert.Contains("no hay papel atascado", r.Mensaje);
        r = Motor.Ejecutar(t, "imp_retirar_atasco", new Dictionary<string, string> { ["zona"] = zona }, null, 1, 3);
        Assert.Contains("arrugada", r.Mensaje);
        // tóner nuevo sin quitar la cinta: hojas en blanco
        var s = DatosSoporte.Nuevo(Cat, 1);
        var v = Con("imp_toner_vacio", 3);
        Assert.Equal(SimImpresora.Hoja.Tenue, SimImpresora.PaginaDePrueba(v.Dispositivo).Hoja);
        Motor.Ejecutar(v, "imp_puerta", new Dictionary<string, string> { ["valor"] = "abierta" }, s, 1, 1);
        Motor.Ejecutar(v, "imp_sacar_toner", null, s, 1, 1);
        Assert.True(Motor.Ejecutar(v, "imp_toner_nuevo", null, s, 1, 1).Ok);
        Motor.Ejecutar(v, "imp_puerta", new Dictionary<string, string> { ["valor"] = "cerrada" }, s, 1, 1);
        Assert.Equal(SimImpresora.Hoja.EnBlanco, SimImpresora.PaginaDePrueba(v.Dispositivo).Hoja);
        Assert.False(Motor.Verificar(v).Funciona);
    }

    [Fact]
    public void Computadora_arranque_pitidos_temperatura_y_bios()
    {
        Assert.False(SimPc.Encender(Con("pc_corriente").Dispositivo).Luces);
        Assert.Contains("largo", SimPc.Encender(Con("pc_ram_floja").Dispositivo).Pitidos);
        Assert.True(SimPc.Encender(Con("pc_ventilador").Dispositivo).ApagadoTermico);
        Assert.Contains(SimPc.Encender(Con("pc_arranque_red").Dispositivo).Pantalla, l => l.Contains("PXE-E61"));
        Assert.Contains(SimPc.Encender(Con("pc_sata_raid").Dispositivo).Pantalla, l => l.Contains("INACCESSIBLE_BOOT_DEVICE"));
        Assert.Contains("ERRORES", SimPc.TestMemoria(Con("pc_ram_danada").Dispositivo));
        Assert.Contains("SIN VOLTAJE", SimPc.ProbarFuente(Con("pc_fuente").Dispositivo));
        var mitad = Con("pc_ram_mitad").Dispositivo;
        Assert.Equal(SimPc.RamInstalada(mitad) / 2, SimPc.RamDetectada(mitad));
        // a la BIOS solo se entra si hay imagen
        var sinRam = Con("pc_ram_floja");
        Assert.False(Motor.Ejecutar(sinRam, "pc_bios_arranque", new Dictionary<string, string> { ["valor"] = "disco" }, null, 1, 1).Ok);
        // con la pila agotada, al desenchufar se vuelve a borrar la fecha
        var pila = Con("pc_pila");
        Motor.Ejecutar(pila, "pc_bios_fecha", null, null, 1, 1);
        Motor.Ejecutar(pila, "pc_corriente", new Dictionary<string, string> { ["valor"] = "desconectado" }, null, 1, 2);
        Assert.Equal("reiniciada", pila.Dispositivo["pc.bios.fecha"]);
        // trabajar enchufado da una advertencia de seguridad (no castiga)
        var s = DatosSoporte.Nuevo(Cat, 1);
        var rf = Con("pc_ram_floja");
        Motor.Ejecutar(rf, "pc_tapa", new Dictionary<string, string> { ["valor"] = "abierta" }, s, 1, 1);
        var r = Motor.Ejecutar(rf, "pc_reasentar_ram", new Dictionary<string, string> { ["slot"] = "1" }, s, 1, 2);
        Assert.NotNull(r.Advertencia);
    }

    [Fact]
    public void Estados_del_ticket_y_cierre()
    {
        var s = DatosSoporte.Nuevo(Cat, 9);
        s.Aprendizaje = false;
        var t = Jornada.NuevoTicket(s, Motor, new OpcionesTicket { Fallas = new() { "imp_sin_papel" }, Lugar = "impresora_datos" })!;
        Assert.Equal(EstadoTicket.Nuevo, t.Estado);
        Assert.Equal("HD-0001", t.Id);
        Motor.AnotarDiagnostico(t, "Leí el panel: «Cargue papel»", 1, 3);
        Assert.Equal(EstadoTicket.EnDiagnostico, t.Estado);
        Motor.Ejecutar(t, "imp_bandeja", new Dictionary<string, string> { ["valor"] = "abierta" }, s, 1, 4);
        Assert.Equal(EstadoTicket.EnReparacion, t.Estado);
        // cerrar antes de terminar: se cierra, pero se reabrirá
        var c = Motor.Cerrar(t, s, 1, 5);
        Assert.True(c.Cerrado);
        Assert.False(c.Funciona);
        Assert.Equal(EstadoTicket.Resuelto, t.Estado);
        Jornada.Avanzar(s, Motor, 40, generar: false);
        Assert.Equal(EstadoTicket.Reabierto, t.Estado);
        Assert.Equal(1, t.Reaperturas);
        Motor.Ejecutar(t, "imp_cargar_papel", null, s, 1, 50);
        Motor.Ejecutar(t, "imp_bandeja", new Dictionary<string, string> { ["valor"] = "cerrada" }, s, 1, 51);
        c = Motor.Cerrar(t, s, 1, 52);
        Assert.True(c.Funciona && t.Cerrado);
        Assert.True(c.Xp > 0 && c.Xp < t.Recompensa.Xp * 2);
        Assert.True(s.Xp["impresoras"] > 0);
        Assert.Contains(t.Historial, h => h.Texto.Contains("→ Reabierto"));
        foreach (var de in System.Enum.GetValues<EstadoTicket>())
            Assert.False(Ticket.Puede(de, EstadoTicket.Nuevo));
    }

    [Fact]
    public void Modo_aprendizaje_explica_y_no_cierra_si_falla()
    {
        var s = DatosSoporte.Nuevo(Cat, 2);
        var t = Jornada.NuevoTicket(s, Motor, new OpcionesTicket { Fallas = new() { "red_router_colgado" } })!;
        var c = Motor.Cerrar(t, s, 1, 3);
        Assert.False(c.Cerrado);
        Assert.Contains("Todavía no funciona", c.Mensaje);
        Assert.NotEqual(EstadoTicket.Resuelto, t.Estado);
    }

    [Fact]
    public void Escalar_al_proveedor_espera_y_vuelve()
    {
        var s = DatosSoporte.Nuevo(Cat, 4);
        var t = Jornada.NuevoTicket(s, Motor, new OpcionesTicket { Fallas = new() { "red_isp_caido" } })!;
        Motor.Ejecutar(t, "red_escalar_proveedor", null, s, s.Dia, s.Minuto);
        Assert.Equal(EstadoTicket.Escalado, t.Estado);
        var avisos = Jornada.Avanzar(s, Motor, 30, generar: false);
        Assert.Contains(avisos, a => a.Tipo == "escalado");
        Assert.Equal(EstadoTicket.EnReparacion, t.Estado);
        Assert.True(Motor.Cerrar(t, s, s.Dia, s.Minuto).Funciona);
    }

    [Fact]
    public void La_jornada_genera_tickets_dinamicos_sin_repetir_equipo_y_termina_el_dia()
    {
        var s = DatosSoporte.Nuevo(Cat, 77);
        s.Aprendizaje = false;
        var avisos = Jornada.Avanzar(s, Motor, 700);
        var nuevos = avisos.Count(a => a.Tipo == "nuevo");
        Assert.InRange(nuevos, 1, Jornada.MaxAbiertos);
        Assert.Equal(s.Abiertos.Count(), s.Abiertos.Select(t => t.Lugar).Distinct().Count());
        Assert.Contains(avisos, a => a.Tipo == "fin_dia");
        Assert.Equal(2, s.Dia);
        Assert.Contains(avisos, a => a.Tipo == "plazo");
        // la misma semilla da la misma jornada
        var s2 = DatosSoporte.Nuevo(Cat, 77);
        s2.Aprendizaje = false;
        Jornada.Avanzar(s2, Motor, 700);
        Assert.Equal(s.Tickets.Select(t => t.Id + string.Join(",", t.Fallas)), s2.Tickets.Select(t => t.Id + string.Join(",", t.Fallas)));
    }

    [Fact]
    public void Repuestos_pedidos_llegan_y_reactivan_el_ticket()
    {
        var s = DatosSoporte.Nuevo(Cat, 5);
        s.Inventario["toner"] = 0;
        var t = Jornada.NuevoTicket(s, Motor, new OpcionesTicket { Fallas = new() { "imp_toner_vacio" }, Lugar = "impresora_soporte" })!;
        Motor.Ejecutar(t, "imp_puerta", new Dictionary<string, string> { ["valor"] = "abierta" }, s, 1, 1);
        Motor.Ejecutar(t, "imp_sacar_toner", null, s, 1, 1);
        Assert.True(Motor.Ejecutar(t, "imp_toner_nuevo", null, s, 1, 2).FaltaRepuesto);
        Motor.Pedir(s, "toner", s.Dia, s.Minuto, t);
        Assert.Equal(EstadoTicket.Pendiente, t.Estado);
        Jornada.Avanzar(s, Motor, 60, generar: false);
        Assert.Equal(1, s.Stock("toner"));
        Assert.Equal(EstadoTicket.EnReparacion, t.Estado);
    }

    [Fact]
    public void Partida_06_migra_a_la_actual_y_el_soporte_se_guarda_y_recupera()
    {
        // partida guardada por la 0.6.1 (versión 2, sin soporte)
        const string v2 = "{\"version\":2,\"actual\":2,\"casos\":{\"1\":{\"intentos\":1,\"pistas\":0,\"hecho\":true,\"puntos\":110,\"ticket\":true,\"narr\":true,\"paso\":3}},\"vioBienvenida\":true,\"jugador\":{\"nombre\":\"Yoseph\",\"avatar\":2},\"inc\":{\"internet\":2},\"bonos\":{\"internet\":15}}";
        var e = Estado.DesdeJson(v2);
        Assert.Equal(Estado.VersionActual, e.Version);
        Assert.Null(e.Soporte);
        Assert.Equal(125, e.Total());
        Assert.True(e.Est(1).Hecho);
        e.Soporte = DatosSoporte.Nuevo(Cat, 11);
        var t = Jornada.NuevoTicket(e.Soporte, Motor, new OpcionesTicket { Fallas = new() { "red_dhcp_apagado", "red_wan_puerto" } })!;
        Motor.Ejecutar(t, "red_dhcp", new Dictionary<string, string> { ["valor"] = "si" }, e.Soporte, 1, 5);
        e.Soporte.Puntos = 20;
        var json = e.AJson();
        Assert.Contains("\"en_reparacion\"", json);
        var r = Estado.DesdeJson(json);
        var t2 = r.Soporte!.Buscar(t.Id)!;
        Assert.Equal(EstadoTicket.EnReparacion, t2.Estado);
        Assert.Equal(t.Dispositivo.V, t2.Dispositivo.V);
        Assert.Equal(t.Historial.Count, t2.Historial.Count);
        Assert.Equal(145, r.Total());
        Motor.ResolverConReferencia(t2);
        Assert.True(Motor.Verificar(t2).Funciona);
    }

    static Dictionary<string, string> V(string k, string v) => new() { [k] = v };

    [Fact]
    public void Seguridad_y_desarrollo_solo_llegan_al_conocer_el_area()
    {
        for (var semilla = 1; semilla <= 300; semilla++)
            Assert.DoesNotContain(Motor.Generar(semilla, new OpcionesTicket())!.Equipo, new[] { "seguridad", "codigo" });
        var tipos = new HashSet<string>();
        for (var semilla = 1; semilla <= 300; semilla++)
        {
            var t = Motor.Generar(semilla, new OpcionesTicket { Areas = new[] { "seguridad", "desarrollo" }, ProbDoble = 0.4 })!;
            tipos.Add(t.Equipo);
            Assert.False(Motor.Verificar(t).Funciona);
            Assert.Empty(Motor.ResolverConReferencia(t));
            Assert.True(Motor.Verificar(t).Funciona, $"semilla {semilla} ({string.Join(",", t.Fallas)}): " + string.Join(" | ", Motor.Verificar(t).Problemas));
        }
        Assert.Contains("seguridad", tipos);
        Assert.Contains("codigo", tipos);
        Assert.True(Cat.Fallas.Count(f => f.Equipo == "seguridad") >= 8);
        Assert.True(Cat.Fallas.Count(f => f.Equipo == "codigo") >= 10);
    }

    [Fact]
    public void Fuerza_bruta_desbloquear_sin_cortar_el_ataque_no_sirve()
    {
        var t = Con("seg_fuerza_bruta");
        var e = t.Dispositivo;
        Assert.Contains(SimSeguridad.RegistroLogin(e), l => l.Contains(e["ataque.ip"]));
        Motor.Ejecutar(t, "seg_desbloquear_cuenta", null, null, 1, 1);
        Assert.Equal("bloqueada", e["usr.cuenta"]);
        Motor.Ejecutar(t, "seg_bloquear_ip", V("ip", e["ataque.ip"]), null, 1, 2);
        Motor.Ejecutar(t, "seg_desbloquear_cuenta", null, null, 1, 3);
        Assert.Equal("activa", e["usr.cuenta"]);
        Assert.False(Motor.Verificar(t).Funciona);   // falta la verificación en dos pasos
        Motor.Ejecutar(t, "seg_mfa", V("valor", "si"), null, 1, 4);
        Assert.True(Motor.Verificar(t).Funciona);
        // bloquear una IP de la oficina rompe algo
        Motor.Ejecutar(t, "seg_bloquear_ip", V("ip", e["pc.ip"]), null, 1, 5);
        Assert.False(Motor.Verificar(t).Funciona);
    }

    [Fact]
    public void Phishing_cerrar_sesiones_con_la_clave_robada_no_alcanza()
    {
        var t = Con("seg_phishing_clic");
        var e = t.Dispositivo;
        Assert.Contains("SPF: FALLÓ", SimSeguridad.Cabeceras(e));
        Motor.Ejecutar(t, "seg_cerrar_sesiones", null, null, 1, 1);
        Assert.Equal("intrusa", e["usr.sesiones"]);
        Motor.Ejecutar(t, "seg_restablecer_clave", null, null, 1, 2);
        Motor.Ejecutar(t, "seg_cerrar_sesiones", null, null, 1, 3);
        Assert.Equal("normal", e["usr.sesiones"]);
        Motor.Ejecutar(t, "seg_bloquear_dominio", V("dominio", SimSeguridad.DominioEmpresa), null, 1, 4);
        Assert.Contains(Motor.Verificar(t).Problemas, p => p.Contains("propia empresa"));
    }

    [Fact]
    public void El_script_de_reportes_se_ejecuta_como_python()
    {
        var sano = Sano("codigo");
        var c = SimCodigo.Ejecutar(sano.Dispositivo);
        Assert.True(c.Ok);
        Assert.Equal(5, c.Filas.Count);
        Assert.Contains("96.4", c.Salida);
        Assert.All(SimCodigo.Pruebas(sano.Dispositivo), p => Assert.True(p.ok, p.nombre));

        var t = Con("cod_import");
        Assert.Contains("NameError: name 'pd' is not defined", SimCodigo.Ejecutar(t.Dispositivo).Salida);
        Assert.Contains("line 5", SimCodigo.Ejecutar(t.Dispositivo).Salida);
        var sep = Con("cod_separador").Dispositivo;
        Assert.Contains("KeyError: 'meta'", SimCodigo.Ejecutar(sep).Salida);
        var join = Con("cod_join").Dispositivo;
        Assert.True(SimCodigo.Ejecutar(join).Ok);   // no se cae, pero los números están mal
        Assert.Contains(SimCodigo.Pruebas(join), p => p.nombre == "test_vendido_lima" && !p.ok);
        var iny = Con("cod_inyeccion").Dispositivo;
        Assert.True(SimCodigo.Ejecutar(iny).Ok);
        Assert.Contains(SimCodigo.Pruebas(iny), p => p.nombre == "test_consulta_con_parametros" && !p.ok);
        // una edición equivocada se nota
        Motor.Ejecutar(t, "cod_linea2", V("valor", "import pandas"), null, 1, 1);
        Assert.False(Motor.Verificar(t).Funciona);
        Motor.Ejecutar(t, "cod_linea2", V("valor", SimCodigo.Import), null, 1, 2);
        Assert.True(Motor.Verificar(t).Funciona);
    }

    [Fact]
    public void El_servidor_linux_se_diagnostica_con_comandos_reales()
    {
        Assert.True(Cat.Fallas.Count(f => f.Equipo == "servidor") >= 9);
        for (var semilla = 1; semilla <= 200; semilla++)
        {
            var t = Motor.Generar(semilla, new OpcionesTicket { Equipo = "servidor", Areas = new[] { "servidores" }, ProbDoble = 0.6 })!;
            Assert.Empty(Motor.ResolverConReferencia(t));
            Assert.True(Motor.Verificar(t).Funciona, $"semilla {semilla} ({string.Join(",", t.Fallas)}): " + string.Join(" | ", Motor.Verificar(t).Problemas));
        }
        var d = Con("srv_disco_lleno").Dispositivo;
        Assert.Contains("100% /", SimServidor.Terminal(d, "df -h").salida);
        Assert.Contains("No space left", SimServidor.Terminal(d, "systemctl status postgresql").salida);
        var t2 = Con("srv_nginx_config");
        Assert.Contains(":42", SimServidor.Terminal(t2.Dispositivo, "sudo nginx -t").salida);
        var (_, accion, p) = SimServidor.Terminal(t2.Dispositivo, "systemctl restart nginx");
        Assert.Equal("srv_systemctl", accion);
        Motor.Ejecutar(t2, accion!, p, null, 1, 1);
        Assert.Equal("fallido", t2.Dispositivo["svc.nginx"]);   // sin corregir la configuración no arranca
        // matar el proceso equivocado rompe la base de datos
        var t3 = Con("srv_proceso");
        Motor.Ejecutar(t3, "srv_kill", V("pid", "1123"), null, 1, 1);
        Assert.Contains(Motor.Verificar(t3).Problemas, x => x.Contains("PostgreSQL"));
        Assert.Contains(t3.Dispositivo["proc.pid"], SimServidor.Top(t3.Dispositivo));
        Assert.Equal("srv_logrotate", SimServidor.Terminal(d, "sudo systemctl enable --now logrotate.timer").accion);
        Assert.Equal("reportes", SimServidor.Terminal(d, "systemctl restart reportes-api").p!["svc"]);
    }

    [Fact]
    public void El_sistema_operativo_se_atiende_por_asistencia_remota()
    {
        Assert.True(Cat.Fallas.Count(f => f.Equipo == "so") >= 9);
        for (var semilla = 1; semilla <= 200; semilla++)
        {
            var t = Motor.Generar(semilla, new OpcionesTicket { Equipo = "so", Areas = new[] { "so" }, ProbDoble = 0.6 })!;
            Assert.Empty(Motor.ResolverConReferencia(t));
            Assert.True(Motor.Verificar(t).Funciona, $"semilla {semilla} ({string.Join(",", t.Fallas)}): " + string.Join(" | ", Motor.Verificar(t).Problemas));
        }
        // desactivar el antivirus del inicio también es un problema
        var t2 = Con("so_inicio_lento");
        Motor.Ejecutar(t2, "so_inicio", new Dictionary<string, string> { ["programa"] = "antivirus", ["valor"] = "no" }, null, 1, 1);
        Assert.Contains(Motor.Verificar(t2).Problemas, p => p.Contains("antivirus"));
        // dar permisos de administrador no es la solución
        var t3 = Con("so_pdf_admin");
        Motor.Ejecutar(t3, "so_admin", V("valor", "si"), null, 1, 1);
        Motor.Ejecutar(t3, "so_instalar_pdf", null, null, 1, 2);
        Assert.False(Motor.Verificar(t3).Funciona);
        // reiniciar sin reparar el perfil no lo arregla
        var t4 = Con("so_perfil_temporal");
        Motor.Ejecutar(t4, "so_reiniciar", null, null, 1, 1);
        Assert.Equal("temporal", t4.Dispositivo["so.perfil"]);
        Assert.False(Motor.Ejecutar(Con("so_actualizacion_atascada"), "so_borrar_cache", null, null, 1, 1).Ok);
    }

    [Fact]
    public void Ip_utilidades()
    {
        Assert.True(Ip.Valida("192.168.1.20"));
        Assert.False(Ip.Valida("192.168.1.256"));
        Assert.True(Ip.MascaraValida("255.255.255.0"));
        Assert.False(Ip.MascaraValida("255.0.255.0"));
        Assert.True(Ip.MismaRed("192.168.1.7", "255.255.255.0", "192.168.1.1"));
        Assert.False(Ip.MismaRed("192.168.1.7", "255.255.255.252", "192.168.1.1"));
        Assert.Equal("192.168.1.7", Ip.Normal("192.168.001.07"));
    }
}
