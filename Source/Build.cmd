@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo The .NET Framework C# compiler is missing.
 exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /resource:CMR.png,CMR.png /resource:TMDB.png,TMDB.png /win32icon:CMR.ico /reference:System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll,System.Core.dll,System.Security.dll /out:CMR-Rebuilt.exe Engine.cs Artwork.cs Thumbnails.cs Collection.cs Covers.cs Panels.cs Vault.cs Window.cs TmdbClient.cs Matching.cs TmdbPanel.cs
exit /b %errorlevel%
