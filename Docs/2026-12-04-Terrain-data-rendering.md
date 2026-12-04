# Dane terenu, renderowanie i wielowątkowość

Notatka z rozmowy z 4 grudnia 2026 r., do kontynuowania prac na innym
komputerze. Opisuje proponowane rozwiązanie; nie oznacza, że zostało ono
zaimplementowane. Użytkownik poprosił o wyjaśnienie i zapisanie go w tym
pliku, bez modyfikowania kodu.

W `TerrainSector` użytkownik dodał dane wilgotności, podłoża i roślinności:
`_moisture`, `_subsoil`, `_flora`, a także typy `SubsoilKind`, `FloraKind`
i `TerrainTile`. Model będzie dalej rozbudowywany i zmieniany. Docelowo
użytkownik chce przetwarzać równolegle sektory oraz komponenty symulacji.

Cel renderowania: rodzaj podłoża i roślinności określa kolor pola, natomiast
wysokość reguluje jego jasność. Wysokość może nadal kształtować geometrię
siatki; w obliczaniu barwy służy wyłącznie jako mnożnik jasności.

Najprościej przekazać dane jako teksturę sektora — jeden texel na jedno pole
terenu. W przejrzanym kodzie ten mechanizm już istnieje: `TerrainMesh`
tworzy `HeightTexture`, a shader odczytuje ją przez współrzędne UV.

Pliki istotne przy kontynuowaniu prac, względem katalogu repozytorium:

- `LandMaster.Game/Terrain/TerrainSector.cs` — dane sektora.
- `LandMaster.Game/Terrain/TerrainMap.cs` — przechowywanie i generowanie
  sektorów, w tym częściowo równoległe `PrepareSectors`.
- `LandMaster.Game/Graphics/TerrainMesh.cs` — siatka, tekstura i rysowanie
  pojedynczego sektora.
- `LandMaster.Game/Graphics/TerrainRenderer.cs` — zarządzanie zasobami
  renderowanych sektorów.
- `LandMaster.Game/Content/Effects/TerrainHeight.fx` — shader, który
  dotychczas wybiera kolor na podstawie wysokości.

Pozycja jest tylko jednym z wejść shadera. Można przekazywać także:

- **Atrybuty wierzchołków** — np. kolor, normalną, UV lub własne dane przez
  `VertexDeclaration`.
- **Parametry efektu** — wartości wspólne dla danego rysowania, np. macierz,
  ustawienia jasności albo paletę.
- **Tekstury** — tablice danych, z których shader odczytuje wartości dla
  konkretnego miejsca.

Zobacz dokumentację MonoGame dotyczącą
[własnych formatów wierzchołków](https://docs.monogame.net/articles/getting_to_know/howto/graphics/HowTo_UseACustomVertex.html)
oraz [parametrów efektu](https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.EffectParameter.html).

W tym projekcie proponowanym rozwiązaniem jest **tekstura danych**, ponieważ
podłoże i roślinność opisują pola, a sąsiednie pola współdzielą wierzchołki.
Sektor ma 64 × 64 pola; siatka potrzebuje 65 × 65 próbek wysokości, aby
uwzględnić wszystkie narożniki. Tekstura opisująca pola może pozostać
rozmiaru 64 × 64, tak jak obecna tekstura wysokości.

Obecną teksturę wysokości można zastąpić `TerrainDataTexture`, wykorzystując
cztery kanały formatu `SurfaceFormat.Color`:

| Kanał | Zawartość |
|---|---|
| R | Wysokość przeskalowana do 0–255 |
| G | Numer `SubsoilKind` |
| B | Numer `FloraKind` |
| A | Wilgotność przeskalowana do 0–255 |

`Color` służy tutaj jako pojemnik na cztery bajty. Nie musi oznaczać koloru
do wyświetlenia. Przygotowanie pojedynczego texela wyglądałoby tak,
zakładając wysokość i wilgotność w zakresie 0–1:

```csharp
byte heightByte = (byte)MathF.Round(Math.Clamp(height, 0f, 1f) * 255f);
byte moistureByte = (byte)MathF.Round(Math.Clamp(moisture, 0f, 1f) * 255f);

pixels[y * TerrainSector.Size + x] =
    new Color(heightByte, (byte)subsoil, (byte)flora, moistureByte);
```

Tablicę przesyła się przez `texture.SetData(pixels)`, a teksturę przypisuje
przed rysowaniem sektora:

```csharp
effect.Parameters["TerrainDataTexture"].SetValue(texture);
```

Po stronie efektu trzeba zadeklarować `TerrainDataTexture` i powiązany
z nią `TerrainDataSampler`, analogicznie do istniejących `HeightTexture`
i `HeightSampler`. Wierzchołki mogą zachować obecny format
`VertexPositionTexture`, ponieważ przekazywane UV wystarczą do wskazania
pola w teksturze.

Shader odczytuje dane i dopiero na ich podstawie wylicza kolor. Poniżej
schemat, a nie kompletny efekt: `GetSubsoilColor` i `GetFloraAppearance`
to funkcje, które trzeba zdefiniować jako mapowanie rodzajów na wygląd.

```hlsl
float4 data = tex2D(TerrainDataSampler, input.TextureCoordinates);

float height = data.r;
int subsoilId = (int)floor(data.g * 255.0 + 0.5);
int floraId = (int)floor(data.b * 255.0 + 0.5);

float3 groundColor = GetSubsoilColor(subsoilId);
float4 flora = GetFloraAppearance(floraId);

// RGB określa kolor roślinności, A jej udział w kolorze pola.
float3 baseColor = lerp(groundColor, flora.rgb, flora.a);

// Przykładowy zakres jasności: od 35% do 100%.
float brightness = lerp(0.35, 1.0, height);

return float4(baseColor * brightness, 1.0);
```

Odczyt tekstury bajtowej zwraca składowe znormalizowane do zakresu 0–1,
dlatego identyfikatory odzyskuje się przez pomnożenie przez 255
i zaokrąglenie. Wysokość oraz wilgotność można odczytać bez tego kroku.

Dla `FloraKind.None` udział roślinności wynosiłby `0`, więc widoczne jest
podłoże. Dla trawy można ustalić większy udział. Sam rodzaj roślinności
nie określa stopnia pokrycia — początkowo można przypisać go do rodzaju,
a później dodać osobną wartość. `flora.a` w przykładzie jest wynikiem
funkcji opisującej wygląd roślinności, a nie kanałem A tekstury danych;
ten ostatni przechowuje wilgotność.

Wysokość mnoży wszystkie składowe RGB przez tę samą wartość, zamiast
wybierać zielony, żółty czy biały kolor jak w dotychczasowym shaderze.
Wartości `0.35` i `1.0` są propozycją wizualną do dostrojenia, nie regułą
symulacji. W przykładzie wilgotność jest przesyłana, ale nie wpływa jeszcze
na wygląd.

Dla tekstury z identyfikatorami należy zachować `PointClamp` i wyłączyć
mipmapy: uśrednianie numerów rodzajów podłoża czy roślin nie ma sensu.
Format bajtowy daje maksymalnie 256 identyfikatorów na kanał; dane symulacji
mogą nadal zachowywać pełną precyzję. Dodanie dalszych danych potrzebnych
shaderowi może wymagać kolejnej tekstury albo zmiany formatu.

Przy planowanej wielowątkowości proponowany podział pracy jest następujący:

1. Wątki robocze obliczają stan sektorów oraz przygotowują tablice do
   renderowania.
2. Gotowy, spójny wynik przekazują do wątku renderującego.
3. Wątek renderujący aktualizuje tekstury i bufory GPU.

Po przekazaniu wyniku wątek roboczy nie powinien dalej zmieniać tablicy,
którą odczytuje renderer. Można przekazywać gotowe migawki albo stosować
bufory z jednoznacznie ustaloną własnością.

Komponenty mogą działać jednocześnie, jeśli mają niezależne zapisy oraz
stabilne dane wejściowe. Jeśli flora czyta wilgotność, którą inny komponent
właśnie zmienia, potrzebne są kolejne etapy albo odczyt stanu poprzedniego
kroku i zapis do osobnego bufora. Podobnie należy ustalić zasady wymiany
danych między sąsiednimi sektorami.

Warto zacząć od równoległości między sektorami — generowanie jest już
częściowo zrównoleglone w `TerrainMap.PrepareSectors`. Zagnieżdżanie
równoległego przetwarzania wszystkich komponentów warto dodać po pomiarach,
ponieważ narzut może przewyższyć zysk. Samo użycie `Parallel.For` nie
oznacza też pracy asynchronicznej względem wywołującego: metoda czeka na
zakończenie pętli. Przy dłuższych obliczeniach potrzebne będzie osobne
planowanie pracy w tle i odbieranie gotowych wyników przez renderer.
Zobacz [zalecenia .NET dotyczące równoległości](https://learn.microsoft.com/en-us/dotnet/standard/parallel-programming/potential-pitfalls-in-data-and-task-parallelism).

Nowe komponenty symulacji nie muszą automatycznie oznaczać nowych danych
GPU. Przekazuje się tylko to, czego shader potrzebuje do ustalenia wyglądu.
Jeżeli wilgotność wpływa wyłącznie na obliczany przez symulację rodzaj
roślinności, a shader nie korzysta z niej bezpośrednio, nie trzeba jej
przesyłać.

Przy kontynuowaniu należy najpierw sprawdzić aktualny stan kodu i zasady
z `AGENTS.md`. Do ustalenia pozostają paleta podłoża i roślinności,
znaczenie pokrycia roślinnością oraz zależności między komponentami.
Następny etap implementacji wymaga osobnego polecenia użytkownika.
