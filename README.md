# PawsOnHand

Projekt Unity wyświetlający animowanego kotka na dłoni rozpoznanej przez MediaPipe. Model dopasowuje pozycję, obrót i skalę do dłoni widocznej w obrazie z kamery.

| Gest | Reakcja kotka |
| --- | --- |
| Otwarta dłoń | Kotek stoi na dłoni, oddycha i mruga. |
| Mocny ruch otwartą dłonią w górę | Kotek skacze i wraca do odpoczynku. |
| Zamknięcie dłoni | Kotek znika z dymkiem; otwarcie dłoni przywraca go. |
| Głaskanie drugą dłonią | Kotek siada, miauczy i po zakończeniu reakcji wraca do odpoczynku. |

Trzy dźwięki miauczenia są odtwarzane kolejno: 1 → 2 → 3 → 1.

## Wymagania i otwarcie projektu

- Unity **6000.0.58f2**; wersja jest zapisana w `ProjectSettings/ProjectVersion.txt`.
- Git z Git LFS, ponieważ repozytorium przechowuje w LFS m.in. filmy, dźwięki i biblioteki natywne.
- Kamerka do testu na żywo. Do testów nagrań kamerka nie jest potrzebna.

Po sklonowaniu repozytorium uruchom w jego katalogu:

```sh
git lfs install
git lfs pull
```

W Unity Hub dodaj folder zawierający `Assets`, `Packages` i `ProjectSettings`. Otwórz go wskazaną wersją Unity i poczekaj na zakończenie importu. Pierwsze uruchomienie pobiera zależności z rejestru pakietów Unity.

MediaPipe Unity Plugin **0.16.3** znajduje się w projekcie jako pakiet osadzony w `Packages/com.github.homuler.mediapipe`. Należy zachować cały ten folder, modele, biblioteki natywne oraz pliki `.meta`. Unity korzysta także z glTFast do importowania modelu kotka.

## Test z kamerki na komputerze

1. Podłącz kamerkę i zamknij inne aplikacje, które aktualnie jej używają.
2. Zatrzymaj tryb **Play** w Unity.
3. Wybierz **PawsOnHand → Nagrania → Kamera na zywo**. Polecenie otworzy scenę i uruchomi **Play**.
4. Otwórz zakładkę **Game** i pokaż całą, dobrze oświetloną dłoń.
5. Jeśli wybrana została niewłaściwa kamerka, kliknij ikonę aparatu w podglądzie i wybierz urządzenie w **Image Source Settings**.

Przed przejściem między nagraniem a kamerą zatrzymaj **Play** i ponownie użyj menu **PawsOnHand → Nagrania**. Przełączenie samego źródła obrazu w trakcie odtwarzania nagrania nie uruchamia rozpoznawania na żywo.

Główna scena to `Assets/MediaPipeUnity/Samples/Scenes/Hand Landmark Detection/Hand Landmark Detection.unity`.

## Test bez kamerki

Po zatrzymaniu **Play** wybierz jedną z pozycji **PawsOnHand → Nagrania**:

| Pozycja menu | Co sprawdza |
| --- | --- |
| `1 - Podrzucanie (nowy film)` | Skok po uniesieniu dłoni. |
| `2 - Zaciskanie dloni (dymek)` | Znikanie i powrót kotka. |
| `3 - Zdjecie otwartej dloni` | Pozycję, obrót i skalę na nieruchomej dłoni. |
| `4 - Glaskanie (siad i miauczenie)` | Reakcję na ruch drugiej dłoni. |

W projekcie są trzy filmy i jedno zdjęcie. Materiały znajdują się w `Assets/PawsOnHand_Kotek/Nagrania`.

W tym trybie edytor odtwarza rzeczywiste pomiary punktów dłoni zapisane przez MediaPipe w plikach `.landmarks.json`, zgodnie z czasem nagrania. Nowy film lub zdjęcie wymaga odpowiadającego pliku pomiarów oraz dodania obu plików do konfiguracji nagrań. Samo skopiowanie filmu do folderu nie przygotowuje testu gestów.

## Android

Kamera na żywo i nagrania były sprawdzane w edytorze Windows. **Android nie był jeszcze testowany na urządzeniu.** Wymaga osobnego zbudowania aplikacji i sprawdzenia na telefonie.

Do budowania potrzebny jest moduł **Android Build Support** dla tej samej wersji Unity, razem z **Android SDK & NDK Tools** i **OpenJDK**. Dołączona biblioteka MediaPipe dla Androida zawiera kod **ARM64**; w ustawieniach docelowych architektur należy wybrać ARM64 bez ARMv7.

W aplikacji źródłem obrazu jest kamera. Model rozpoznawania dłoni `hand_landmarker.bytes` znajduje się w `Assets/StreamingAssets` i musi pozostać w projekcie. Przy pierwszym uruchomieniu aplikacji użytkownik musi udzielić dostępu do kamery.

## Rozwiązywanie problemów

- **Brak modeli lub bibliotek po pobraniu:** wykonaj `git lfs pull` i ponownie otwórz Unity. Plik biblioteki lub filmu nie może być krótkim tekstowym wskaźnikiem LFS.
- **`DllNotFoundException: mediapipe_c` w Windows:** sprawdź obecność biblioteki w osadzonym pakiecie. Ten komunikat może również oznaczać, że system blokuje jej załadowanie; szczegóły znajdują się w dzienniku integralności kodu Windows. Podpis biblioteki i decyzję zabezpieczeń należy rozpatrywać osobno od ustawień Unity.
- **Komunikat o sesji nagrania i kamerze:** zatrzymaj **Play**, wybierz **Kamera na zywo** z menu projektu i uruchom nową sesję.
- **Kotek nie pojawia się:** pokaż całą otwartą dłoń, zapewnij dobre oświetlenie i sprawdź, czy w podglądzie widoczne są punkty śledzenia dłoni.

## Pliki projektu

- `Assets/PawsOnHand_Kotek` — model, prefab, animacje, dźwięki, gesty i nagrania.
- `Assets/MediaPipeUnity` — obsługa kamery, rozpoznawanie dłoni i scena aplikacji.
- `Packages` — zależności i osadzony pakiet MediaPipe.
- `ProjectSettings` — ustawienia potrzebne do odtworzenia projektu.

Foldery `Library`, `Temp`, `Logs` i `UserSettings` są lokalnymi plikami roboczymi i są pomijane przez `.gitignore`. Należy zachować pliki `.meta` należące do publikowanych zasobów.

Projekt wykorzystuje [MediaPipe Unity Plugin](https://github.com/homuler/MediaPipeUnityPlugin). Informacje licencyjne znajdują się w pliku `LICENSE` oraz plikach licencji dołączonych do pakietów.
