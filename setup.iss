; Setup da Tradução PT-BR de FINAL FANTASY XIV (Inno Setup 6)
#ifndef Versao
  #define Versao "7.58.1.7"
#endif
#define Nome "Tradução PT-BR de FINAL FANTASY XIV"

[Setup]
AppId={{6F3E2B71-5C0D-4B8E-9A47-2C1D8E5F7A90}
AppName={#Nome}
AppVersion={#Versao}
AppVerName={#Nome} {#Versao}
AppPublisher=Tradução PT-BR FFXIV
DefaultDirName={autopf}\TraducaoFFXIV
DefaultGroupName={#Nome}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
OutputDir=saida
OutputBaseFilename=TraducaoFFXIV-Setup-{#Versao}
SetupIconFile=app\icone.ico
UninstallDisplayIcon={app}\TraducaoFFXIV.exe
UninstallDisplayName={#Nome}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
VersionInfoVersion={#Versao}
VersionInfoDescription=Instalador da {#Nome}
InfoBeforeFile=LEIA-ME.txt

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "atalho"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"

[Files]
Source: "publicar\TraducaoFFXIV.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "dados\traducao.pacote"; DestDir: "{app}"; Flags: ignoreversion
Source: "LEIA-ME.txt"; DestDir: "{app}"; Flags: ignoreversion isreadme

[Icons]
Name: "{group}\{#Nome}"; Filename: "{app}\TraducaoFFXIV.exe"
Name: "{group}\Leia-me"; Filename: "{app}\LEIA-ME.txt"
Name: "{group}\Desinstalar"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#Nome}"; Filename: "{app}\TraducaoFFXIV.exe"; Tasks: atalho

[Run]
Filename: "{app}\TraducaoFFXIV.exe"; Description: "Abrir o programa agora"; Flags: postinstall nowait skipifsilent shellexec

[UninstallRun]
; antes de remover o programa, devolve os arquivos originais do jogo (se a tradução estiver instalada)
Filename: "{app}\TraducaoFFXIV.exe"; Parameters: "--restaurar --se-instalado --log ""{app}\desinstalacao.log"""; Flags: runhidden waituntilterminated; RunOnceId: "RestaurarJogo"

[UninstallDelete]
Type: files; Name: "{app}\desinstalacao.log"
