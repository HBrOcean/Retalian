@echo off
setlocal
cd /d "%~dp0.."
echo [1/2] dotnet publish (win-x64, self-contained single file)...
dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -o publish\win-x64
if errorlevel 1 goto :fail
echo [2/2] zip...
powershell -NoProfile -Command "if (Test-Path publish\Retalian-win-x64.zip) { Remove-Item publish\Retalian-win-x64.zip }; Compress-Archive -Path publish\win-x64 -DestinationPath publish\Retalian-win-x64.zip"
if errorlevel 1 goto :fail
echo Done: publish\Retalian-win-x64.zip
exit /b 0
:fail
echo FAILED
exit /b 1
