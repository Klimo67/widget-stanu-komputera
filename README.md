# Widget stanu komputera

Mały widget na pulpit Windows. Pokazuje zużycie i temperaturę procesora, pamięć, dyski, kartę graficzną, ping i ruch w internecie. Gdy coś jest nie tak, liczby robią się żółte albo czerwone. Pełna wersja pomaga też w porządkach na komputerze.

*A small Windows desktop widget showing CPU, RAM, disk, GPU, ping and network usage. The interface is in Polish only.*

![Style i układy zegarów](zdjecia/uklady.png)

## Dwie wersje

| | Same cyferki (`WidgetDoPracy.exe`) | Pełna (`Widget.exe`) |
|---|---|---|
| Zużycie, temperatury, sieć | tak | tak |
| Pięć stylów, układy, własne nazwy, miejsce na ekranie | tak | tak |
| Ping | po włączeniu w ustawieniach | tak |
| Pomoc i historia zmian | tak | tak |
| Przegląd komputera i informacje o systemie | nie | tak |
| Ostrzeżenie, gdy dysk ma problem albo antywirus nie działa | nie | tak |
| Test prędkości internetu | nie | tak |
| Podsumowanie po wyjściu z gry | nie | tak |
| Czyszczenie dysku i szukanie uszkodzonych plików | nie | tak |
| Sprawdzanie i naprawa plików Windows | nie | tak |
| Sprawdzanie aktualizacji Windows, sterowników i programów | nie | tak |
| Odinstalowywanie programów i dodatków Windows | nie | tak |
| Wyłączanie reklam, podpowiedzi i innych uciążliwych ustawień Windows | nie | tak |
| Zarządzanie autostartem | nie | tak |
| Przycisk „Aktualizuj widget” | nie | tak |

Jeśli nie wiesz, którą wybrać, weź wersję z samymi cyferkami. Ona niczego nie usuwa.

## ⚠️ Zanim użyjesz pełnej wersji

Program był sprawdzany tylko na dwóch laptopach: z Windows 11 i z Windows 10. Oba mają procesor Intel oraz karty NVIDIA i Intel. Prawdziwej karty AMD nikt jeszcze nie sprawdził.

- **Czyszczenie zbędnych plików usuwa je na stałe, z pominięciem Kosza.** Dotyczy to starych plików tymczasowych, raportów o błędach, pamięci podręcznej grafiki, pobranych instalatorów NVIDIA i zawartości Kosza.
- **Uszkodzone pliki** trafiają do Kosza. Program może się pomylić, więc najpierw spróbuj je otworzyć.
- **Naprawa plików Windows** przywraca oryginały Microsoftu (narzędzia `sfc` i DISM), więc cofa też celowe przeróbki tych plików. Najpierw widać wynik sprawdzenia, a naprawa rusza dopiero po kliknięciu.
- **Odinstalowywanie** uruchamia deinstalator wybranego programu. Foldery, które po nim zostały, mogą zawierać zapisy gier i ustawienia. Zajrzyj do nich, zanim przeniesiesz je do Kosza.
- **Zmiany w autostarcie i ustawieniach Windows** mogą wyłączyć coś, czego potrzebujesz. Da się je cofnąć.
- Rzeczy, które program uznaje za ryzykowne, są domyślnie ukryte. Przed usuwaniem i odinstalowaniem program pyta o zgodę.
- **Zrób kopię ważnych plików. Używasz programu na własną odpowiedzialność.**

## Pobieranie i uruchomienie

1. Wejdź w **Releases** po prawej stronie i pobierz wybraną paczkę ZIP.
2. Rozpakuj ją do zwykłego folderu, na przykład w Dokumentach. W `Program Files` nie zapiszą się ustawienia.
3. Uruchom plik `.exe`. Widget pojawi się w prawym dolnym rogu. Pełna wersja zapyta przy pierwszym uruchomieniu, czy dodać skrót na pulpit i czy włączać się razem z Windows.
4. Kliknij prawym przyciskiem ikonę przy zegarze, żeby otworzyć menu, ustawienia i pomoc.

**Wymagania:** 64-bitowy Windows 10 lub 11. Nie trzeba nic instalować.

### Ostrzeżenie Windows albo antywirusa

Program nie ma podpisu wydawcy i mało kto go używa, więc Windows lub antywirus może ostrzec przed nieznanym plikiem. Nie wyłączaj z tego powodu antywirusa. Możesz porównać sumę SHA-256 pobranego pliku z podaną w wydaniu albo zbudować program samodzielnie z kodu.

### Nowe wersje

W pełnej wersji wybierz z menu „Aktualizuj widget”. Gdy jest nowsze wydanie, program zapyta, pobierze je i włączy się od nowa, a ustawienia zostaną. Sam niczego nie sprawdza ani nie pobiera. Wersja 0.9 nie ma tego przycisku, więc zamknij ją i podmień plik `Widget.exe` ręcznie.

Wersja z samymi cyferkami ma własny numer, który zmienia się tylko razem z zegarami. Jeśli przy pliku `Widget-same-cyferki` jest ten sam numer co w jej Pomocy, nie ma czego aktualizować. Nową podmienia się ręcznie.

## Budowanie z kodu

Kompilator jest wbudowany w Windows. Uruchom `zbuduj.cmd` w folderze `Widget` albo `Widget do pracy`.

Kod wersji z samymi cyferkami powstaje z pełnej wersji. Po zmianach w folderze `Widget` odświeża go skrypt `zrob-wersje-do-pracy.ps1`.

## Prywatność

Program nie zbiera danych o Tobie i nie ma kont ani reklam. Ustawienia i listy pominiętych rzeczy zapisuje w plikach obok programu. Z siecią łączy się tak:

- **Ping:** co 3 sekundy do `1.1.1.1` (Cloudflare), a gdy nie ma odpowiedzi, do `8.8.8.8` (Google). W pełnej wersji działa, gdy na widgecie widać ping albo internet. W wersji z cyferkami dopiero po włączeniu pingu.
- **Test internetu** (tylko pełna wersja, po kliknięciu): łączy się z `speed.cloudflare.com` i na szybkim łączu zużywa kilkaset MB.
- **Przegląd i aktualizacje programów** (tylko pełna wersja, po kliknięciu): korzystają z Windows Update i programu `winget`.
- **Aktualizuj widget** (tylko pełna wersja, po kliknięciu): łączy się z GitHubem.

Jak przy każdym połączeniu, te serwery widzą Twój adres IP.

## Zdjęcia pełnej wersji

![Przegląd komputera](zdjecia/przeglad.png)

![Ustawienia zegarów](zdjecia/ustawienia.png)

## Jak powstał

Kod napisała sztuczna inteligencja (Claude firmy Anthropic) według pomysłów i uwag autora repozytorium.

## Licencja

[MIT](LICENSE). Możesz używać, zmieniać i rozpowszechniać. Bez żadnej gwarancji.
