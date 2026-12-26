@echo off
cd /d C:\ThemePackBuild\weasel
set BOOST_ROOT=C:\ThemePackBuild\boost_1_88_0
set PLATFORM_TOOLSET=v143
set VERSION_MAJOR=0
set VERSION_MINOR=18
set VERSION_PATCH=0
set WEASEL_VERSION=0.18.0
set WEASEL_BUILD=0
set PRODUCT_VERSION=0.18.0.0
set FILE_VERSION=0.18.0.0
cscript.exe //nologo render.js weasel.props BOOST_ROOT PLATFORM_TOOLSET VERSION_MAJOR VERSION_MINOR VERSION_PATCH PRODUCT_VERSION FILE_VERSION > C:\ThemePackBuild\render-props.log 2>&1
echo EXIT=%ERRORLEVEL% >> C:\ThemePackBuild\render-props.log
