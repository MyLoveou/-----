@echo off
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul
cd /d C:\ThemePackBuild\weasel
msbuild.exe WeaselTSF\WeaselTSF.vcxproj /t:Build /p:Configuration=Release /p:Platform=x64 /p:SolutionDir=C:\ThemePackBuild\weasel\ /p:BOOST_ROOT=C:\ThemePackBuild\boost_1_88_0 /p:PLATFORM_TOOLSET=v143 /m /fl /flp:LogFile=C:\ThemePackBuild\weasel-build.log;verbosity=minimal > C:\ThemePackBuild\weasel-console.log 2>&1
echo EXIT=%ERRORLEVEL% >> C:\ThemePackBuild\weasel-console.log
