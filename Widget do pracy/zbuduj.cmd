@echo off
rem Buduje WidgetDoPracy.exe z plikow .cs w tym folderze kompilatorem wbudowanym w Windows.
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:WidgetDoPracy.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll Widget.cs Sprzet.cs Wyglad.cs PomocZegary.cs Opis.cs
if errorlevel 1 (echo Blad budowania & exit /b 1)
echo Gotowe: WidgetDoPracy.exe
