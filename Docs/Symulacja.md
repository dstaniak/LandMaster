# Symulacja

Dokument opisuje plan działania programu symulacji, a tym samym reguły rządzące
światem gry.

## Świat gry

Świat gry ma za zadanie symulowanie zjawisk naturalnych w bardzo uproszczony
sposób nadający się do zabawy typu sandbox. Główne skupienie symulacji to
świat materii nieożywionej, czyli teren oraz zjawiska naturalne jak płynąca
woda, erozja terenu oraz ożywionej jak wzrost i obumieranie roślinności oraz
pojawianie się i zanikanie gatunków zwierząt.

### Elementy

Nieożywione:
- teren,
- woda,
- wiatr,
- temperatura,
- ogień.

Ożywione:
- rośliny,
- zwierzęta.

### Gracz

Gracz może wpływać na świat w rozmaity sposób korzystając z dostępnych żywiołów.
Może kształtować teren, zmieniać rodzaj gleby, stosować podmuchy wiatru,
wywoływać deszcz lub śnieg, zmieniać temperaturę i nasłonecznienie, rozniecać
ogień bezpośrednio lub pośrednio (piorun z burzy), dodawać podziemne źródła
wody.

### Teren

Teren zbudowany jest z kafelków. Każdy z kafelków to kwadrat w rzucie z góry.
Każdy kafelek ma też wysokość. Rysowanie dokonuje się przez liniową interpolację
wysokości poszczególnych punktów kafelków w kierunku sąsiadów. Dzięki temu teren
nie jest pikselowaty tylko raczej zbudowany z krzywizn. (TODO: Sprawdzić

Teren zostanie tworzony losowo. Zasady generowania wzgórz i równin jeszcze nie
zostały opracowane.

(TODO: Pozyskać i opracować zasady generowania terenu dla różnych rzeźb.)

### Woda

Każdy kafelek terenu posiada właściwość wilgotności. Wartości wilgotności są to:
- sucho (0%),
- słabo (14%),
- lekko (28%),
- średnio (42%),
- dobrze (56%),
- dużo (70%),
- mocno (84%),
- całkowicie (100%).

Woda może padać z chmur lub wydobywać się spod ziemi. Może też zostać nałożona
podczas generowania terenu. Woda spływa na sąsiednie, niżej położone kafelki
terenu. Każde spłynięcie wymaga zmniejszenia wilgotności kafelka źródłowego.
Spływanie na sąsiednie, niżej położone kafelki, odbywa się aż do wyczerpania
wilgotności kafelka źródłowego. Kafelki też wysychają, to znaczy, że jeśli woda
nie spływa z kafelka, jego wilgotność po prostu się zmniejsza o jeden stopień.
(Uwaga: Rozważyć dokładne sterowanie wilgotnością za pomocą wartości float,
wtedy uwzględnić parowanie i wsiąkanie jako jakiś procent utraty wilgotności
oraz spływanie też jako jakiś procent zamiast wartości całkowitych. Wartości
całkowite użyć tylko dla graficznego efektu jako progi, prawdopodobnie je wtedy
zmodyfikować).

Woda stanowi podstawowy element niezbędny do życia i jest wymagana dla powstania
i podtrzymania roślinności i zwierząt.

## Partycjonowanie świata gry

Świat gry podzielony jest na sektory 64x64 kwadratowych pól. Każde pole zawiera
właściwości, które definiują stan symulacji i umożliwiają postęp zjawisk
symulowanych.

Sektory widoczne na ekranie są w pełni symulowane, to znaczy, że dla każdego
takiego sektora wykonywane jest pełne przetwarzanie programów zjawisk jak
spływająca woda, padający deszcz, nasłonecznienie, temperatura, rozwój oraz
zamieranie roślinności, pojawianie się i znikanie zwierząt.

Zakres geograficzny pełnej symulacji może zostać rozszerzony na sektory
niewidoczne wg zasobów karty układu graficznego. (Uwaga: rozważyć czy symulacji
części systemów nie powinien wykonywać główny procesor.)

W sektorach nieobjętych aktualnie symulacją, to jest w sektorach zbyt odległych
od aktualnej pozycji gracza nie dzieje się nic. Dane tych sektorów powinny
zostać odłożone w pliku na dysku dla szybkiego ich odtworzenia, wyrzucone z RAM
i wyłączone z przetwarzania. W przypadku zbliżania się do takich sektorów,
należy je ponownie załadować do pamięci