@echo off
rem ============================================================
rem  WinForge - build Release
rem  Gera um unico executavel (sem DLLs ao lado) em .\dist
rem    build.bat              compila, roda os testes e publica
rem    build.bat --sem-testes compila e publica sem rodar os testes
rem ============================================================
setlocal
cd /d "%~dp0"

set "OUT=%~dp0dist"
set "RUN_TESTS=1"
if /I "%~1"=="--sem-testes" set "RUN_TESTS="

where dotnet >nul 2>&1
if errorlevel 1 (
  echo [ERRO] .NET SDK nao encontrado. Instale o .NET 10 SDK: https://dotnet.microsoft.com/download
  exit /b 1
)

set DOTNET_CLI_TELEMETRY_OPTOUT=1
set DOTNET_NOLOGO=1

echo.
echo === [1/3] Compilando a solucao (Release) ===
dotnet build WinForge.slnx -c Release
if errorlevel 1 goto :fail

if defined RUN_TESTS (
  echo.
  echo === [2/3] Rodando os testes ===
  dotnet test WinForge.slnx -c Release --no-build
  if errorlevel 1 goto :fail
) else (
  echo.
  echo === [2/3] Testes ignorados ^(--sem-testes^) ===
)

echo.
echo === [3/3] Publicando executaveis unicos (Studio, Setup Center e Drivers) ===
if exist "%OUT%" rmdir /s /q "%OUT%"
dotnet publish src\WinForge.Studio\WinForge.Studio.csproj -c Release -r win-x64 ^
  --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -p:DebugType=none ^
  -p:SatelliteResourceLanguages=pt-BR ^
  -o "%OUT%"
if errorlevel 1 goto :fail

dotnet publish src\WinForge.SetupCenter\WinForge.SetupCenter.csproj -c Release -r win-x64 ^
  --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -p:DebugType=none ^
  -p:SatelliteResourceLanguages=pt-BR ^
  -o "%OUT%"
if errorlevel 1 goto :fail

dotnet publish src\WinForge.Drivers\WinForge.Drivers.csproj -c Release -r win-x64 ^
  --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -p:DebugType=none ^
  -p:SatelliteResourceLanguages=pt-BR ^
  -o "%OUT%"
if errorlevel 1 goto :fail

rem Nomes finais sem ponto no meio (o executavel unico nao depende do nome do arquivo)
move /y "%OUT%\WinForge.Studio.exe" "%OUT%\WinForge Studio.exe" >nul
if errorlevel 1 goto :fail
rem O Setup Center so e usado depois de formatar: fica em Ferramentas, junto do Oscdimg
mkdir "%OUT%\Ferramentas" >nul 2>&1
move /y "%OUT%\WinForge.SetupCenter.exe" "%OUT%\Ferramentas\WinForge SetupCenter.exe" >nul
if errorlevel 1 goto :fail
rem Ferramenta avulsa de drivers (backup e instalação), para levar num pendrive
move /y "%OUT%\WinForge.Drivers.exe" "%OUT%\Ferramentas\WinForge Drivers.exe" >nul
if errorlevel 1 goto :fail

rem Oscdimg portatil em dist\Ferramentas (copiado do ADK desta maquina, se houver)
set "KITS="
for /f "tokens=2,*" %%a in ('"%SystemRoot%\System32\reg.exe" query "HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows Kits\Installed Roots" /v KitsRoot10 2^>nul ^| "%SystemRoot%\System32\findstr.exe" KitsRoot10') do set "KITS=%%b"
if not defined KITS set "KITS=%ProgramFiles(x86)%\Windows Kits\10\"
set "OSCDIMG=%KITS%Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe"
if exist "%OSCDIMG%" (
  copy /y "%OSCDIMG%" "%OUT%\Ferramentas\oscdimg.exe" >nul
  echo Oscdimg copiado para "%OUT%\Ferramentas\oscdimg.exe"
) else (
  echo [AVISO] ADK nao encontrado: coloque oscdimg.exe em "%OUT%\Ferramentas" manualmente.
)

rem Zip para o Release do GitHub: release\WinForge-<versao>-win-x64.zip
set "VERSION="
for /f "usebackq tokens=2,3 delims=<>" %%a in ("Directory.Build.props") do if "%%a"=="Version" set "VERSION=%%b"
if not defined VERSION set "VERSION=dev"
set "REL=%~dp0release"
set "ZIP=%REL%\WinForge-%VERSION%-win-x64.zip"
if not exist "%REL%" mkdir "%REL%"
if exist "%ZIP%" del /q "%ZIP%"
rem A GPL v3 acompanha os executáveis
copy /y "%~dp0LICENSE" "%OUT%\LICENSE" >nul
set "ZIPITEMS="WinForge Studio.exe" Ferramentas LICENSE"
"%SystemRoot%\System32\tar.exe" -a -c -f "%ZIP%" -C "%OUT%" %ZIPITEMS%
if errorlevel 1 goto :fail

echo.
echo Pronto: "%OUT%\WinForge Studio.exe" e "%OUT%\Ferramentas\WinForge SetupCenter.exe"
echo Release: "%ZIP%"
dir /b /s "%OUT%"
exit /b 0

:fail
echo.
echo [ERRO] O build falhou. Veja as mensagens acima.
exit /b 1
