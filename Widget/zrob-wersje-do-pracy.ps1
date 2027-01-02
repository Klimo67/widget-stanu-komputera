# Tworzy folder "Widget do pracy": wycina z kodu wszystko poza cyferkami i buduje z tego osobny program.
# Numer tego programu. Podnoś go tylko, gdy przybył wpis w OpisZegarow.Historia (PomocZegary.cs); inaczej do wydania dołącz poprzedni plik.
$wersja = '1.0.3'
$w = $PSScriptRoot; $cel = Join-Path (Split-Path $w) 'Widget do pracy'; $utf = New-Object Text.UTF8Encoding $true
New-Item -ItemType Directory -Force $cel | Out-Null
foreach ($n in 'Widget.cs', 'Sprzet.cs', 'Wyglad.cs', 'PomocZegary.cs') {
    $stan = @(); $wy = foreach ($l in [IO.File]::ReadAllLines("$w\$n", [Text.Encoding]::UTF8)) {
        if ($l -eq '#if !PRACA') { $stan += $false } elseif ($l -eq '#if PRACA') { $stan += $true }
        elseif ($l -eq '#else') { $stan[-1] = -not $stan[-1] } elseif ($l -eq '#endif') { $stan = @($stan | Select-Object -First ($stan.Count - 1)) }
        elseif ($stan -notcontains $false) { $l }
    }
    [IO.File]::WriteAllLines("$cel\$n", [string[]]$wy, $utf)
}
[IO.File]::WriteAllText("$cel\Opis.cs", @"
using System.Reflection;
[assembly: AssemblyTitle("Widget stanu komputera (wersja do pracy)")]
[assembly: AssemblyDescription("Pokazuje zużycie procesora, pamięci, dysków, grafiki i sieci")]
[assembly: AssemblyProduct("Widget do pracy")]
[assembly: AssemblyCompany("Klimo67")]
[assembly: AssemblyVersion("$wersja.0")]
"@, $utf)
[IO.File]::WriteAllText("$cel\zbuduj.cmd", "@echo off`r`nrem Buduje WidgetDoPracy.exe z plikow .cs w tym folderze kompilatorem wbudowanym w Windows.`r`ncd /d `"%~dp0`"`r`n`"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:WidgetDoPracy.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll Widget.cs Sprzet.cs Wyglad.cs PomocZegary.cs Opis.cs`r`nif errorlevel 1 (echo Blad budowania & exit /b 1)`r`necho Gotowe: WidgetDoPracy.exe`r`n")
cmd /c "`"$cel\zbuduj.cmd`" < nul"