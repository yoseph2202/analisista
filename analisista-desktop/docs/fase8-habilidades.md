# Fase 8 · Árbol de habilidades

Primera entrega del plan acordado con Yoseph (Claude Doc «Analisista: plan del árbol de habilidades»).

## Cómo funciona

- **Puntos de habilidad (PH).** Se calculan a partir de la partida, así una partida 0.7.x recibe los suyos al actualizar:
  - +1 por cada misión de datos resuelta, y +1 más si se resolvió sin pedir la última pista.
  - +1 por cada nivel de cada especialidad de soporte (Redes, Impresoras, Hardware, Ciberseguridad, Desarrollo, Servidores, Sistemas operativos).
  - +2 por cada ascenso con Elena.
  - +1 por logro: tres jornadas seguidas sin reaperturas; tres o más áreas con 70 % de satisfacción o más. Los logros se guardan: no se pierden aunque luego baje el indicador.
- **Costo.** El nivel N de una habilidad cuesta N puntos (1, 2, 3).
- **Requisitos.** La habilidad anterior de la rama y, en algunas, un nivel mínimo de especialidad de soporte.
- **Reiniciar** el árbol es gratis y devuelve todo (dos clics para evitar un reinicio sin querer). Los fragmentos guardados no se borran.
- **Aviso.** Cuando se ganan puntos sale una notificación; al hacer clic se abre «Mi carrera».
- **App «Mi carrera»** en el escritorio de la computadora (icono, menú de inicio y barra de tareas): puntos disponibles, de dónde salen y las cuatro ramas con sus tarjetas.

## Las 12 habilidades

| Rama | Habilidad | Niveles | Efecto | Requisito |
|---|---|---|---|---|
| Análisis de datos | Ojo para los datos | 1 | Visor de datos con tipo, vacíos, distintos y ejemplo por columna | — |
| | Autocompletar | 1 | El editor sugiere columnas del caso y funciones de pandas | Ojo para los datos |
| | Mis fragmentos | 2 | Guardar código seleccionado y pegarlo en otras misiones (3 / 10) | Ojo para los datos |
| Soporte y hardware | Primer vistazo | 1 | Al abrir el taller, dice qué parte revisar primero (texto por grupo de falla) | — |
| | Almacén al día | 2 | Un repuesto se pide solo al llegar a 0 / a 1 | Primer vistazo, Hardware nivel 1 |
| | Proveedor preferente | 2 | Los pedidos llegan 25 % / 50 % antes | Primer vistazo |
| Infraestructura | Historial de comandos | 1 | Flechas arriba/abajo y Tab en las terminales de red y servidor | — |
| | Lectura de registros | 1 | Errores en rojo y advertencias en ámbar (terminal del servidor, visor de eventos, inicios de sesión) | Historial, Servidores nivel 1 |
| | Ojo de analista de amenazas | 1 | Marca de alerta en el correo sospechoso y cabeceras resaltadas en el SOC | Historial, Ciberseguridad nivel 1 |
| Profesional | Priorizar | 1 | El Help Desk ordena por urgencia y marca con ★ el ticket a atender primero | — |
| | Gestión del tiempo | 3 | +15 / 30 / 45 % de tiempo objetivo en los tickets nuevos | Priorizar |
| | Paso ligero | 3 | Caminar y correr 10 / 20 / 30 % más rápido | — |

Ninguna resuelve nada por el jugador: dan información, comodidad o tiempo.

## Dónde está el código

| Parte | Dónde |
|---|---|
| Árbol (datos) | `data/habilidades.json` |
| Reglas: puntos, compra, reinicio, logros, efectos | `scripts/Core/Habilidades.cs` |
| Guardado (`habilidades` en la partida, versión 4) | `scripts/Core/Estado.cs` |
| Efectos sobre el motor de soporte (`Modificadores`: plazo, demora, reposición) | `Core/Soporte/Motor.cs`, `Core/Soporte/Jornada.cs` |
| App «Mi carrera» | `scripts/UI/MiCarrera.cs` (ventana en `Escritorio.cs`) |
| Aviso de puntos nuevos | `scripts/Game/Carrera.cs` |
| Efectos en pantalla | `Escritorio.cs` (datos, autocompletar, fragmentos), `Taller.cs` (primer vistazo, terminal, registros), `HelpDesk.cs`, `VistaSeguridad.cs`, `VistaServidor.cs`, `VistaRed.cs`, `VistaSO.cs`, `Jugador.cs` |

## Agregar una habilidad

1. Una entrada en `habilidades` de `data/habilidades.json` (rama, nombre, resumen, requisitos y de 1 a 3 niveles con `descripcion` y `valor`).
2. Su efecto en el juego, leyendo `Juego.I.Hab("id")` (nivel) o `Juego.I.ValorHab("id")` (valor del nivel).
3. Una prueba en `tests/Analisista.Tests/PruebasHabilidades.cs`.

## Pruebas

- `dotnet test tests/Analisista.Tests`: incluye `PruebasHabilidades` (árbol válido, textos de «Primer vistazo» para cada grupo de falla, fuentes de puntos, costos y requisitos, reinicio, migración 0.7.1 → v4, plazos, pedidos y reposición, prioridad y lectura de registros).
- `godot --headless --path . -- --prueba` incluye el paso «Fase 8: árbol de habilidades». Atajo: `-- --prueba --solo-habilidades`.

## Pendiente (siguientes entregas)

Las habilidades de esfuerzo medio y alto del plan: gráficos, casos expertos, mantenimiento preventivo, kit de diagnóstico, monitoreo proactivo, mis scripts, buen trato, red de contactos y delegar. También decidir si el nivel 3 pide una capacitación.
