# Fase 7 · Expansión de Ingeniería de Sistemas

Estado al 17/12/2026 (rama `claude/project-thread-qkkejk`, PR 2 contra `claude/project-thread-beguyn`).

## Qué hay

| Parte | Dónde | Estado |
|---|---|---|
| Oficinas de Soporte técnico y Servidores y redes, pasillo, almacén | `scripts/Game/OficinaAnexo.cs` | hecho |
| Navegación de personajes (malla horneada al iniciar, Marco y Julio con agenda) | `OficinaAnexo.Navegacion`, `scripts/Game/VidaOficina.cs` | hecho |
| Motor de incidentes por datos (48 fallas: equipos, fallas, síntomas, causas, acciones, recompensas) | `data/soporte/catalogo.json`, `scripts/Core/Soporte/` | hecho |
| Tickets con estados, historial, plazos, reaperturas, escalamiento | `Core/Soporte/Ticket.cs`, `Motor.cs` | hecho |
| Jornada 8:00–18:00, tickets que llegan solos, repuestos, evaluación diaria, XP por especialidad, reputación por área | `Core/Soporte/Jornada.cs`, `DatosSoporte.cs`, `scripts/Game/MesaAyuda.cs` | hecho |
| App Help Desk en la computadora del jugador | `scripts/UI/HelpDesk.cs` (ventana en `Escritorio.cs`) | hecho |
| Taller común (probar, cerrar, bitácora, pistas, todas las acciones, almacén) | `scripts/UI/Taller.cs`, `VistaEquipo.cs` | hecho |
| Minijuego router y red | `scripts/UI/VistaRed.cs` | hecho |
| Minijuego impresora | `scripts/UI/VistaImpresora.cs` | hecho |
| Minijuego computadora (banco de pruebas, torre 3D desmontable que se gira) | `scripts/UI/VistaPc.cs`, `Pc3D.cs` | hecho |
| Otros departamentos (desarrollo, ciberseguridad, gerencia, reuniones, recepción) | — | pendiente |

## Cómo se juega

1. Al terminar la primera misión, el objetivo avisa que Patricia (Soporte técnico, al fondo del pasillo) te busca.
2. Patricia presenta la mesa de ayuda y llega el primer ticket (la impresora de soporte sin papel). Una flecha guía hasta el equipo.
3. Los tickets llegan a la app **Help Desk** de tu computadora y al tablero de la oficina. Cada uno trae identificador, solicitante, área, ubicación, equipo, síntomas, prioridad, plazo, estado, historial y recompensa.
4. Usando el equipo (impresora, rack de red o banco de pruebas) se abre su **taller**: el equipo dibujado se usa con clics (abrir puertas, sacar bandejas, arrastrar cables, quitar la tapa, sacar memorias...) y a la derecha están las herramientas (terminal con `ipconfig`/`ping`/`tracert`/`nslookup`, panel web del router, cola de impresión, controladores, probador de fuentes, prueba de memoria, S.M.A.R.T., BIOS...).
5. **Probar si funciona** prueba lo que reportó el usuario. **Cerrar ticket** solo resuelve si de verdad funciona: en modo aprendizaje (el inicial) explica qué falta y no hay plazos; en modo normal, cerrar sin arreglar hace que reabran el ticket.
6. Nada de esto toca la configuración real de la computadora del jugador: todo es un estado simulado que se guarda en la partida.

## Partida

La partida pasa a la versión 3 (`Estado.Soporte`). Una partida v2 se migra sola sin perder nada (prueba `Migra_v2_a_v3_y_vuelve` en `tests/Analisista.Tests/PruebasSoporte.cs`).

## Pruebas

- `dotnet test tests/Analisista.Tests`: 28 pruebas; incluye que **cada falla del catálogo se pueda resolver** con 12 semillas, 800 tickets reproducibles por semilla, fallas dobles, reparaciones incorrectas, reaperturas, escalamiento y migración.
- `godot --headless --path . -- --prueba`: recorrido completo (misiones, incidentes, edificio, mesa de ayuda y los tres talleres usados con clics).
- Atajos: `-- --prueba --solo-edificio` y `-- --prueba --solo-soporte`.

## Agregar una falla nueva

Solo datos: en `data/soporte/catalogo.json`, una entrada en `fallas` con `equipo`, `sintomas`, `causa`, `aplicar` (cambios al estado), `resuelto_si`, `solucion` (pasos con acciones existentes), `pistas` y `recompensa`. La prueba `Cada_falla_se_rompe_y_su_solucion_la_arregla` comprueba que se pueda resolver.
