# Symulacja

Dokument opisuje plan działania programu symulacji, a tym samym reguły rządzące
światem gry.

## Świat gry

Świat gry ma za zadanie symulowanie zjawisk naturalnych w bardzo uproszczony
sposób nadający się do zabawy typu sandbox. Główne skupienie symulacji to
świat materii nieożywionej, czyli teren oraz zjawiska naturalne jak płynąca
woda, erozja terenu oraz ożywionej jak wzrost i obumieranie roślinności oraz
pojawianie się i zanikanie gatunków zwierząt.

### Gracz

Gracz może wpływać na świat w rozmaity sposób korzystając z dostępnych żywiołów.
Może kształtować teren, zmieniać rodzaj gleby, stosować podmuchy wiatru,
wywoływać deszcz lub śnieg, zmieniać temperaturę i nasłonecznienie, rozniecać
ogień bezpośrednio lub pośrednio (piorun z burzy), dodawać podziemne źródła
wody.

Pozyskiwanie punktów jeszcze pozostaje nieustalone w trybie rozgrywki poza
sandbox.

### Elementy

Nieożywione:
- astronomia,
- teren,
- woda,
- wiatr,
- temperatura,
- nasłonecznienie,
- ogień.

Ożywione:
- rośliny,
- zwierzęta.

### Elementy nieożywione

#### Astronomia

Cała mapa ma globalne ustawienie astronomiczne, to znaczy ramy czasowe w jakich
następują zmiany różnych zadanych wartości:
- długość doby,
- długość roku,
- ilość pór doku.

Dodatkowo między porami roku tworzy się przejścia, które określają stopniowanie
zmian wartości. Wszystkie funkcje wygładzające (easings) powinny być dostępne.

Domyślne wartości to:
- długość dnia = 12 h,
- długość nocy = 12 h,
- długość roku = 365 dób (dla uproszczenia nie ma ułamków i roku przestępnego),
- ilość pór roku = 4,
- przejście między dniem a nocą = easeInOutCubic,
- przejście między nocą a dniem = easeInOutCubic,
- przejście między porami roku = easeInOutCubic; możliwe do ustawienia dla
  każdej granicy indywidualnie.

Jeśli wartość została określona jako astronomiczna, to znaczy, że nie jest to
wartość bezwzględna, ale można ją ustawić dla każdej pory roku, dla dnia i dla
nocy oddzielnie.

Przykładowo, temperatura średnia, która jest wartością astronomiczną może być
ustawiona następująco:
- zima, noc = -20,
- zima, dzień = -5,
- wiosna, noc = 5,
- wiosna, dzień = 15,
- lato, noc = 15,
- lato, dzień = 30,
- jesień, noc = 2,
- jesień, dzień = 10.

Przejścia między dniem a nocą mogą zostać ustawione następująco:
- zima, noc-dzień = easeInOutBounce,
- zima, dzień-noc = easeInExpo,
- ... itd.

Przejścia między porami roku mogą zostać ustawione następująco:
- 1-2 = easeInOutSine,
- 2-3 = easeInOutQuart,
- 3-4 = easeInQuad,
- 4-1 = easeOutBounce.

To oczywiście tylko przykłady, a funkcje mogą być różne.

#### Teren

Teren zbudowany jest z kafelków. Każdy z kafelków to kwadrat w rzucie z góry.
Każdy kafelek ma też wysokość. Rysowanie dokonuje się przez liniową interpolację
wysokości poszczególnych punktów kafelków w kierunku sąsiadów. Dzięki temu teren
nie jest pikselowaty tylko raczej zbudowany z krzywizn. (TODO: Sprawdzić

Teren zostanie tworzony losowo. Zasady generowania wzgórz i równin jeszcze nie
zostały opracowane.

(TODO: Pozyskać i opracować zasady generowania terenu dla różnych rzeźb.)

#### Woda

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

#### Wiatr (astronomiczny)

Może łamać rośliny lub przemieszczać masy wodne. Może też powodować erozję gleb
lub przemieszczanie piasku na tereny bardziej żyzne. Sprzyja przenoszeniu
nasion na większe odległości. Może nieść ze sobą temperaturę i w ten sposób
wpływać na temperaturę chwilową. Niesie też wilgotność. Suchy wiatr wysusza,
wilgotny przynosi deszcz.

#### Temperatura średnia (astronomiczna)

Ustawiona średnia temperatura dla danego regionu (sektora). Wpływ na temperaturę
chwilową mają też nasłonecznienie oraz wiatr. Umożliwia lub nie przeżywanie
określonych gatunków roślin i zwierząt.

#### Nasłonecznienie (astronomiczne)

Wpływa na temperaturę chwilową oraz na działanie organizmów żywych. Ustawiane 
dla sektora.

#### Ogień

Ogień to żywioł, który potrzebuje powietrza i materii organicznej o niskiej
wilgotności do rozprzestrzeniania się. Symulacja jak inne automaty komórkowe.
Źródła: piorun lub ingerencja gracza. Rozprzestrzenia się na kafelki o niskiej
wilgotności, które zawierają roślinność. Zabija wszelkie żywe stworzenia, które
znajdują się na kafelku objętym pożogą.

### Elementy ożywione

#### Rośliny

#### Zwierzęta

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
zostać odłożone w pliku na dysku wraz ze znacznikiem czasu gry, dla 
późniejszego ich odtworzenia i przeprowadzenia przyspieszonej symulacji. 
Wyrzucone z RAM zostają wyłączone z przetwarzania. W przypadku zbliżania się do
takich sektorów, należy je ponownie załadować do pamięci i, po odczytaniu ich
pierwotnego znacznika czasu, w uproszczony i przyspieszony sposób zasymulować
upływ czasu.