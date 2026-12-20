Unicode true
!include "MUI2.nsh"

!define APPNAME "모아캡처"
!define EXENAME "MoaCapture.exe"
!define VERSION "1.6.0"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MoaCapture"

Name "${APPNAME}"
OutFile "MoaCapture_Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\MoaCapture"
InstallDirRegKey HKCU "Software\MoaCapture" "InstallDir"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "${APPNAME} ${VERSION}"

!define MUI_ICON "..\app.ico"
!define MUI_UNICON "..\app.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "${APPNAME} 설치"
!define MUI_WELCOMEPAGE_TEXT "캡처하고, 날짜·프로젝트별 히스토리로 모아 두는 프로그램입니다.$\r$\n$\r$\n관리자 권한 없이 이 사용자 계정에만 설치됩니다.$\r$\n$\r$\n[다음]을 누르세요."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXENAME}"
!define MUI_FINISHPAGE_RUN_TEXT "모아캡처 실행하기"
!define MUI_FINISHPAGE_SHOWREADME "$INSTDIR\사용법.md"
!define MUI_FINISHPAGE_SHOWREADME_TEXT "사용법 보기"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Korean"

Section "모아캡처 (필수)" SecMain
  SectionIn RO
  ; 실행 중이면 먼저 종료 (업데이트 설치용)
  nsExec::Exec 'taskkill /f /im ${EXENAME}'
  Sleep 500
  SetOutPath "$INSTDIR"
  File "..\${EXENAME}"
  File "..\사용법.md"
  WriteUninstaller "$INSTDIR\uninstall.exe"

  CreateDirectory "$SMPROGRAMS\${APPNAME}"
  CreateShortcut "$SMPROGRAMS\${APPNAME}\${APPNAME}.lnk" "$INSTDIR\${EXENAME}"
  CreateShortcut "$SMPROGRAMS\${APPNAME}\${APPNAME} 제거.lnk" "$INSTDIR\uninstall.exe"

  WriteRegStr HKCU "Software\MoaCapture" "InstallDir" "$INSTDIR"
  ; 자동 실행이 예전 위치의 옛 파일을 가리키면 새 위치로 고침
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "MoaCapture"
  StrCmp $0 "" +2
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "MoaCapture" '"$INSTDIR\${EXENAME}" --tray'
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\${EXENAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize" 72000
SectionEnd

Section "바탕화면 바로가기" SecDesktop
  CreateShortcut "$DESKTOP\${APPNAME}.lnk" "$INSTDIR\${EXENAME}"
SectionEnd

Function .onInstSuccess
  IfSilent 0 +2
    Exec '"$INSTDIR\${EXENAME}"'
FunctionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /f /im ${EXENAME}'
  Sleep 500
  Delete "$INSTDIR\${EXENAME}"
  Delete "$INSTDIR\사용법.md"
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$DESKTOP\${APPNAME}.lnk"
  Delete "$SMPROGRAMS\${APPNAME}\${APPNAME}.lnk"
  Delete "$SMPROGRAMS\${APPNAME}\${APPNAME} 제거.lnk"
  RMDir "$SMPROGRAMS\${APPNAME}"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "MoaCapture"
  DeleteRegKey HKCU "Software\MoaCapture"
  DeleteRegKey HKCU "Software\Classes\MoaCapture.ScreenClip"
  DeleteRegValue HKCU "Software\RegisteredApplications" "MoaCapture"
  DeleteRegKey HKCU "${UNINSTKEY}"
  MessageBox MB_OK "모아캡처를 제거했습니다.$\r$\n캡처한 이미지(사진\모아캡처 폴더)는 지우지 않았습니다."
SectionEnd
