@echo off
setlocal enabledelayedexpansion
echo ============================================
echo  FluFlow Media Portable Package Builder
echo ============================================
echo.

set "PROJECT_DIR=%~dp0"
set "PUBLISH_DIR=%PROJECT_DIR%publish"
set "OUTPUT_DIR=%PROJECT_DIR%portable\FluFlowMedia"
set "ZIP_NAME=FluFlowMedia_portable.zip"

REM Step 1: Publish as self-contained
echo [1/3] Publishing self-contained app (Release, win-x64)...
cd /d "%PROJECT_DIR%"
dotnet publish -c Release -r win-x64 --self-contained true -o "%PUBLISH_DIR%"
if %ERRORLEVEL% NEQ 0 (
    echo ERROR: Publish failed!
    exit /b %ERRORLEVEL%
)
echo.

REM Step 2: Build portable folder
echo [2/3] Building portable folder...
if exist "%OUTPUT_DIR%" rd /s /q "%OUTPUT_DIR%"
mkdir "%OUTPUT_DIR%"

REM Copy published output (exe, dlls, runtime)
echo   Copying binaries...
xcopy "%PUBLISH_DIR%\*" "%OUTPUT_DIR%\" /E /Q /Y >nul

REM Copy Strings (localization resources)
echo   Copying localization...
xcopy "%PROJECT_DIR%Strings" "%OUTPUT_DIR%\Strings\" /E /Q /Y >nul 2>nul

REM Copy Assets
echo   Copying assets...
xcopy "%PROJECT_DIR%Assets" "%OUTPUT_DIR%\Assets\" /E /Q /Y >nul 2>nul

REM Clean up unnecessary files
echo   Cleaning up...
del /q "%OUTPUT_DIR%\*.pdb" >nul 2>nul
del /q "%OUTPUT_DIR%\*.xml" >nul 2>nul

REM Remove publish temp
rd /s /q "%PUBLISH_DIR%" 2>nul

echo.

REM Step 3: Compress to zip
echo [3/3] Creating zip package...
cd /d "%PROJECT_DIR%portable"
powershell -NoProfile -Command "Compress-Archive -Path 'FluFlowMedia' -DestinationPath '%ZIP_NAME%' -Force"
if %ERRORLEVEL% NEQ 0 (
    echo WARNING: Zip creation failed, but portable folder is ready.
)

echo.
echo ============================================
echo  Done!
echo  Portable folder: %OUTPUT_DIR%
echo  Zip package:    %PROJECT_DIR%portable\%ZIP_NAME%
echo ============================================
endlocal
