# Widget stanu komputera

Mały widget na pulpit Windows. Pokazuje zużycie i temperaturę procesora, pamięć, dyski, kartę graficzną, ping i ruch w internecie. Cyferki są zielone, a gdy coś jest nie tak, robią się żółte albo czerwone.

*A small Windows desktop widget showing CPU, RAM, disk, GPU, ping and network usage. The interface is in Polish only.*

![Układy widgetu](zdjecia/uklady.png)

## Dwie wersje

| | Same cyferki (`WidgetDoPracy.exe`) | Pełna (`Widget.exe`), **testowa** |
|---|---|---|
| Zużycie, temperatury, sieć | tak | tak |
| Układy, własne nazwy, miejsce na ekranie | tak | tak |
| Ping | po włączeniu w ustawieniach | tak |
| Przegląd komputera i informacje o systemie | nie | tak |
| Test prędkości internetu | nie | tak |
| Podsumowanie po wyjściu z gry | nie | tak |
| Zarządzanie autostartem | nie | tak |
| Czyszczenie dysku i aktualizacje | nie | tak |
| Odinstalowywanie programów | nie | tak |

Jeśli nie wiesz, którą wybrać, weź wersję z samymi cyferkami. Ona niczego nie usuwa.

## ⚠️ Pełna wersja jest testowa

Była sprawdzana **tylko na jednym komputerze** (Windows 11, procesor Intel, karty NVIDIA i Intel). Na innym sprzęcie, na przykład z kartą AMD, coś może działać inaczej.

Zanim jej użyjesz, zapamiętaj:

- **Czyszczenie usuwa pliki na stałe, z pominięciem Kosza.** Dotyczy to starych plików tymczasowych, raportów o błędach, pamięci podręcznej grafiki, pobranych instalatorów NVIDIA i zawartości Kosza.
- **Odinstalowywanie uruchamia deinstalator wybranego programu.** Foldery, które po nim zostały, mogą zawierać zapisy gier i ustawienia. Zajrzyj do nich, zanim przeniesiesz je do Kosza.
- **Zmiany w autostarcie** mogą wyłączyć program, którego potrzebujesz. Da się je cofnąć w tym samym oknie.
- Przed czyszczeniem i odinstalowaniem program pyta o zgodę.
- **Zrób kopię ważnych plików. Używasz programu na własną odpowiedzialność.**

## Pobieranie i uruchomienie

1. Wejdź w **Releases** po prawej stronie i pobierz wybraną paczkę ZIP.
2. Rozpakuj ją do zwykłego folderu, na przykład w Dokumentach. W `Program Files` nie zapiszą się ustawienia.
3. Uruchom plik `.exe`. Widget pojawi się w prawym dolnym rogu.
4. Kliknij prawym przyciskiem ikonę przy zegarze, żeby otworzyć menu i ustawienia.

Program nie ma podpisu wydawcy, więc Windows może wyświetlić ostrzeżenie. Jeśli wolisz nie ufać gotowemu plikowi, zbuduj go z kodu.

**Wymagania:** 64-bitowy Windows 10 lub 11. Nie trzeba nic instalować.

## Budowanie z kodu

Kompilator jest wbudowany w Windows. Uruchom `zbuduj.cmd` w folderze `Widget` albo `Widget do pracy`.

Kod wersji z samymi cyferkami powstaje z pełnej wersji. Po zmianach w folderze `Widget` odświeża go skrypt `zrob-wersje-do-pracy.ps1`.

## Prywatność

Program nie zbiera danych o Tobie i nie ma kont ani reklam. Ustawienia leżą w pliku `ustawienia.ini` obok programu. Z siecią łączy się tak:

- **Ping:** co 3 sekundy do `1.1.1.1` (Cloudflare), a gdy nie ma odpowiedzi, do `8.8.8.8` (Google). W pełnej wersji działa, gdy na widgecie widać ping albo internet. W wersji z cyferkami dopiero po włączeniu pingu.
- **Test internetu** (tylko pełna wersja, po kliknięciu): łączy się z `speed.cloudflare.com` i na szybkim łączu zużywa kilkaset MB.
- **Sprawdzanie aktualizacji** (tylko pełna wersja, po otwarciu okna Porządki lub Przegląd): korzysta z Windows Update i programu `winget`.

Jak przy każdym połączeniu, te serwery widzą Twój adres IP.

## Zdjęcia pełnej wersji

![Przegląd komputera](zdjecia/przeglad.png)

![Ustawienia](zdjecia/ustawienia.png)

## Jak powstał

Kod napisała sztuczna inteligencja (Claude firmy Anthropic) według pomysłów i uwag autora repozytorium.

## Licencja

[MIT](LICENSE). Możesz używać, zmieniać i rozpowszechniać. Bez żadnej gwarancji.
