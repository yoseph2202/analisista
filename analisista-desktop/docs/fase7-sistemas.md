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

## Piso 4: departamentos

Se llega por el **ascensor** del pasillo (al fondo, a la derecha). El piso 3 no se dibuja mientras estás arriba y viceversa.

- **Ciberseguridad (SOC)**: al hablar con **Andrés** se abre el área y llega un phishing de práctica. En la **consola de turno** (`VistaSeguridad`, simulador `SimSeguridad`) hay correo, cuenta (bloqueo, contraseña, sesiones, doble verificación), alertas, reglas del firewall, antivirus de la PC y filtro de correo. 8 casos: phishing, contraseña entregada en una página falsa, fuerza bruta, cuenta bloqueada por olvido, regla que bloquea el portal, escritorio remoto expuesto, malware por USB y firmas viejas. Hacer lo equivocado también rompe cosas (bloquear una IP de la oficina o el dominio de la empresa; desbloquear sin cortar el ataque; cerrar sesiones sin cambiar la contraseña robada).
- **Desarrollo**: al hablar con **Valeria** se abre el área. En el **puesto libre** (`VistaCodigo`, simulador `SimCodigo`) está `reporte_metas.py` (pandas + SQLite). Se ejecuta, se leen las trazas de error, se corren 5 pruebas y se reescriben líneas con clic. 10 errores: import, ruta, CSV del año pasado, separador `;`, coma decimal, formato de fecha, JOIN por la columna equivocada, mayúsculas, división entera e inyección SQL. Es una simulación determinista (sin instalar nada), con las mismas trazas que daría Python.
- **Sala de reuniones**: desde el día 2, a primera hora, la flecha invita a la **reunión diaria** (resumen de ayer, ticket prioritario de hoy, área con baja satisfacción). Es opcional y da 5 puntos.
- **Gerencia**: la pantalla muestra los **indicadores reales** de la partida (resueltos, % a tiempo, reaperturas, satisfacción por área, cargo). Al subir de nivel, **Elena** te llama para el **ascenso**; si no, te da tu evaluación.
- Las áreas abiertas, la última reunión y el último ascenso se guardan en `Estado.Soporte` (`areas`, `reunion_dia`, `nivel_felicitado`); una partida anterior los recibe vacíos.

## Servidor Linux (centro de redes)

Al hablar con **Julio** (con la mesa de ayuda ya activa) se abre el área de servidores y llega el primer caso. En el rack A4 está **srv-archivos01**: monitoreo de servicios (nginx, smbd, postgresql, reportes-api), CPU, disco y respaldo, y una **terminal SSH** que entiende comandos reales (`systemctl`, `journalctl -u`, `df -h`, `du`, `top`, `kill`, `nginx -t`, `certbot`, `mount -a`, `ls -l`, `chmod`, `timedatectl`). 9 casos (`SimServidor`): Samba detenido, disco lleno por logs, error de sintaxis en nginx, certificado vencido, respaldo fallido por NAS desmontado, proceso que se come la CPU, permisos de la carpeta compartida, hora desfasada (Kerberos) y conexiones de PostgreSQL agotadas. Reiniciar sin corregir la causa vuelve a fallar, y matar el proceso equivocado tumba la base de datos. En modo aprendizaje, «Herramientas» muestra también los arreglos frecuentes.

## Sistema operativo de las PC (asistencia remota)

Después del primer ticket cerrado, **Patricia** presenta la asistencia remota y abre el área «so» (especialidad «Sistemas operativos»). El puesto libre de la mesa de ayuda («Asistencia remota») muestra el **escritorio de la persona** tal como lo ve ella (avisos, programa que no responde, idioma del teclado, pantalla borrosa con el controlador básico, perfil temporal vacío) y un **panel del sistema** con clic: almacenamiento, programas de inicio, actualizaciones y su servicio, cuenta y perfil, pantalla. En «Herramientas» está el **visor de eventos**, que explica qué pasó y cuándo. Es un sistema genérico, sin marca. 9 casos (`SimSO`): disco C: lleno, arranque lento por programas de inicio, actualización que espera reinicio, actualizaciones trabadas en 0 % (detener servicio → borrar caché → iniciar → buscar → reiniciar), perfil temporal, controlador de video genérico, hoja de cálculo que no responde, teclado en inglés y pedido de permisos de administrador (se resuelve con el portal de software, no dando permisos). Quitar el antivirus del inicio o hacer administradora a la persona cuenta como problema nuevo.

## Recepción y almacén de equipos (piso 3)

Al fondo del pasillo, donde antes había puertas «en remodelación», ahora hay dos alas: la **recepción** (oeste) con **Milagros**, el libro de visitas y la sala de espera, y el **almacén de equipos** (este), donde llegan los repuestos pedidos. Milagros y la tablet del almacén dicen qué pedidos están en camino y qué repuestos quedan pocos.

## Partida

La partida pasa a la versión 3 (`Estado.Soporte`). Una partida v2 se migra sola sin perder nada (prueba `Migra_v2_a_v3_y_vuelve` en `tests/Analisista.Tests/PruebasSoporte.cs`).

## Pruebas

- `dotnet test tests/Analisista.Tests`: 34 pruebas; incluye que **cada falla del catálogo se pueda resolver** con 12 semillas, 800 tickets reproducibles por semilla, fallas dobles, reparaciones incorrectas, reaperturas, escalamiento y migración.
- `godot --headless --path . -- --prueba`: recorrido completo (misiones, incidentes, edificio, mesa de ayuda y los tres talleres usados con clics).
- Atajos: `-- --prueba --solo-edificio`, `--solo-soporte`, `--solo-piso4`, `--solo-deptos` (incluye recepción y almacén) `--solo-servidor` y `--solo-so` (servidor + asistencia remota).

## Agregar una falla nueva

Solo datos: en `data/soporte/catalogo.json`, una entrada en `fallas` con `equipo`, `sintomas`, `causa`, `aplicar` (cambios al estado), `resuelto_si`, `solucion` (pasos con acciones existentes), `pistas` y `recompensa`. La prueba `Cada_falla_se_rompe_y_su_solucion_la_arregla` comprueba que se pueda resolver.
