@echo off
rem Buduje Widget.exe z plikow .cs w tym folderze. Najpierw zamknij dzialajacy widget.
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32icon:widget.ico /out:Widget.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Management.dll /r:System.Xml.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll Widget.cs Porzadki.cs Autostart.cs Dysk.cs Sprzet.cs Informacje.cs Przeglad.cs Programy.cs Dodatki.cs Uszkodzone.cs Ostrzezenia.cs Powiazania.cs Bezpieczenstwo.cs Pomoc.cs PomocZegary.cs Wyglad.cs Powitanie.cs Opis.cs Aktualizacja.cs Lacze.cs PlikiWindows.cs Uciazliwe.cs
if errorlevel 1 (echo Blad budowania & exit /b 1)
echo Gotowe: Widget.exe
