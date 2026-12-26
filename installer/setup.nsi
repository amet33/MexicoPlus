Unicode true
!include "LogicLib.nsh"
Name "MEXICO PLUS BIM TOOLS"
OutFile "..\dist\MexicoPlus_BIM_Tools_Setup.exe"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\MexicoPlus"
Page instfiles
UninstPage uninstConfirm
UninstPage instfiles

!macro Deploy YEAR CONFIG
  SetOutPath "$APPDATA\Autodesk\Revit\Addins\${YEAR}\MexicoPlus"
  File /r "..\dist\${CONFIG}\*.*"
  SetOutPath "$APPDATA\Autodesk\Revit\Addins\${YEAR}"
  File "MexicoPlus.addin"
  StrCpy $9 "1"
  DetailPrint "Revit ${YEAR} installé"
!macroend

Section
  SetRegView 64
  StrCpy $9 "0"
  ${If} ${FileExists} "$PROGRAMFILES64\Autodesk\Revit 2025\Revit.exe"
    !insertmacro Deploy 2025 R25
  ${EndIf}
  ${If} ${FileExists} "$PROGRAMFILES64\Autodesk\Revit 2027\Revit.exe"
    !insertmacro Deploy 2027 R27
  ${EndIf}
  ${If} $9 == "0"
    MessageBox MB_ICONSTOP "Aucune version de Revit compatible avec cet installateur."
    Abort
  ${EndIf}
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Desinstaller.exe"
  !define UN "Software\Microsoft\Windows\CurrentVersion\Uninstall\MexicoPlus"
  WriteRegStr HKCU "${UN}" "DisplayName" "MEXICO PLUS BIM TOOLS"
  WriteRegStr HKCU "${UN}" "Publisher" "Mexico Plus"
  WriteRegStr HKCU "${UN}" "UninstallString" '"$INSTDIR\Desinstaller.exe"'
SectionEnd

Section "Uninstall"
  RMDir /r "$APPDATA\Autodesk\Revit\Addins\2025\MexicoPlus"
  Delete "$APPDATA\Autodesk\Revit\Addins\2025\MexicoPlus.addin"
  RMDir /r "$APPDATA\Autodesk\Revit\Addins\2027\MexicoPlus"
  Delete "$APPDATA\Autodesk\Revit\Addins\2027\MexicoPlus.addin"
  Delete "$INSTDIR\Desinstaller.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\MexicoPlus"
SectionEnd
