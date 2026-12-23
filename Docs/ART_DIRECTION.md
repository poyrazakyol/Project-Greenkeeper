# ART DIRECTION — Project: Greenkeeper

> Görsel yön dokümanı. Modeller, materyaller ve arayüz bu belgeye uyar.
> Bağlı dokümanlar: GDD v1.2 (P1 "Görsel Tatmin"), TDD v1.1, `ASSET_LIST.md`.
> Sürüm: v1.0 — 15 Kasım 2026

---

## 1. Tek cümlelik stil

**Temiz, stilize-gerçekçi:** gerçek dünya oranları ve gerçek nesneler, ama sade formlar, az detay, yumuşak ve doygun renkler. Referans his: *PowerWash Simulator*'ın okunaklılığı + *Lawn Mowing Simulator*'ın nesneleri, daha sade ve daha sıcak.

**Neden bu stil:**
- Oyunun yıldızı çim, şerit deseni ve çizgilerdir (procedural, shader'da). Modeller bunlarla yarışmamalı, onları çerçevelemeli.
- Sade formlar AI üretiminin kusurlarını (bozuk topoloji, doku dikişleri) gizler.
- Tek kişilik projede tutarlılık, detaydan daha önemlidir.

## 2. Kurallar

1. **Ölçek gerçektir.** Biçme makinesi gerçek bir biçme makinesi boyutundadır. Saha FIFA ölçüsündedir (105×68 m). Ölçek bozulursa oyuncu bunu hemen hisseder.
2. **Siluet önce gelir.** Her nesne 20 m'den tanınmalıdır. Küçük detay (vida, yazı, kablo) eklenmez.
3. **Yüzey sadedir.** Düz renk bölgeleri + hafif ton geçişi. Yoğun doku, yazı, logo, aşırı kir/pas yok.
4. **Hafif kullanılmışlık.** Aletler yeni değil ama bakımlı: kenarlarda hafif aşınma, tekerlekte hafif çamur. Hurda görünümü yok.
5. **Marka yok.** Gerçek marka, logo veya ürün adı kullanılmaz (lisans ve özgünlük).

## 3. Renk paleti

### Saha (shader'dan gelir, modeller bunlara uyum sağlar)
| Kullanım | Ton |
|---|---|
| Sağlıklı çim | Canlı, sıcak yeşil |
| Kuru çim | Hardal sarısı |
| Islak çim | Koyu, doygun yeşil |
| Saha boyası | Saf beyaz |
| Çizgi rehberi | Açık camgöbeği (yalnız rehber için ayrılmıştır, başka yerde kullanılmaz) |

### Ekipman
| Kullanım | Ton | Not |
|---|---|---|
| Ana gövde | Koyu orman yeşili | Çimden koyu, sahada kaybolmaz |
| Vurgu | Turuncu | Tutamaç, kapak, uyarı parçaları; oyuncunun gözü buraya gitsin |
| Metal | Orta gri, hafif parlak | Şasi, bıçak muhafazası |
| Lastik / plastik | Koyu antrasit | Siyah değil (siyah düz okunur) |
| Krem | Kırık beyaz | Etiket alanları, ince şeritler |

### Stadyum çevresi
| Kullanım | Ton |
|---|---|
| Beton / tribün | Açık sıcak gri |
| Koltuklar | Kulüp rengi (kademe başına değişebilir; Kademe 1 için soluk mavi) |
| Reklam panoları | Düz renk blokları, sahte ve jenerik içerik |
| Kale direkleri, korner bayrağı direği | Beyaz |
| Korner bayrağı | Sarı veya turuncu |

## 4. Teknik standart

### Poligon bütçesi (üçgen)
| Sınıf | Örnek | Bütçe |
|---|---|---|
| Elde tutulan / birinci şahıs görünen alet | Biçme makinesi, çizgi arabası, hortum | 3.000–8.000 |
| Küçük sahne nesnesi | Korner bayrağı, divot çatalı, kova | 300–1.500 |
| Orta yapı | Kale, kulübe, pano | 1.000–5.000 |
| Tekrarlanan modül | Tribün bloğu, çit parçası | ≤ 2.000 (birçok kopya olur) |

Çim bütçesi (≤ 4 ms GPU) oyunun en pahalı kalemi; modeller bu yüzden mütevazı kalmalı.

### Doku
- Varsayılan: **tek albedo (base color) doku, 1024²**. Alet başına en fazla 2048².
- Normal map yalnız gerekiyorsa. Metallic/roughness Unity materyalinden sabit değerle verilir.
- Tek materyal tercih edilir; en fazla 2 materyal.

### Unity import standardı
- **Birim:** 1 Unity birimi = 1 metre. Import'ta Scale Factor 1 olacak şekilde Blender'da düzeltilir.
- **Pivot:** zemine değen noktanın ortası (alt-merkez). Kapı ve kapak gibi dönen parçalarda menteşe.
- **Yön:** ön yüz +Z.
- **Dönüşümler uygulanmış** (Blender'da Apply All Transforms).
- **Format:** FBX (veya GLB). Animasyon yok, rig yok.
- **Materyal:** URP Lit, `Assets/_Project/Art/Materials/` altında; model içine gömülü materyal kullanılmaz.
- **Collider:** basit primitif (box/capsule); mesh collider yalnız gerekiyorsa.
- **İsimlendirme:** `SM_<Ad>` (mesh), `M_<Ad>` (materyal), `T_<Ad>_Albedo` (doku), `PF_<Ad>` (prefab).
- **Klasör:** `Assets/_Project/Art/Models/<Kategori>/`.

## 5. Üretim yolu

| Nesne türü | Yol | Neden |
|---|---|---|
| Karmaşık, organik formlu alet | **Tripo** → Blender temizlik → Unity | AI burada en çok zaman kazandırır |
| Basit geometrik yapı (kale, direk, pano, çit, tribün modülü) | **Kodla / Blender Python ile** | AI basit geometride bile bozuk topoloji üretir; silindir ve kutuyu kodla yapmak hem daha temiz hem daha hızlı |
| Ses | CC0 kütüphaneler (Freesound vb.) | Prosedürel sesler yer tutucu |

### Tripo → Unity kontrol listesi
1. Prompt şablonuyla üret (bölüm 6). 3–4 varyant al, en temiz silueti seç.
2. Blender'da: ölçeği gerçek boyuta getir, pivotu alt-merkeze taşı, Apply All Transforms.
3. Poligon bütçesini aşıyorsa Decimate.
4. Ayrık parçaları ve görünmeyen iç yüzleri temizle.
5. FBX olarak `Assets/_Project/Art/Models/<Kategori>/` altına koy.
6. Claude Code'a import, materyal ve prefab işini ver; bu belgeye uymasını iste.
7. Oyunda göz kontrolü: ölçek doğru mu, renk palete uyuyor mu, 20 m'den tanınıyor mu?

> Tripo'nun kullanım koşullarını (özellikle ücretsiz planda üretilen modellerin kullanım hakları) kendi planın için kontrol et. Proje ticari değil ama GitHub'da açık.

## 6. Tripo prompt şablonu

Tüm modellerde aynı şablon kullanılır; stil tutarlılığı buradan gelir.

```text
Create a 3D model of [NESNE].
Style: clean stylized-realistic game asset, simple readable forms, soft saturated colors, low detail, no text, no logos, no brand names.
Shape details: [SİLUET, ORANLAR, ANA PARÇALAR].
Colors: dark forest green main body, orange accents on [PARÇA], medium grey metal, dark charcoal rubber.
Materials: painted metal, rubber, plastic. Lightly used but well maintained.
Use case: first-person simulation game prop, real-world scale.
Output: clean geometry, readable silhouette, single object, no ground plane, neutral pose.
```

Mümkünse **image-to-3D** text-to-3D'den daha tutarlı sonuç verir: önce bir görsel üretici ile aynı stilde ön görünüm görseli üretip Tripo'ya o görseli vermek, tüm setin aynı elden çıkmış gibi görünmesini kolaylaştırır.

## 7. Arayüz (UI) dili

*(M.9-UI ile §7.1'e geçti.)* ~~Ayrıntılı tasarım Figma'da yapılacak; bu bölüm ortak zemin.~~

- **Panel:** *(M.9-UI ile §7.1'e geçti.)* ~~yarı saydam koyu orman yeşili, yuvarlatılmış köşe (8 px).~~
- **Metin:** kırık beyaz; vurgu turuncu (ekipman vurgusuyla aynı).
- **Durum renkleri:** iyi = yeşil, uyarı = hardal, kötü = kırmızımsı turuncu. Karne notları (A+…F) bu skaladan renk alır. *(Kâğıt belgelerde mürekkebe uyarlanır: §7.1.)*
- **Yazı tipi:** *(M.9-UI ile §7.1'e geçti.)* ~~tek, okunaklı bir sans-serif (karar Figma aşamasında).~~
- **Ton:** spor yayını grafiği + iş tableti. Ciddi ama sıcak; parodi değil.

### 7.1 UI dili (M.9-UI)

Referanslar `Docs/ui-ref/`: görsel dil için `karne-pano.png` ve `ana-menu.png`; `hud.png` ve `karne-yayin.png` yalnız yerleşim ve bilgi sırası için. Uygulama: `Assets/_Project/UI/GreenkeeperTheme.uss` (tüm UIDocument'lara `UI_DefaultTheme.tss` üzerinden gelir).

**İki katman kuralı**

| Katman | Ne | Görünüm |
|---|---|---|
| 1 — Dünya / HUD | HUD, ana menü, duraklatma, ayarlar, onay | Koyu yeşil **düz** bloklar, köşe yok; eğik kenar Painter2D (`SlantBlock`). Barlow Condensed. Kırık beyaz metin, turuncu vurgu. |
| 2 — Belgeler | Karne, sezon karnesi, sözleşme / terfi, dükkân | Karartılmış sahne üstünde **panoya kıstırılmış krem kâğıt**, −1,2° eğik. Alan adları matbu (Barlow), değerler **mavi tükenmez el yazısı** (Caveat). Sonuç kırmızı daire mühürle. |
| Bildirim | Sabah özeti, maç uyarısı, "hava kararıyor" | **Bantlı not kâğıdı**: krem kâğıt, üstte yarı saydam bant, hafif dönük. |

Bir ekran iki katmanı karıştırmaz. Belge butonları kâğıdın dışında, sağ altta durur.

**Renkler** (USS değişkeni → değer)

| Grup | Değişken | Değer |
|---|---|---|
| Dünya | `--gk-green-900` / `-800` / `-700` | `#14281C` / `#1C3426` / `#2A4A35` |
| Vurgu | `--gk-orange` (hover `--gk-orange-hover`) | `#E8782A` (`#F08C44`) |
| Metin | `--gk-offwhite` | `#F2EEE3` |
| Kâğıt | `--gk-paper`, `--gk-paper-line` | `#F4EEDC`, `#CFC6AE` |
| Matbu | `--gk-ink-black`, `--gk-ink-faint` | `#2A2A26`, `#6B655A` |
| Mürekkep | `--gk-ink-blue`, `--gk-ink-red` | `#2B4C8C`, `#B5462A` |
| Mühür | `--gk-stamp` | `#C8442A` |
| Pano | `--gk-board`, `--gk-clip` | `#8A5E3B`, `#B7BDC1` |
| Durum (katman 1) | `--gk-good` / `--gk-warn` / `--gk-bad` | `#76C44E` / `#D6AA2E` / `#E2623C` |
| Karartma | `--gk-dim` | `rgba(8,18,12,0.9)` |

Renk kodda yazılmaz; Painter2D bileşenleri de rengi USS özel özelliğinden okur. Proje **lineer renk uzayında**: UI alfası lineer ışıkta karışır, bu yüzden karartmalar sRGB'de beklenenden açık görünür (belge 0,9, duraklatma 0,72).

**Kâğıtta notlar:** iyi (A+/A/B) mavi mürekkep; uyarı (C/D) kırmızı mürekkep; kötü (F) kırmızı mürekkep ve etrafında elle çizilmiş kırmızı halka (`InkCircle`). Mühür yazısı notun sınıfından: ONAYLANDI / ŞARTLI / YETERSİZ. HUD katmanı §7'deki yeşil / hardal / kırmızımsı turuncu skalayı kullanır.

**Yazı tipleri** (`UI/Fonts/`, statik FontAsset `FA_*.asset`, OFL)

| Font | Ağırlık | Kullanım |
|---|---|---|
| Barlow Condensed | SemiBold | aralıklı küçük başlık, form no, çipler |
| Barlow Condensed | Bold | başlık, buton, HUD metni |
| Barlow Condensed | ExtraBold | dev başlık, para, mühür harfi |
| Barlow | Regular | gövde, alan adları (varsayılan, yedek font) |
| Barlow | SemiBold | dükkân ürün adı |
| Caveat | SemiBold | el yazısı değerler, notlar |

Diğer ağırlıklar projede yok. USS'te `text-transform` yok: dinamik metin `TrText.Upper` ile büyütülür (i→İ, ı→I); statik metin UXML'e büyük harfle yazılır.

**Butonlar:** birincil = turuncu dolgu, koyu yeşil yazı, sağda ⏎ (`EnterGlyph`). İkincil = kırık beyaz çerçeve, şeffaf; belgelerin üstünde koyu yeşil dolgu. Menü öğesi = solda ince eğik çubuk; hover/focus'ta çubuk ve yazı turuncu.

**Gölge ve eğik kenar:** USS'te `box-shadow` ve `clip-path` kullanılmaz. Gölge, arkaya kaydırılmış iki yarı saydam koyu katmandır (`.drop`, 6 px ve 14 px, α 0,18). Eğik kenar, mühür, imza, F halkası, ⏎ ve ana menü sahası Painter2D ile çizilir (`SlantBlock`, `StampElement`, `SignatureElement`, `InkCircle`, `EnterGlyph`, `PitchArt`).

**Animasyon** (yalnız USS transition; zamanlama UI zamanlayıcısıyla, `Time.timeScale`'den bağımsız)

| Adım | Süre |
|---|---|
| Kâğıt aşağıdan kayar | 0,45 sn, ease-out-cubic |
| Satırlar "yazılır" (kâğıt renkli örtü sağdan sola çekilir) | satır başı 0,18 sn, 0,15 sn arayla |
| Mühür iner (büyük → küçük, -28° → -12°) | 0,22 sn, ease-out-back; inişte pano 4 px sarsılır, mühür sesi (`SFX_Stamp.wav`, varsa) |
| Sözleşme imzası | ~0,4 sn |
| Not kâğıdı belirir | 0,25 sn |

Animasyon sürerken ilk Enter son hâle atlar, ikinci Enter kapatır; buton tıklaması hemen çalışır. Örtü varsayılan olarak **açıktır**; yalnız giriş sırasında kapanır. Bu sayede animasyon hiç çalışmasa da değerler okunur.

**Teknik not:** Label'a çocuk eleman eklenmez. Çocuğu olan Label metnini ölçmez ve küçülür; örtü ve F halkası bu yüzden Label'ın kardeşidir (`UiLanguageTests.Uxml_NoLabelHasChildren`).

---

## 8. Işık ve renk (M.10a)

Değerlerin kaynağı `Look_Stadium.asset` (ışık, gökyüzü, sis, renk ayarı) ve `GrassRender_Default.asset` (çim). Bu bölüm niyeti anlatır; sayı değişecekse asset'te değişir.

**Gün**

| Vakit | `Time01` | His | Işık |
|---|---|---|---|
| Sabah | 0 | Sıcak, taze | Alçak doğu güneşi, krem ufuk, uzun gölge |
| Öğle | 0,44–0,56 | Net, yayın görüntüsü | Yüksek ve nötr güneş, mavi gök, kısa gölge |
| İkindi | 0,76 | Sabahın eşi, karşı yönden | Sıcak batı güneşi |
| Gün batımı | 0,86 → 0,93 | Uyarı: gün bitiyor | Güneş söner, ufuk turuncu-pembe, projektörler yanar |
| Son an | 1 | Akşam, ama iş görülür | Yukarısı yumuşak lacivert, düz ve nötr dolgu ışığı |

**Kurallar**
1. **Önce okunurluk.** Beyaz çizgi, biçme şeridi ve alet günün her anında rahat seçilir. Sürüş açısında komşu şeritlerin parlaklık farkı %20'nin altına inmez.
2. **Çim yeşildir.** Açık şerit limon sarısına, pay şeridi neona kaçmaz. Referans açık şerit: sabah `#A8C660`, öğle `#97C268`.
3. **Biçilmiş çim uzun çimden açıktır.** Pay şeridi sahadan mat ve koyudur; göz sahada kalır.
4. **Gölge renk değiştirmez.** Sabah, ikindi ve akşam ortam ışığı mavi değil sıcak-nötrdür; mavi ortam çimdeki gölgeyi camgöbeği yapar.
5. **Alet yere basar.** Her itilen aletin altında güneşten bağımsız temas gölgesi vardır (`ToolContactShadow`).
6. **Yalnız projektör camı kendi ışığını verir.** Pano, ağ ve direkler sahneyle birlikte kararır.
7. **Siyah ezilmez.** Koyu antrasit parçaların hacmi öğlen de görünür; kontrast bunu bozacak kadar açılmaz.
8. **Post ölçülüdür.** Neutral tonemapping, hafif bloom ve vignette, SSAO. Arayüz etkilenmez. Her efekt `VisualOptions` üzerinden kapatılabilir.
9. **Hasar topraktır.** Divotun kenarı kırık, içi kabarık toprak; yeni yama çevresiyle aynı yeşilin daha açığıdır, aralarından biraz toprak görünür.

**Malzeme:** boyalı metal ve plastik smoothness 0,35–0,45; galvaniz 0,42 ve metallic 0,6; ahşap, beton, yaprak 0,08–0,18; lastik 0,1; pano 0,12.
