@echo off
chcp 65001 >nul
rem Сборка APK LRIV BLOT без Unity Hub. Результат: Builds\LRIV-BLOT.apk, журнал: Builds\build.log
cd /d "%~dp0"
if not exist Builds mkdir Builds
set "EDITOR="
for /d %%V in ("C:\Program Files\Unity\Hub\Editor\*") do (
  if exist "%%V\Editor\Data\PlaybackEngines\AndroidPlayer" set "EDITOR=%%V\Editor"
)
if "%EDITOR%"=="" set "EDITOR=C:\Program Files\Unity\Hub\Editor\6000.2.6f1\Editor"
echo Unity: %EDITOR%
echo RUNNING> Builds\build-status.txt
if not exist "%EDITOR%\Unity.exe" (
  echo NO_EDITOR> Builds\build-status.txt
  goto :end
)
if not exist "%EDITOR%\Data\PlaybackEngines\AndroidPlayer" (
  echo NO_ANDROID_MODULE> Builds\build-status.txt
  goto :end
)
echo Собираю APK LRIV BLOT, это займёт 5-15 минут. Окно можно не трогать.
"%EDITOR%\Unity.exe" -batchmode -projectPath "%~dp0." -buildTarget Android -executeMethod LrivBlot.EditorTools.ProjectSetup.BuildApk -logFile "%~dp0Builds\build.log"
echo EXIT %ERRORLEVEL%> Builds\build-status.txt
:end
type Builds\build-status.txt
timeout /t 15
