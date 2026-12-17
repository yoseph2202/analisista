; VERSIÓN ANTERIOR (0.5). Desde la Fase 6 Analisista se instala y actualiza SOLO con Velopack (launcher).
; Este archivo se conserva para la prueba automática de migración (GitHub Actions instala la 0.5 y
; comprueba que el instalador nuevo la quita sin perder el progreso). No publicar instaladores de Inno.
;
; Instalador de ANALISISTA para Windows (Inno Setup 6, gratuito).
; Empaqueta la carpeta portable build\Analisista-win64 (juego + .NET + Python incluido).
;
; Compilar (en Windows, desde analisista-desktop\):
;   python tools\build_windows.py --sin-zip
;   iscc /DVersion=0.5.0 installer\analisista.iss
; Resultado: build\instalador\Analisista-Setup-<versión>.exe
;
; Decisiones:
; - Instala por usuario (sin pedir permisos de administrador) en %LOCALAPPDATA%\Programs\Analisista.
;   Quien quiera instalar para todos puede elegirlo en el asistente (pide permisos).
; - El progreso vive en %APPDATA%\Analisista y NO se borra al desinstalar ni al actualizar.
;   Al desinstalar solo se borra %APPDATA%\Analisista\runtime (copias de los CSV y temporales,
;   que el juego vuelve a crear).

#ifndef Version
  #define Version "0.5.0"
#endif
#define Nombre "Analisista"
#define Origen "..\build\Analisista-win64"

[Setup]
AppId={{4691C479-3A0E-5D96-B2F6-EA394A185691}
AppName={#Nombre}
AppVersion={#Version}
AppVerName={#Nombre} {#Version}
AppPublisher=Yoseph
VersionInfoVersion={#Version}
VersionInfoDescription=Instalador de Analisista: simulador de analista de datos
DefaultDirName={autopf}\{#Nombre}
DefaultGroupName={#Nombre}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\build\instalador
OutputBaseFilename=Analisista-Setup-{#Version}
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\Analisista.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
InfoBeforeFile={#Origen}\LEEME.txt

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "escritorio"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"

[Files]
Source: "{#Origen}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; al actualizar, se borra el Python anterior para que no queden archivos de otra versión
Type: filesandordirs; Name: "{app}\python"

[Icons]
Name: "{group}\{#Nombre}"; Filename: "{app}\Analisista.exe"; WorkingDir: "{app}"
Name: "{group}\Desinstalar {#Nombre}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#Nombre}"; Filename: "{app}\Analisista.exe"; WorkingDir: "{app}"; Tasks: escritorio

[Run]
Filename: "{app}\Analisista.exe"; Description: "Abrir {#Nombre} ahora"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\python\__pycache__"
Type: filesandordirs; Name: "{userappdata}\Analisista\runtime"
