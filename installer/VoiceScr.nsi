; Instalator VoiceScr dla Windows (NSIS 3).
; Budowanie:  makensis -DSRC=<folder z opublikowana aplikacja> -DICON=src/VoiceScr.Windows/app.ico -DVERSION=0.2.0 installer/VoiceScr.nsi
; Instaluje dla biezacego uzytkownika, bez uprawnien administratora.

Unicode true
SetCompressor /SOLID lzma
RequestExecutionLevel user

!ifndef SRC
  !define SRC "..\publish"
!endif
!ifndef VERSION
  !define VERSION "0.2.0"
!endif
!ifndef OUTFILE
  !define OUTFILE "VoiceScr-Setup-${VERSION}.exe"
!endif

!define APP "VoiceScr"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\VoiceScr"
!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"

Name "${APP}"
OutFile "${OUTFILE}"
; Staly folder: deinstalator usuwa go w calosci, wiec uzytkownik nie moze wskazac innego.
InstallDir "$LOCALAPPDATA\Programs\VoiceScr"
ShowInstDetails nevershow
ShowUninstDetails nevershow

VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${APP}"
VIAddVersionKey "FileDescription" "${APP} Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" ""

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"

!ifdef ICON
  !define MUI_ICON "${ICON}"
  !define MUI_UNICON "${ICON}"
!endif
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\VoiceScr.exe"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Polish"
!insertmacro MUI_LANGUAGE "English"

LangString RunningMsg ${LANG_POLISH} "VoiceScr jest uruchomiony. Zamknij go (ikona w zasobniku > Quit VoiceScr) i kliknij Ponów."
LangString RunningMsg ${LANG_ENGLISH} "VoiceScr is running. Quit it from the tray icon and click Retry."
LangString SecApp ${LANG_POLISH} "VoiceScr (wymagane)"
LangString SecApp ${LANG_ENGLISH} "VoiceScr (required)"
LangString SecDesktop ${LANG_POLISH} "Skrót na pulpicie"
LangString SecDesktop ${LANG_ENGLISH} "Desktop shortcut"
LangString KeepDataMsg ${LANG_POLISH} "Usunąć także ustawienia, historię i pobrane modele?"
LangString KeepDataMsg ${LANG_ENGLISH} "Also delete settings, history and downloaded models?"

; Aplikacja trzyma mutex o tej nazwie, dopoki dziala.
!macro CheckRunning
  retry_running:
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "VoiceScr.Windows.SingleInstance") p .r0'
  ${If} $0 P<> 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(RunningMsg)" IDRETRY retry_running
    Abort
  ${EndIf}
!macroend

Function .onInit
  ; Ignoruj /D=...: instalator czysci folder docelowy, wiec musi to byc zawsze ten sam folder.
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\VoiceScr"
  !insertmacro CheckRunning
FunctionEnd

Function un.onInit
  !insertmacro CheckRunning
FunctionEnd

Section "$(SecApp)" SEC_APP
  SectionIn RO
  ; Czysta aktualizacja: stare pliki programu znikaja, dane uzytkownika sa w %APPDATA% i zostaja.
  RMDir /r "$INSTDIR"
  SetOutPath "$INSTDIR"
  File /r "${SRC}\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateShortcut "$SMPROGRAMS\VoiceScr.lnk" "$INSTDIR\VoiceScr.exe"

  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "${APP}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "Publisher" "${APP}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\VoiceScr.exe"
  WriteRegStr HKCU "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0
  WriteRegDWORD HKCU "${UNINST_KEY}" "EstimatedSize" "$0"
SectionEnd

Section /o "$(SecDesktop)" SEC_DESKTOP
  CreateShortcut "$DESKTOP\VoiceScr.lnk" "$INSTDIR\VoiceScr.exe"
SectionEnd

Section "Uninstall"
  Delete "$SMPROGRAMS\VoiceScr.lnk"
  Delete "$DESKTOP\VoiceScr.lnk"
  DeleteRegValue HKCU "${RUN_KEY}" "VoiceScr"
  DeleteRegKey HKCU "${UNINST_KEY}"
  ; Usun folder tylko wtedy, gdy na pewno jest to folder aplikacji.
  ${If} ${FileExists} "$INSTDIR\VoiceScr.exe"
    RMDir /r "$INSTDIR"
  ${EndIf}
  IfSilent done
  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "$(KeepDataMsg)" IDNO done
  RMDir /r "$APPDATA\VoiceScr"
  done:
SectionEnd
