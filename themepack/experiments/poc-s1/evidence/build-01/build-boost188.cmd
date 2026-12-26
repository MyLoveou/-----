@echo off
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul
cd /d C:\ThemePackBuild\boost_1_88_0
call bootstrap.bat > C:\ThemePackBuild\boost188-bootstrap.log 2>&1
b2 -j24 --with-thread --with-serialization --with-system --with-chrono --with-date_time --with-atomic --with-filesystem --with-regex toolset=msvc-14.3 link=static runtime-link=static threading=multi variant=release address-model=64 architecture=x86 define=BOOST_USE_WINAPI_VERSION=0x0603 stage > C:\ThemePackBuild\boost188-build.log 2>&1
echo EXIT=%ERRORLEVEL% >> C:\ThemePackBuild\boost188-build.log
