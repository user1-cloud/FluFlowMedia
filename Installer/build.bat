@echo off
echo ============================================
echo  FluentFFmpeg MSI Installer Builder
echo ============================================
echo.

REM Step 1: Publish as self-contained
echo [1/3] Publishing self-contained app...
cd /d %~dp0..
dotnet publish -c Release -r win-x64 --self-contained true -o publish
if %ERRORLEVEL% NEQ 0 (
    echo ERROR: Publish failed!
    exit /b %ERRORLEVEL%
)
echo Publish complete.

REM Step 2: Harvest all files from publish folder
echo [2/3] Harvesting files for installer...
cd Installer
heat dir ..\publish -dr APPLICATIONFOLDER -cg PublishedComponents -gg -g1 -sfrag -srd -sreg -out PublishedComponents.wxs -var var.PublishDir
if %ERRORLEVEL% NEQ 0 (
    echo ERROR: Heat harvest failed!
    exit /b %ERRORLEVEL%
)

REM Step 3: Compile and link MSI
echo [3/3] Building MSI...
candle Product.wxs PublishedComponents.wxs -dPublishDir=..\publish\ -ext WixUtilExtension
if %ERRORLEVEL% NEQ 0 (
    echo ERROR: Compile failed!
    exit /b %ERRORLEVEL%
)

light Product.wixobj PublishedComponents.wixobj -out FluentFFmpeg.msi -ext WixUIExtension -ext WixUtilExtension
if %ERRORLEVEL% NEQ 0 (
    echo ERROR: Link failed!
    exit /b %ERRORLEVEL%
)

echo.
echo ============================================
echo  MSI created: Installer\FluentFFmpeg.msi
echo ============================================
