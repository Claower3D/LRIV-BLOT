@echo off
rem Открыть проект LRIV BLOT в редакторе Unity (без Unity Hub)
cd /d "%~dp0"
set "EDITOR="
for /d %%V in ("C:\Program Files\Unity\Hub\Editor\*") do (
  if exist "%%V\Editor\Data\PlaybackEngines\AndroidPlayer" set "EDITOR=%%V\Editor"
)
if "%EDITOR%"=="" set "EDITOR=C:\Program Files\Unity\Hub\Editor\6000.2.6f1\Editor"
start "" "%EDITOR%\Unity.exe" -projectPath "%~dp0." -buildTarget Android
