# Fase 6 · Launcher y actualizaciones automáticas

Analisista ahora se instala una sola vez y se actualiza solo desde un **launcher** propio. Ya no hace falta
descargar instaladores nuevos ni reinstalar.

![Launcher con una actualización](capturas/launcher_actualizacion.png)

## Qué ve el jugador

1. Abre **Analisista** (acceso en el escritorio o en Inicio). Se abre el launcher.
2. El launcher busca una versión nueva al iniciar (máximo 15 s).
   - Si hay una: muestra las **novedades**, el **tamaño** de la descarga y si es parcial (delta).
     El botón dice **ACTUALIZAR Y JUGAR**: descarga (porcentaje, MB, velocidad y tiempo restante),
     verifica, aplica, se reinicia y abre el juego. Un solo clic.
   - Si está al día: **JUGAR**.
   - Si no hay internet: **JUGAR SIN CONEXIÓN** (el juego no necesita internet).
3. **Ajustes** (en el launcher): canal estable o experimental, buscar ahora, volver a la versión anterior,
   abrir la carpeta del progreso y, si el repositorio es privado, la clave de lectura (ver más abajo).

| Al día | Descargando | Sin conexión | Ajustes |
|---|---|---|---|
| ![](capturas/launcher_al_dia.png) | ![](capturas/launcher_descargando.png) | ![](capturas/launcher_sin_conexion.png) | ![](capturas/launcher_ajustes.png) |

## Cómo está hecho

| Pieza | Dónde | Qué hace |
|---|---|---|
| Launcher (C# .NET 10, Avalonia 12) | `launcher/Analisista.Launcher` | Ventana, botón único, canales, sin conexión, volver atrás. Es `Analisista.exe`. |
| Velopack 1.2 (gratuito, MIT) | NuGet `Velopack` + herramienta `vpk` | Instalación por usuario, actualizaciones completas y **diferenciales**, accesos directos, desinstalación. |
| Juego | carpeta `juego/` dentro de la instalación | El juego de Godot + Python incluido, igual que el paquete portable. |
| Servidor | GitHub Releases del repositorio | `releases.<canal>.json` + `.sig` + paquetes `.nupkg`. |
| Empaquetado | `tools/build_velopack.py` | Publica el launcher, arma `Analisista.exe` + `juego/`, `vpk pack`, firma la lista. |
| Pruebas | `.github/workflows/analisista-desktop.yml` | Jobs `paquete-velopack` y `actualizacion-windows`. |
| Publicación | `.github/workflows/analisista-publicar.yml` | Solo a mano y con confirmación (ver abajo). |

Carpetas en Windows:
- Programa: `%LOCALAPPDATA%\Analisista\current\` (launcher) y `...\current\juego\` (juego). Velopack la reemplaza en cada versión.
- Progreso: `%APPDATA%\Analisista\` (partida, puntos, rango, misiones, gráficos, interfaz, `launcher.json`).
  **Ninguna actualización, vuelta atrás ni desinstalación la toca.**

### Qué se puede actualizar
Todo lo que va en la carpeta del programa: código (C#), escenas, modelos 3D, animaciones, texturas, sonidos,
misiones y datos (`.pck`), el Python incluido con sus paquetes (`juego/python`) y el propio launcher.
Los deltas solo llevan lo que cambió (en la prueba local: versión completa 222 MB, delta 4,8 MB).

### Seguridad (sin certificados de pago)
- **Autenticidad**: la lista `releases.<canal>.json` se firma con una clave privada ECDSA P-256 que solo
  existe como secreto del repositorio (`ANALISISTA_FIRMA_PRIVADA`). El launcher trae la clave pública
  (`launcher/Analisista.Launcher/Recursos/clave-publica.pem`) y rechaza listas sin firma o modificadas.
- **Integridad**: la lista firmada contiene el SHA-256 de cada paquete; el launcher lo comprueba después de
  descargar y borra cualquier paquete que no coincida, **antes** de aplicarlo o ejecutarlo.
- **Sin credenciales en el juego**: el launcher no trae tokens. Si el repositorio sigue privado, cada jugador
  pega su propia clave de lectura en Ajustes; se guarda cifrada con DPAPI (solo su usuario de Windows la lee).
- Windows SmartScreen puede avisar en la primera instalación porque el `Setup.exe` no tiene firma de código
  (es de pago). Se abre con "Más información" → "Ejecutar de todas formas". Las actualizaciones no lo vuelven a mostrar.

### Volver a la versión anterior
- Si el juego se cierra con error en los primeros segundos después de actualizar, el launcher ofrece
  **VOLVER Y JUGAR**. También está en Ajustes → "Volver a la versión anterior".
- La versión de la que se volvió no se vuelve a ofrecer; la siguiente corrección sí.
- Si una actualización falla al aplicarse, Velopack deja la versión que había.

### Canales
- **estable**: la que se juega normalmente.
- **experimental**: versiones de prueba (se publican como pre-release). Se cambia en Ajustes; volver a estable
  instala la última estable aunque sea "más antigua".

### Migración desde la versión 0.5 (instalador de Inno Setup)
Al instalar con el `Setup.exe` nuevo, el launcher busca la instalación anterior y la desinstala en silencio.
El progreso en `%APPDATA%\Analisista` se conserva. Queda **un solo** sistema de instalación y actualización
(Velopack); `installer/analisista.iss` ya no se publica y solo se usa para probar la migración.

## Instalar (jugador)
1. Descarga `Analisista-estable-Setup.exe` de la página de Releases del repositorio (o el que te pasen).
2. Ábrelo. Se instala solo, sin administrador, y crea accesos en el escritorio y en Inicio.
   Si tenías la versión anterior, se quita sola y tu progreso sigue ahí.
3. Si el repositorio es privado: en el launcher, **Ajustes** → pega tu clave de lectura (ver abajo) →
   "Guardar token y buscar". Sin clave puedes jugar igual; solo no se descargan actualizaciones.

Clave de lectura (solo si el repositorio es privado): GitHub → Settings → Developer settings →
Fine-grained tokens → Generate new token → *Only select repositories*: `analisista` →
Permissions → *Contents: Read-only*. Es gratis. No la compartas.

## Publicar una actualización (Yoseph)
Requisitos una sola vez (la clave privada se crea en la PC de Yoseph y nunca sale de ahí):
1. En Git Bash: `openssl ecparam -name prime256v1 -genkey -noout -out privada.pem` y
   `openssl ec -in privada.pem -pubout`.
2. Guardar el contenido de `privada.pem` como secreto `ANALISISTA_FIRMA_PRIVADA`
   (Settings → Secrets and variables → Actions → New repository secret) y una copia en un lugar seguro.
3. La clave pública va en `launcher/Analisista.Launcher/Recursos/clave-publica.pem`.
   `build_velopack.py` se niega a firmar si la privada no corresponde a esa pública.

1. Sube los cambios y espera a que "Analisista escritorio" termine en verde (incluye la prueba en Windows).
2. Una de dos:
   - Actions → **Analisista publicar** → Run workflow: canal, versión (o vacío para la de `project.godot`),
     novedades, y escribe `PUBLICAR`. (GitHub muestra este botón solo cuando el flujo está en la rama principal.)
   - O una etiqueta `vX.Y.Z` (estable) o `vX.Y.Z-experimental` en el commit probado; las novedades salen de
     `notas/X.Y.Z.md`. Claude la crea solo cuando Yoseph lo pide.
3. El flujo comprueba que las pruebas de ese commit pasaron, arma el juego, descarga la versión anterior del
   canal para el delta, empaqueta, firma y sube a GitHub Releases. Los launchers la ven al abrirse.

Sin `PUBLICAR`, sin pruebas verdes o sin el secreto, no publica nada.

## Pruebas
- `dotnet test launcher/Analisista.Launcher.Tests` (17): firma válida/ausente/de otra clave, paquete alterado
  descartado, formatos de tamaño, velocidad y tiempo, flujo del botón único, al día, sin conexión,
  lista no confiable, modo portátil, volver atrás, ajustes de canal y clave. También genera las capturas.
- Local (Linux, `vpk [win]`): dos versiones seguidas generan el delta (`0.6.0` 222 MB → `0.6.1` delta 4,8 MB)
  y la lista firmada.
- GitHub Actions, Windows real (`actualizacion-windows`), con una clave de prueba creada en la corrida:
  1. instala la 0.5 con Inno y deja un progreso;
  2. instala la versión 1 con Velopack: debe quitar la 0.5 y conservar el progreso;
  3. busca, descarga **con delta** y aplica la versión 2 (contenido nuevo dentro de `juego/`);
  4. vuelve a la versión 1 y comprueba que no vuelve a ofrecer la 2;
  5. rechaza un paquete alterado, una lista sin firma y una lista modificada (nada se aplica);
  6. abre el juego instalado con el Python incluido;
  7. desinstala y comprueba que el progreso sigue ahí.
- Fuente Inter (SIL Open Font License 1.1), incluida en el launcher.
