@echo off
setlocal
cd /d "%~dp0.."
for %%r in (win-x64 win-arm64 linux-x64 linux-arm64 osx-x64 osx-arm64) do (
  echo [publish] %%r
  dotnet publish -c Release -r %%r --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish\%%r
  if errorlevel 1 goto :fail
  echo [package] %%r
  python tools\package.py %%r publish\%%r publish\out --installers
  if errorlevel 1 goto :fail
)
echo Done: publish\out
exit /b 0
:fail
echo FAILED
exit /b 1
