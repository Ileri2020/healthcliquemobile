@echo off
setlocal
set "PATH=%SystemRoot%\System32;%PATH%"

set "PROJECT_DIR=%~dp0.."
for %%I in ("%PROJECT_DIR%") do set "PROJECT_DIR=%%~fI"
set "PROJECT=%PROJECT_DIR%\EEE.csproj"
set "FRAMEWORK=net10.0-windows10.0.19041.0"
set "OUTPUT_DIR=%PROJECT_DIR%\Platforms\dist"
set "DOTNET=%ProgramFiles%\dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=dotnet"
if /i "%DOTNET%"=="dotnet" if not exist "%SystemRoot%\System32\where.exe" (
	echo ERROR: .NET SDK not found. Install the .NET 10 SDK and restart the terminal.
	goto :failed
)

if not exist "%PROJECT%" (
	echo ERROR: Could not find "%PROJECT%".
	goto :failed
)

call "%~dp0checkinstallrequiredpackages.bat" --check-only
if errorlevel 1 goto :failed

if exist "%OUTPUT_DIR%\publish\EEE\release_net10.0-windows10.0.19041.0" (
	rmdir /s /q "%OUTPUT_DIR%\publish\EEE\release_net10.0-windows10.0.19041.0"
)
if exist "%OUTPUT_DIR%\windows" (
	rmdir /s /q "%OUTPUT_DIR%\windows"
)

pushd "%PROJECT_DIR%"
if errorlevel 1 (
	echo ERROR: Could not enter project directory "%PROJECT_DIR%".
	goto :failed
)
"%DOTNET%" publish "%PROJECT%" -f "%FRAMEWORK%" -c Release --artifacts-path "%OUTPUT_DIR%" -p:PublishReadyToRun=false -p:WindowsInstallerBuild=true %*
set "RESULT=%ERRORLEVEL%"
if %RESULT% equ 0 (
	if exist "%OUTPUT_DIR%\publish\EEE\release_net10.0-windows10.0.19041.0" (
		if not exist "%OUTPUT_DIR%\windows" mkdir "%OUTPUT_DIR%\windows"
		"%SystemRoot%\System32\robocopy.exe" "%OUTPUT_DIR%\publish\EEE\release_net10.0-windows10.0.19041.0" "%OUTPUT_DIR%\windows" /E /PURGE >nul
	)
	echo Windows build published successfully to:
	echo %OUTPUT_DIR%\windows
)
popd
goto :finished

:failed
set "RESULT=1"

:finished
if not "%BUILDWINDOWS_NO_PAUSE%"=="1" (
	echo.
	echo Build script finished with exit code %RESULT%.
	echo Press any key to close this window.
	pause >nul
)
exit /b %RESULT%
