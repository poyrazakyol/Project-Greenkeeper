# BALANCE — sezon dengesi

> **Güncel bölüm M.10d'dir (2026-12-28).** Altındaki M.8.5 bölümleri geçmiş kayıttır: hava, yakıt, olay ve üçte bir kuralı yokken ölçüldü, bugünkü sayılar değildir.

# M.10d — hava, yakıt, olaylar ve dokuz yükseltme

Kaynak: `SeasonBalanceTests.BalanceReport` ([Explicit], ~4 dk). Üç oyuncu profili × 200 hava tohumu. Gerçek asset'ler ve gerçek saf çekirdekler kullanılır; yalnız oyuncu modeldir. Tablolar test çıktısından olduğu gibi aktarılır.

**Erken biten gün (2026-12-28):** Oyuncular işleri bitince günü bitirir; kalan saatlerin kuruması ve yağmuru oyundakiyle aynı fonksiyondan (`PitchMoistureSim.FinishDay`) geçer, fıskiyeler o saatlerde sulamaz. Rapor yeniden koşuldu: bütün sayılar aynı kaldı, çünkü düzenek günün havasını zaten sonuna kadar sayıyordu.

## Ölçütler

| Ölçüt | Hedef | Sonuç | |
|---|---|---|---|
| İyi oyuncu terfisi | ≥ %95 gün 5, tamamı ≤ gün 8 | %100 gün 5 | ✓ |
| Ortalama / acemi terfisi | ≥ %90 ≤ gün 8 / ≤ gün 14 | %98 / %95 | ✓ |
| **Asıl ölçüt:** stadyum makinesi sezon bitmeden ≥ 2 gün | iyi oyuncu | tohumların %100'ünde (gün 11'de alır, 3 gün kullanır) | ✓ |
| Teklif sayısı, iyi | 5–6 | 5,9 | ✓ |
| Teklif sayısı, ortalama | 5–6 | 6,7 | biraz fazla, böyle kalıyor (Poyraz) |
| İlk zorluk (sıcak, yağmur, olay) | gün 3 ya da 4 | her tohumda (1.000 tohumlu test) | ✓ |
| Teklif sayısı, acemi | 3–4 | 5,6 | fazla: sezonu 19 gün sürüyor, ucuz teklifleri topluyor; böyle kalıyor (Poyraz) |
| Acemi, 2. K2 maçından itibaren en sık not | C | 2. maç C %61, 3. maç C %72 | ✓ |
| Hiç dokunulmamış saha | iki kademede de F | F (yağmur nemi kusursuz yapsa bile) | ✓ |
| K1'de yalnız %20 biçilmiş, başka iş yok | C'nin altı | C'nin altında (testli) | ✓ |
| Alınabilir hedefsiz gün | yok | 0 | ✓ |
| İş / süre | taban ≥ 1,8, tam K2 seti ≤ 1,0 | 2,72 → 0,99 | ✓ (üst uç sınırda) |
| Kuru dönemde hiç sulamayan K1 | nemden B üstü alamaz | nem notu ~45 | ✓ |
| Yakıt | günde ~1 dolum | iyi 0,97 · ortalama 0,76 · acemi 0,46 | ✓ |
| Sepet + yakıt payı | iş süresinin ≤ %12'si | ~%4 | ✓ |

## Profiller

| Profil | Günün çalışılan payı | Biçme verimi | HUD güvenli sınırına uyma | Çizgi sapması | Plan |
|---|---|---|---|---|---|
| Acemi | %45 | 0,80 | geçişlerin %50'si | 6 cm | En uzun çimden başlar, az sular, eline geçen parayı harcar |
| Ortalama | %65 | 0,88 | %85 | 3,5 cm | Maça göre şerit seçer, biriktirmez |
| İyi | %85 | 0,95 | %100 | 2 cm | Maça göre şerit seçer, sıradaki makine için biriktirir |

## Sezon sonucu

| Profil | Terfi g5 / ≤g8 / ≤g14 | En geç | Sezon sonu (ortanca gün) | Teklif | Stadyum mak. ≥ 2 gün | Gelir ₺ | Hedefsiz gün | Dolum / gün | Sepet + yakıt payı |
|---|---|---|---|---|---|---|---|---|---|
| Acemi | %0 / %35 / %95 | 17 | 19 | 5,6 (4–8) | %1 | 6941 | 0 | 0,46 | %3,7 |
| Ortalama | %25 / %98 / %100 | 11 | 16 | 6,7 (6–8) | %65 | 11644 | 0 | 0,76 | %4,1 |
| İyi | %100 / %100 / %100 | 5 | 13 | 5,9 (4–7) | %100 | 11817 | 0 | 0,97 | %3,8 |

## Hangi teklif kaçıncı gün

Ortanca gün, parantezde en erken – en geç, sonra o teklifi sezonda alan tohumların payı.

| Teklif | Fiyat ₺ | Acemi | Ortalama | İyi |
|---|---|---|---|---|
| Geniş Biçme Makinesi | 1400 | gün 12 (9–18), %100 | gün 9 (6–12), %100 | gün 6 (6–6), %100 |
| Çizgi Arabası Pro | 800 | gün 11 (9–15), %100 | gün 11 (8–14), %100 | gün 8 (8–11), %77 |
| Yüksek Basınçlı Hortum | 600 | gün 6 (6–9), %100 | gün 11 (6–11), %100 | gün 8 (8–11), %90 |
| Geniş Çatal | 400 | gün 3 (3–6), %100 | gün 3 (3–8), %100 | gün 3 (3–3), %100 |
| Fıskiye (2 adet) | 800 | gün 14 (11–20), %91 | gün 6 (3–9), %100 | gün 8 (8–11), %89 |
| Silindirli Stadyum Makinesi | 3200 | gün 20 (20–20), %0 | gün 14 (11–17), %64 | gün 11 (11–11), %100 |
| Lazerli Çizgi Arabası | 1500 | gün 23 (23–23), %0 | gün 14 (14–14), %7 | – |
| Yağmurlama Tabancası | 1400 | gün 17 (14–23), %42 | gün 14 (11–17), %27 | – |
| Fıskiye (2 adet daha) | 1200 | gün 20 (14–23), %22 | gün 11 (11–14), %73 | gün 11 (11–11), %30 |

Dokuz teklifin toplamı 11.300 ₺. İyi oyuncu sezonu ~4.500 ₺ ve alınacak birkaç teklifle bitirir, para sonda da işe yarar.

## Gün gün not ve para

Aynı günde K1 ve K2 karışık görünen satırlar, tohumların bir kısmının o güne kadar terfi etmiş olmasındandır; kademe sütunu çoğunluğu gösterir.

#### Acemi

| Gün | Maç | Toplam (ortanca) | En kötü – en iyi | Boy | Çizgi | Nem | Hasar | Biçilen | Akşam bakiyesi ₺ |
|---|---|---|---|---|---|---|---|---|---|
| 1 | – | – | – | – | – | – | – | %5 | 0 |
| 2 | K1 · C %99 D %1 | **64** | 59 – 69 | 23 | 99 | 45 | 98 | %0 | 500 |
| 3 | – | – | – | – | – | – | – | %4 | 100 |
| 4 | – | – | – | – | – | – | – | %3 | 100 |
| 5 | K1 · B %43 C %57 | **71** | 60 – 82 | 43 | 100 | 53 | 91 | %2 | 600 |
| 6 | – | – | – | – | – | – | – | %3 | 0 |
| 7 | – | – | – | – | – | – | – | %3 | 0 |
| 8 | K1 · A %11 B %61 C %27 | **80** | 65 – 90 | 67 | 100 | 57 | 88 | %2 | 1000 |
| 9 | – | – | – | – | – | – | – | %5 | 200 |
| 10 | K2 · C %43 D %56 | **58** | 47 – 72 | 33 | 80 | 45 | 65 | %2 | 500 |
| 11 | K1 · A %40 B %51 C %8 | **83** | 73 – 93 | 77 | 100 | 64 | 88 | %3 | 1200 |
| 12 | – | – | – | – | – | – | – | %6 | 400 |
| 13 | K2 · B %0 C %48 D %50 | **61** | 46 – 76 | 43 | 81 | 46 | 57 | %2 | 900 |
| 14 | K1 · A %41 B %58 | **84** | 76 – 93 | 84 | 100 | 55 | 84 | %5 | 850 |
| 15 | – | – | – | – | – | – | – | %6 | 500 |
| 16 | K2 · B %5 C %63 D %30 | **66** | 49 – 82 | 55 | 80 | 48 | 51 | %3 | 1800 |
| 17 | – | – | – | – | – | – | – | %7 | 600 |
| 18 | – | – | – | – | – | – | – | %7 | 500 |
| 19 | K2 · B %7 C %72 D %19 | **67** | 55 – 81 | 64 | 80 | 47 | 48 | %3 | 2000 |

#### Ortalama

| Gün | Maç | Toplam (ortanca) | En kötü – en iyi | Boy | Çizgi | Nem | Hasar | Biçilen | Akşam bakiyesi ₺ |
|---|---|---|---|---|---|---|---|---|---|
| 1 | – | – | – | – | – | – | – | %3 | 0 |
| 2 | K1 · B %25 C %75 | **73** | 68 – 77 | 36 | 100 | 67 | 96 | %4 | 500 |
| 3 | – | – | – | – | – | – | – | %5 | 100 |
| 4 | – | – | – | – | – | – | – | %5 | 100 |
| 5 | K1 · A %43 B %54 C %2 | **86** | 73 – 92 | 78 | 100 | 79 | 87 | %6 | 1200 |
| 6 | – | – | – | – | – | – | – | %4 | 300 |
| 7 | – | – | – | – | – | – | – | %2 | 550 |
| 8 | K1 · A %75 B %24 | **91** | 79 – 94 | 83 | 100 | 83 | 95 | %6 | 1550 |
| 9 | – | – | – | – | – | – | – | %5 | 400 |
| 10 | K2 · A %1 B %79 C %18 | **82** | 68 – 90 | 64 | 100 | 80 | 63 | %7 | 2650 |
| 11 | – | – | – | – | – | – | – | %10 | 250 |
| 12 | – | – | – | – | – | – | – | %6 | 250 |
| 13 | K2 · A %28 B %70 C %1 | **88** | 70 – 94 | 85 | 100 | 89 | 52 | %11 | 3675 |
| 14 | – | – | – | – | – | – | – | %13 | 850 |
| 15 | – | – | – | – | – | – | – | %11 | 850 |
| 16 | K2 · A %48 B %52 | **91** | 80 – 94 | 92 | 100 | 93 | 47 | %16 | 4225 |

#### İyi

| Gün | Maç | Toplam (ortanca) | En kötü – en iyi | Boy | Çizgi | Nem | Hasar | Biçilen | Akşam bakiyesi ₺ |
|---|---|---|---|---|---|---|---|---|---|
| 1 | – | – | – | – | – | – | – | %5 | 0 |
| 2 | K1 · B %100 | **80** | 76 – 84 | 43 | 100 | 97 | 100 | %7 | 1000 |
| 3 | – | – | – | – | – | – | – | %6 | 600 |
| 4 | – | – | – | – | – | – | – | %11 | 600 |
| 5 | K1 · A %72 B %27 | **91** | 76 – 94 | 78 | 100 | 100 | 100 | %8 | 1850 |
| 6 | – | – | – | – | – | – | – | %5 | 450 |
| 7 | K2 · B %58 C %41 | **77** | 62 – 85 | 41 | 100 | 93 | 100 | %11 | 2950 |
| 8 | – | – | – | – | – | – | – | %11 | 750 |
| 9 | – | – | – | – | – | – | – | %15 | 750 |
| 10 | K2 · A %44 B %56 | **90** | 76 – 94 | 72 | 100 | 100 | 100 | %6 | 4588 |
| 11 | – | – | – | – | – | – | – | %20 | 350 |
| 12 | – | – | – | – | – | – | – | %22 | 350 |
| 13 | K2 · A+ %20 A %67 B %12 | **94** | 82 – 97 | 83 | 100 | 100 | 100 | %12 | 4475 |

## Terfiden sonraki maçlar

Ortanca toplam not ve harf dağılımı.

| Profil | 1. K2 maçı | 2. K2 maçı | 3. K2 maçı |
|---|---|---|---|
| Acemi | 60 · B %1 C %50 D %49 | 65 · B %2 C %61 D %36 | 68 · B %10 C %72 D %17 |
| Ortalama | 77 · B %66 C %33 | 88 · A %20 B %79 C %1 | 91 · A %47 B %52 |
| İyi | 77 · B %58 C %41 | 90 · A %44 B %56 | 94 · A+ %20 A %67 B %12 |

İlk K2 maçı acemiye zor gelir, sonra düzelir. Bunu tek bir ayar sağladı: K2 nem alt sınırı 35 → 30. Önceki ölçümde acemi 2. K2 maçında da çoğunlukla D alıyordu (C %36, D %61). Nem kesintisini küçültmek tek başına yetmedi.

## Hava ve olaylar terfiyi ne kadar geciktiriyor

| Profil | Ortalama terfi günü, sakin | havalı ve olaylı | Fark (gün) | Geç kalan tohum |
|---|---|---|---|---|
| Acemi | 11,21 | 11,08 | -0,14 | %28 |
| Ortalama | 7,70 | 7,33 | -0,38 | %8 |
| İyi | 5,00 | 5,00 | +0,00 | %0 |

Ortalamada gecikme yok, çünkü yağmur bedava sulamadır. Son sütun, sakin sezona göre daha geç terfi eden tohumların payıdır (her seferinde en az bir maç).

## Sulama ne kazandırıyor

| Hiç sulamazsa | Terfi g5 / ≤g8 / ≤g14 | Nem notu 1. / 2. / 3. / 4. / 5. maç (ortanca) | Toplam |
|---|---|---|---|
| Acemi, sular | %0 / %35 / %95 | 45 / 53 / 57 / 56 / 51 | 64 / 71 / 80 / 79 / 67 |
| Acemi, sulamaz | %0 / %37 / %99 | 45 / 46 / 58 / 54 / 54 | 64 / 71 / 81 / 77 / 66 |
| Ortalama, sular | %25 / %98 / %100 | 67 / 79 / 82 / 80 / 89 | 73 / 86 / 89 / 82 / 88 |
| Ortalama, sulamaz | %23 / %100 / %100 | 45 / 46 / 55 / 42 / 53 | 72 / 83 / 84 / 76 / 83 |
| İyi, sular | %100 / %100 / %100 | 97 / 100 / 93 / 100 / 100 | 80 / 91 / 77 / 90 / 94 |
| İyi, sulamaz | %100 / %100 / %100 | 45 / 46 / 35 / 42 / 54 | 79 / 86 / 74 / 83 / 87 |

İlk maçta sulama ile biçme başa baştır (gerçek bir seçim). 2. maçtan sonra sulamayan iyi oyuncu 3–7 puan kaybeder. K2 nem sınırı 30'a inince sulamanın K2'deki değeri azaldı (önce 5–14 puandı); nem notu yine de 35–54'te kalır. Acemi modeli zaten çok az suladığı için onda fark görünmez.

**Bedeli:** sulama önem kazansın diye başlangıç ve gece nemi düşürüldü. Bu yüzden ortalama oyuncunun gün 5 terfisi %94'ten %25'e indi; çoğu tohumda terfi gün 8'e kaydı ve sezon 13 yerine 16 gün sürüyor.

## Bütün işler ne kadar sürüyor

Bir maç döngüsü (3 gün, 1.440 s), kayıpsız oynayışla. Onarım, düzenekte gerçek bir maç hasarı üretilip çatallanarak ölçülür.

| Set | Biçme s | Sulama s | Çizgi s | Onarım s | İş s | Oran |
|---|---|---|---|---|---|---|
| K1 başlangıç aletleri | 3282 | 287 | 127 | 228 | 3924 | **2,72** |
| K2 tam set | 1040 | 148 | 85 | 159 | 1431 | **0,99** |

## Değişen değerler

| Asset · alan | Eski | Yeni | Gerekçe |
|---|---|---|---|
| Biçme şeridi · hız · sepet · depo: başlangıç | 0,5 m · ×1,5 · 50 L · – | depo 90 s | Günde ~1 dolum |
| … geniş makine | 0,65 m · ×1,9 · 80 L · – | 0,8 m · ×1,7 · 100 L · 130 s | Fark hızdan değil şeritten gelsin |
| … stadyum makinesi | – | 1,2 m · ×1,8 · 160 L · 300 s | Tam setle iş yetişsin |
| Hortum Pro / yağmurlama tabancası | r 2,0 m / – | r 2,6 m / r 3,5 m, menzil 14 m | Gözle görülür kademe |
| Hortumlar `moisturePerLiter` | 1,4 | 2,2 | Günlük işe sığsın |
| Fıskiye | – | r 11 m, 0,22 nem/s; 2, sonra 4 adet | 20 birim ~90 s; unutulursa su basar |
| Geniş çatal | – | r 1,6 m, 360 hasar/s, erişim 4,5 m | K2 onarımı 228 → 159 s |
| Buharlaşma / gün | 18 | açık 11 · bulutlu 8 · sıcak 18 (tam gölgede 9) | Hava her sabah farklı karar verdirsin |
| Yağmur | – | +30, çukurlarda +70; sepet ×1,4 | Bedava sulama + birikinti |
| Başlangıç nemi · gece hedefi · gece payı | 50 · 50 · 0,60 | 38 (±10 geniş lekeli) · 43 · 0,55 | Sulamasız saha kuru görünsün ve puan kaybetsin |
| Varsayılan kesim boyu (iki itme makinesi) | 25 mm | 40 mm | İlk gün 58 mm'lik çimde de üçte bir kuralına uysun |
| Fiyatlar ₺ | 2.500 / 1.500 / 1.000 | tablo yukarıda | Geliri artırmadan 5–6 teklif |

Hava olasılıkları: açık ve bulutlu 0,32, sıcak ve yağmur 0,18; sakin günde olay şansı 0,40. 3. gün de sakin geçerse 4. güne bir zorluk konur (yağmur %15, sıcak ve köstebek kalanı yarı yarıya). Yağmurun payı bilerek düşük: üçte bir olduğunda tohumların yarısından fazlasında 2. maça kadar yağmur yağıyor ve sulamak bir şey kazandırmıyordu. Derbi: not eşikleri +4, ödeme ×1,6. Maç ücretleri değişmedi (1.000 / 2.500 ₺).

## Not kuralları: eski ve yeni

M.8.5 ile bugün arasında denetimin not kurallarında değişen her şey.

| Kural | Eski | Yeni | Yön | Neden |
|---|---|---|---|---|
| K1 boy bandı | 25–50 ±10 mm | 25–45 ±5 mm | sıkı | Biçilmemiş saha geçer not alıyordu |
| K1 ideal boy | 25–35 mm | 25–40 mm | gevşek | Bir gece büyüyen şerit idealde kalsın |
| K1 alan eğrisi: 80 puan için gereken alan | %50 | %20 | gevşek | Biçilmemiş çimin bedava payı kalktı, ilk maçta B ulaşılır kalsın |
| K1 alan eğrisi: tam puan için gereken alan | %70 | %70 | aynı | |
| K1 hasar kaleminin sıfırlandığı oran | %15 | %20 | gevşek | Köstebek ve antrenman eklendi |
| K2 ideal boy | 22–28 mm | 20–30 mm | gevşek | Terfi sonrası düşüş C'de kalsın |
| K2 alan eğrisi: 80 puan / tam puan için gereken alan | %40 / %85 | %30 / %80 | gevşek | Aynı |
| K2 nem alt sınırı | 40 | 30 (Bölüm A'da 35) | gevşek | Acemi K2'de takılmasın |
| K2 hasar kaleminin sıfırlandığı oran | %8 | %12 | gevşek | Köstebek ve antrenman eklendi |
| Nem kalemi, tam puan için gereken alan K1 / K2 | %70 / %85 | %90 / %90 | sıkı | Kuru yerler varken nem 100 çıkıyordu |
| Nem kalemi, ara puan | K1 %50, K2 %40 alanda 80 puan | %60 alanda 65 puan | sıkı | Aynı |
| Görünen kuru ve su basmış alan | ceza yok | ilk %2 serbest, sonrası en çok 35 puan kesinti | sıkı | Aynı |
| Yıpranmış çim (sağlık < 60) | sayılmaz | yarım hasarlı sayılır | sıkı | Üçte bir kuralı |
| Hafif aşınma (hasar < 30) | hiç iyileşmez | gecede −4 | gevşek | Aşınma birikip K2'de hasar notunu 0'a indiriyordu |

Alt sınır testlerle korunur: hiç dokunulmamış saha iki kademede de F; K1'de yalnız beşte biri biçilmiş saha C'yi bulmaz (InspectionCalibrationTests).

## Modelin sınırları

- İyi oyuncunun ilk maçtaki en kötü sonucu 76, B eşiği 75: pay ince. Editör turunda ilk maçta B zorlanırsa ilk bakılacak değer K1 alan eğrisidir (ilk iki gün zaten sakin).
- Oyunda makine değdiği her hücreyi keser, düzenek şeridi kendi genişliğiyle sayar: gerçek biçme biraz daha hızlıdır.
- Nemin hücreler arası yayılması düzenekte yok.
- **Tribün gölgesi sahaya düşmüyor:** tribünler +Z tarafında, güneş ise bütün gün güneyde kalıyor. Gölge farkını ağaçlar yaratıyor.

---

# M.8.5 — geçmiş kayıt

Kaynak: `Tests/EditMode/SeasonBalanceSimulation.cs` (düzenek) + `SeasonBalanceTests.BalanceReport_FullSearch` ([Explicit], ~30 dk; yalnız kalibrasyon için elle koşulur, normal test setinde yok). Düzenek gerçek asset'leri ve gerçek saf çekirdekleri kullanır (MowSweep, LinerTool, RepairTool, MatchDamageGenerator, NightPipeline, PitchInspection); yalnız oyuncu modeldir. Tablolar test çıktısından olduğu gibi aktarılır.

> **Elite (2026-12-21, Poyraz):** Elite alet seti iptal edildi; tablolardaki Elite satırları yalnız bellek içi bir varsayımdır ve **uygulanmadı** (sezon sonrası içerik adayı, `Docs/IDEAS.md`).
>
> **Tasarım notu:** Taban aletlerle sahanın tamamına yetişmek kasıtlı olarak imkânsız; ilerleme hissi yükseltmelerden gelir (Poyraz, editör turu 2026-12-21). "Her işi tam yapma" oranı (K1 taban 2,73) bu yüzden > 1 tutuluyor. **M.10d'de değişti:** tam K2 setiyle iş yetişir.

## Model varsayımları

- Gün 480 s; oyuncu günün **kullanım oranı** kadarını çalışarak geçirir (kalanı bakınma, menü, boşta).
- İş anı yürüme 3,5 m/s × aletin `moveSpeedMultiplier`'ı (biçerken/boyarken koşu kilitli); geçişler koşu 6 m/s.
- Biçme: sahanın boyu boyunca şeritler, şerit sonunda 1 s dönüş, sepet dolunca `basketEmptySeconds` (2 s). Öncelik: en uzun şerit.
- Çizgi: ideal çizgi üstünden (rehberli usta oyuncu), en yakın uç sırasıyla; yalnız maç günü ve tazelik/kapsama tam değilse.
- Hortum: en yüksek basınç; hareketli disk alan hızı = π r² · debi · nem/L / doz. Yalnız maç günü, ligin nem alt sınırı + 3'e kadar.
- Onarım: gerçek RepairTool (dt 1/30); ilk nokta en kötü, sonra en yakın sayılan hasar; erişim dışı yürüme koşuyla.
- Buharlaşma gün sonunda toplu (günlük 18); nem difüzyonu atlanır (toplamı korur).
- Politika araması: sulama payı {0, %25, %50} × aşınmayı da çatallama {hayır, evet} × (K2) uyarlamalı kesim {hayır, evet}; en yüksek denge puanı seçilir.

## Tur 1 — başlangıç değerleri (2026-12-21)

Veri: gün 480 s; büyüme 4,4 mm/gün taban (regrowth ×1,3); biçme ×1,5 / Pro ×1,9 / Elite ×2,3 (bellek içi); kırpıntı 0,018 L/m²/mm; K1 pencere 25–35, diz 0,5→0,85, tam 0,7; K2 pencere 22–28, diz 0,45→0,85, tam 0,7; takvim ilk maç +1, aralık 3; K1 terfi 2 maç. Hasar profili ve çatal M.6 değerlerinde.

#### Sezon akışı (kullanım %75, en iyi politika: kullanım %75 · sulama payı %0 · uyarlamalı kesim)

| Gün | Kademe | Alet | Onarım s | Çizgi s | Sulama s | Biçme s | Sepet | Bant pay | Pencere pay | Nem pay | Boy | Çizgi | Nem | Hasar | Toplam | Not | Gelir | Bakiye | Alınan |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | K1 | Taban | 0 | 0 | 0 | 336 | 8 | – | – | – | – | – | – | – | – | – | – | 0 |  |
| 2 ⚽ | K1 | Taban | 0 | 254 | 0 | 84 | 2 | 0,62 | 0,15 | 0,66 | 66,2 | 100,0 | 96,7 | 100,0 | **87,7** | **B** | 1000 | 1000 |  |
| 3 | K1 | Taban | 318 | 0 | 0 | 21 | 1 | – | – | – | – | – | – | – | – | – | – | 1000 |  |
| 4 | K1 | Taban | 21 | 0 | 0 | 315 | 9 | – | – | – | – | – | – | – | – | – | – | 1000 |  |
| 5 ⚽ ⬆ | K1 | Taban | 27 | 0 | 0 | 315 | 9 | 0,48 | 0,37 | 0,33 | 74,4 | 100,0 | 56,7 | 100,0 | **84,5** | **B** | 1000 | 2000 |  |
| 6 | K2 | Taban | 360 | 0 | 0 | 0 | 0 | – | – | – | – | – | – | – | – | – | – | 2000 |  |
| 7 ⚽ | K2 | Taban | 360 | 0 | 0 | 0 | 0 | 0,40 | 0,08 | 0,00 | 50,5 | 87,5 | 0,0 | 88,9 | **61,6** | **C** | 1250 | 3250 |  |
| 8 | K2 | Karışık | 360 | 0 | 0 | 0 | 0 | – | – | – | – | – | – | – | – | – | – | 750 | Biçme Pro |
| 9 | K2 | Karışık | 360 | 0 | 0 | 0 | 0 | – | – | – | – | – | – | – | – | – | – | 750 |  |
| 10 ⚽ | K2 | Karışık | 116 | 0 | 0 | 220 | 6 | 0,51 | 0,19 | 0,00 | 67,2 | 65,0 | 0,0 | 100,0 | **59,5** | **D** | 500 | 1250 |  |
| 11 | K2 | Karışık | 360 | 0 | 0 | 0 | 0 | – | – | – | – | – | – | – | – | – | – | 250 | Hortum Pro |
| 12 | K2 | Karışık | 360 | 0 | 0 | 0 | 0 | – | – | – | – | – | – | – | – | – | – | 250 |  |
| 13 ⚽ | K2 | Karışık | 184 | 0 | 0 | 155 | 5 | 0,48 | 0,21 | 0,00 | 68,0 | 42,5 | 0,0 | 100,0 | **50,8** | **D** | 500 | 750 |  |

Sezon: 13 gün, terfi 5. gün sonunda. İş süresiyle 81 dk (oyuncu işi bitince K'ya basar), her gün akşama kadar sürerse 108 dk.

#### Denge · K1 · Taban (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 0% su | 86,3 B | 78,3 B | 73,0 C | 67,2 C | 55,2 D | **65,1 C** | 0,13 | 0,43 | 0,33 | 732 |
| %70 | 0% su | 87,2 B | 82,2 B | 80,1 B | 74,2 C | 63,2 C | **72,5 C** | 0,21 | 0,56 | 0,33 | 770 |
| %80 | 25% su, aşınma | 88,0 A | 81,6 B | 78,6 B | 79,0 B | 81,7 B | **79,8 B** | 0,19 | 0,51 | 0,36 | 802 |
| %90 | 0% su | 89,3 A | 89,4 A | 90,4 A | 88,1 A | 87,3 B | **88,6 A** | 0,33 | 0,86 | 0,33 | 768 |
| %100 | 0% su | 90,2 A | 91,2 A | 92,0 A | 90,2 A | 90,4 A | **90,9 A** | 0,46 | 0,93 | 0,33 | 747 |

#### Denge · K2 · Taban (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 0% su | 56,6 D | 64,6 C | 53,5 D | 47,9 D | 34,8 F | **45,4 D** | 0,10 | 0,25 | 0,00 | 736 |
| %70 | 0% su | 58,5 D | 69,2 C | 59,7 D | 53,6 D | 39,8 F | **51,0 D** | 0,11 | 0,33 | 0,00 | 764 |
| %80 | 0% su, uyarlamalı | 60,4 C | 73,7 C | 68,4 C | 72,9 C | 61,0 C | **67,4 C** | 0,14 | 0,39 | 0,00 | 748 |
| %90 | 0% su, uyarlamalı | 62,8 C | 76,3 B | 72,1 C | 76,7 B | 70,6 C | **73,1 C** | 0,10 | 0,47 | 0,00 | 719 |
| %100 | 0% su, uyarlamalı | 64,7 C | 78,9 B | 75,8 B | 78,5 B | 74,3 C | **76,2 B** | 0,16 | 0,63 | 0,00 | 663 |

#### Denge · K2 · Pro (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 0% su | 62,3 C | 74,5 C | 68,9 C | 67,2 C | 53,5 D | **63,2 C** | 0,09 | 0,28 | 0,00 | 708 |
| %70 | 0% su | 65,6 C | 78,8 B | 74,0 C | 72,1 C | 69,1 C | **71,7 C** | 0,13 | 0,39 | 0,00 | 691 |
| %80 | 0% su, uyarlamalı | 69,5 C | 82,0 B | 76,7 B | 76,2 B | 76,8 B | **76,5 B** | 0,24 | 0,66 | 0,00 | 651 |
| %90 | 0% su, uyarlamalı | 72,8 C | 83,2 B | 79,1 B | 78,4 B | 79,2 B | **78,9 B** | 0,31 | 0,87 | 0,00 | 629 |
| %100 | 0% su, uyarlamalı | 76,1 B | 83,9 B | 83,3 B | 79,9 B | 81,4 B | **81,5 B** | 0,39 | 0,97 | 0,00 | 594 |

#### Denge · K2 · Elite (bellek içi, **uygulanmadı**) (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 0% su | 66,1 C | 78,0 B | 70,7 C | 73,2 C | 62,9 C | **68,9 C** | 0,08 | 0,32 | 0,00 | 691 |
| %70 | 0% su | 69,9 C | 81,9 B | 75,4 B | 77,5 B | 71,2 C | **74,7 C** | 0,09 | 0,52 | 0,00 | 655 |
| %80 | 0% su, uyarlamalı | 74,7 C | 83,3 B | 78,6 B | 80,3 B | 75,7 B | **78,2 B** | 0,18 | 0,81 | 0,00 | 623 |
| %90 | 25% su, uyarlamalı | 77,0 B | 85,5 B | 82,9 B | 82,8 B | 77,2 B | **80,9 B** | 0,20 | 0,89 | 0,03 | 619 |
| %100 | 50% su, uyarlamalı | 79,4 B | 88,1 A | 86,6 B | 84,9 B | 80,1 B | **83,8 B** | 0,25 | 0,90 | 0,09 | 613 |

### Tur 1 bulguları

- **Onarım bütçeyi yiyor:** maç başı 600–800 s onarım (M.6 hedefi ≤ 180 s çatal süresi; tek maç, 30 mm çim, yürüme hariç). Nedenler: (1) noktalar arası yürüme, (2) uzun çim çarpanı (×1,4'e kadar), (3) eşik altı aşınma hiç iyileşmiyor, maçlar üst üste bindikçe eşiği aşıyor, (4) K2'nin eşiği 30: aşınma tek başına (22 × 1,4) eşiği geçiyor.
- **K1:** A ancak %90 kullanımla (hedef %70–80). İlk maç %75'te B (87,7 — sınırda) ✓.
- **K2:** taban C–B ✓ (yalnız %80+), Pro ile A'ya ulaşılamıyor (✗), Elite de A değil (✗). Nem kalemi her yapılandırmada 0: sulama hiç seçilmiyor (doz 20+ birim, taban hortumda saha ~2.500 s).
- **Sezon akışı:** terfi 5. gün ✓, 13 gün; iş süresiyle 81 dk ✓, her gün akşama kadar 108 dk. K2'de gelir düşüyor (D), Pro alımları geç kalıyor.
- Metrikler bölümü bu turda basılamadı (Türkçe kültürde anahtar biçimlendirme hatası, düzeltildi); ayrı kısa koşuyla eklenecek.

## Probe — onarım, sulama ve büyüme kolları (bellek içi, 2026-12-21)

Tur 1'in onarım ve nem sorunlarına üç varyant; hedef noktalar, küçük politika araması (sulama {0, %30, %60} × aşınma). Asset'e yazılmadan önce bellek içinde denendi (`SeasonBalanceTests.BalanceProbe_Variants`).

| Varyant | Nokta | Politika | Maç 1 | Denge | Pencere pay | Bant pay | Nem pay | Onarım s/maç | Pencerede gece | Büyüme sulanan/kuru |
|---|---|---|---|---|---|---|---|---|---|---|
| V1 çatal 180/s r0,9 · aşınma 14 | K1 Taban %70 | 0% su, aşınma | 87,2 B | **91,3 A** | 0,49 | 0,98 | 0,33 | 243 | 6,8 | 0,00/1,65 |
| V1 çatal 180/s r0,9 · aşınma 14 | K1 Taban %80 | 30% su, aşınma | 88,1 A | **92,7 A** | 0,52 | 0,98 | 0,38 | 243 | 6,7 | 2,49/1,65 |
| V1 çatal 180/s r0,9 · aşınma 14 | K2 Taban %80 | 0% su | 60,4 C | **78,0 B** | 0,25 | 0,75 | 0,00 | 254 | 2,8 | 0,00/1,64 |
| V1 çatal 180/s r0,9 · aşınma 14 | K2 Pro %80 | 30% su | 68,4 C | **84,1 B** | 0,47 | 0,99 | 0,06 | 235 | 2,8 | 3,02/1,65 |
| V1 çatal 180/s r0,9 · aşınma 14 | K2 Elite %80 (uygulanmadı) | 60% su, aşınma | 72,1 C | **86,8 B** | 0,44 | 0,99 | 0,08 | 239 | 2,7 | 3,04/1,69 |
| V2 = V1 + hortum r2,0 | K1 Taban %70 | 30% su, aşınma | 87,3 B | **91,6 A** | 0,43 | 0,91 | 0,45 | 249 | 6,5 | 2,47/1,68 |
| V2 = V1 + hortum r2,0 | K1 Taban %80 | 30% su, aşınma | 88,3 A | **94,4 A** | 0,52 | 0,98 | 0,47 | 243 | 6,4 | 2,49/1,67 |
| V2 = V1 + hortum r2,0 | K2 Taban %80 | 30% su, aşınma | 61,3 C | **78,7 B** | 0,22 | 0,66 | 0,04 | 259 | 2,6 | 3,00/1,68 |
| V2 = V1 + hortum r2,0 | K2 Pro %80 | 60% su | 70,5 C | **88,2 A** | 0,37 | 0,97 | 0,31 | 234 | 2,6 | 3,04/1,73 |
| V2 = V1 + hortum r2,0 | K2 Elite %80 (uygulanmadı) | 60% su, aşınma | 77,0 B | **93,0 A** | 0,43 | 0,99 | 0,23 | 237 | 2,5 | 3,04/1,78 |
| V3 = V2 + büyüme 3,6 | K1 Taban %70 | 30% su, aşınma | 87,8 B | **93,1 A** | 0,51 | 0,90 | 0,45 | 248 | 7,7 | 2,03/1,37 |
| V3 = V2 + büyüme 3,6 | K1 Taban %80 | 30% su, aşınma | 88,8 A | **95,3 A+** | 0,62 | 0,97 | 0,47 | 242 | 7,6 | 2,05/1,37 |
| V3 = V2 + büyüme 3,6 | K2 Taban %80 | 60% su | 61,9 C | **80,4 B** | 0,22 | 0,65 | 0,08 | 260 | 3,1 | 2,47/1,40 |
| V3 = V2 + büyüme 3,6 | K2 Pro %80 | 60% su | 71,0 C | **89,1 A** | 0,42 | 0,99 | 0,31 | 235 | 3,2 | 2,50/1,41 |
| V3 = V2 + büyüme 3,6 | K2 Elite %80 (uygulanmadı) | 60% su | 77,6 B | **93,4 A** | 0,44 | 0,99 | 0,23 | 236 | 2,9 | 2,50/1,46 |

_Probe süresi 79 s._

**Seçim: V2.** Çatal 90 → 180 hasar/s, disk 0,7 → 0,9 m; maç aşınması üst sınırı 22 → 14; hortum disk yarıçapı 1,2 → 2,0 m (taban + Pro). V3 (büyüme 3,6) K1'i %80'de A+'ya taşıdı ve kuru büyümeyi 1,4 mm'ye indirdi (madde 3'ün "2–3 mm" alt sınırına yakın, pencerede 7,6 gece); büyüme 4,4'te kaldı.

## Tur 2 — V2 asset'lerde (2026-12-21)

Veri: Tur 1 + çatal 180 hasar/s, disk 0,9 m; maç aşınması 14; hortum disk 2,0 m (taban + Pro).

#### Sezon akışı (kullanım %75, en iyi politika: kullanım %75 · sulama payı %25 · uyarlamalı kesim)

| Gün | Kademe | Alet | Onarım s | Çizgi s | Sulama s | Biçme s | Sepet | Bant pay | Pencere pay | Nem pay | Boy | Çizgi | Nem | Hasar | Toplam | Not | Gelir | Bakiye | Alınan |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | K1 | Taban | 0 | 0 | 0 | 336 | 8 | – | – | – | – | – | – | – | – | – | – | 0 |  |
| 2 ⚽ | K1 | Taban | 0 | 254 | 27 | 63 | 1 | 0,61 | 0,14 | 0,68 | 65,6 | 100,0 | 98,6 | 100,0 | **87,7** | **B** | 1000 | 1000 |  |
| 3 | K1 | Taban | 188 | 0 | 0 | 147 | 5 | – | – | – | – | – | – | – | – | – | – | 1000 |  |
| 4 | K1 | Taban | 0 | 0 | 0 | 336 | 9 | – | – | – | – | – | – | – | – | – | – | 1000 |  |
| 5 ⚽ ⬆ | K1 | Taban | 0 | 0 | 90 | 252 | 8 | 0,50 | 0,39 | 0,44 | 77,5 | 100,0 | 74,7 | 100,0 | **88,3** | **A** | 1250 | 2250 |  |
| 6 | K2 | Taban | 237 | 0 | 0 | 105 | 3 | – | – | – | – | – | – | – | – | – | – | 2250 |  |
| 7 ⚽ | K2 | Taban | 24 | 254 | 21 | 42 | 1 | 0,45 | 0,11 | 0,02 | 59,3 | 100,0 | 4,1 | 100,0 | **71,4** | **C** | 1250 | 3500 |  |
| 8 | K2 | Karışık | 278 | 0 | 0 | 77 | 3 | – | – | – | – | – | – | – | – | – | – | 0 | Biçme Pro Hortum Pro |
| 9 | K2 | Karışık | 39 | 0 | 0 | 297 | 8 | – | – | – | – | – | – | – | – | – | – | 0 |  |
| 10 ⚽ | K2 | Karışık | 0 | 0 | 90 | 245 | 7 | 0,69 | 0,37 | 0,12 | 87,8 | 100,0 | 22,2 | 100,0 | **84,1** | **B** | 2500 | 2500 |  |
| 11 | K2 | Pro | 259 | 0 | 0 | 90 | 3 | – | – | – | – | – | – | – | – | – | – | 1000 | Çizgi Pro |
| 12 | K2 | Pro | 25 | 0 | 0 | 310 | 7 | – | – | – | – | – | – | – | – | – | – | 1000 |  |
| 13 ⚽ | K2 | Pro | 0 | 207 | 38 | 103 | 2 | 0,76 | 0,33 | 0,05 | 85,0 | 100,0 | 10,2 | 100,0 | **81,3** | **B** | 2500 | 3500 |  |

Sezon: 13 gün, terfi 5. gün sonunda. İş süresiyle 80 dk (oyuncu işi bitince K'ya basar), her gün akşama kadar sürerse 108 dk.

#### Denge · K1 · Taban (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 0% su, aşınma | 86,3 B | 81,1 B | 86,6 B | 88,3 A | 89,3 A | **88,1 A** | 0,41 | 0,83 | 0,33 | 249 |
| %70 | 25% su, aşınma | 87,2 B | 86,3 B | 91,4 A | 90,9 A | 92,3 A | **91,5 A** | 0,43 | 0,93 | 0,43 | 245 |
| %80 | 25% su, aşınma | 88,3 A | 89,8 A | 94,9 A | 92,9 A | 94,5 A | **94,1 A** | 0,52 | 0,98 | 0,45 | 243 |
| %90 | 50% su, aşınma | 88,9 A | 92,7 A | 97,0 A+ | 94,8 A | 97,0 A+ | **96,3 A+** | 0,53 | 0,98 | 0,59 | 236 |
| %100 | 50% su, aşınma | 89,6 A | 95,2 A+ | 98,1 A+ | 96,2 A+ | 98,4 A+ | **97,6 A+** | 0,64 | 0,98 | 0,62 | 232 |

#### Denge · K2 · Taban (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 0% su, aşınma, uyarlamalı | 56,6 D | 69,0 C | 70,5 C | 74,9 C | 71,6 C | **72,3 C** | 0,12 | 0,49 | 0,00 | 269 |
| %70 | 0% su, uyarlamalı | 58,5 D | 73,5 C | 74,4 C | 78,0 B | 74,4 C | **75,6 B** | 0,17 | 0,61 | 0,00 | 258 |
| %80 | 50% su, uyarlamalı | 61,7 C | 78,1 B | 76,9 B | 81,8 B | 77,1 B | **78,6 B** | 0,21 | 0,60 | 0,07 | 256 |
| %90 | 50% su, uyarlamalı | 64,0 C | 81,8 B | 79,5 B | 85,0 B | 80,7 B | **81,7 B** | 0,27 | 0,72 | 0,09 | 245 |
| %100 | 50% su, uyarlamalı | 66,2 C | 84,2 B | 82,5 B | 87,5 B | 82,8 B | **84,2 B** | 0,32 | 0,86 | 0,12 | 244 |

#### Denge · K2 · Pro (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 50% su, uyarlamalı | 62,7 C | 80,8 B | 83,0 B | 76,7 B | 81,9 B | **80,5 B** | 0,24 | 0,64 | 0,19 | 256 |
| %70 | 50% su, uyarlamalı | 66,2 C | 84,4 B | 86,7 B | 81,4 B | 86,3 B | **84,8 B** | 0,34 | 0,87 | 0,22 | 244 |
| %80 | 50% su, uyarlamalı | 70,1 C | 88,7 A | 89,2 A | 85,2 B | 88,9 A | **87,7 B** | 0,40 | 0,97 | 0,26 | 235 |
| %90 | 50% su, uyarlamalı | 74,1 C | 91,2 A | 91,6 A | 87,7 B | 91,4 A | **90,2 A** | 0,48 | 0,99 | 0,29 | 237 |
| %100 | 50% su, uyarlamalı | 77,6 B | 92,8 A | 93,3 A | 89,3 A | 92,6 A | **91,7 A** | 0,50 | 1,00 | 0,33 | 237 |

#### Denge · K2 · Elite (bellek içi, **uygulanmadı**) (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 50% su, uyarlamalı | 67,1 C | 85,1 B | 87,2 B | 86,7 B | 80,9 B | **84,9 B** | 0,26 | 0,81 | 0,10 | 242 |
| %70 | 50% su, uyarlamalı | 71,4 C | 89,7 A | 90,1 A | 91,7 A | 83,7 B | **88,5 A** | 0,32 | 0,97 | 0,15 | 235 |
| %80 | 50% su, uyarlamalı | 76,7 B | 93,0 A | 93,1 A | 94,0 A | 87,6 B | **91,6 A** | 0,42 | 0,99 | 0,19 | 234 |
| %90 | 50% su, uyarlamalı | 81,0 B | 94,9 A | 95,5 A+ | 95,7 A+ | 90,1 A | **93,7 A** | 0,50 | 1,00 | 0,24 | 227 |
| %100 | 50% su, uyarlamalı | 85,3 B | 96,8 A+ | 97,7 A+ | 97,5 A+ | 92,4 A | **95,9 A+** | 0,62 | 1,00 | 0,28 | 222 |

#### Metrikler

- Sepet: sezon boyu 65 dolum, biçme süresi 2405 s → ortalama **37 s** / dolum (hedef ~90).
- Gece büyümesi (K1 taban %80): sulanan **2,49 mm**, sulanmayan **1,67 mm** (sağlık 70, nem çarpanı dahil).
- Pencerede kalma: K1 25–35 **6,5 gece**, K2 22–28 **2,7 gece**.
- Çizgi: 716 m boya + 295 m geçiş.

| Kademe · Alet | Tam biçme s | Tam sulama s | Çizgi s | Onarım s/maç | Döngü işi s | Döngü bütçesi s | Oran |
|---|---|---|---|---|---|---|---|
| K1 · Taban | 2856 | 586 | 254 | 243 | 3939 | 1440 | **2,74** |
| K2 · Taban | 2856 | 1037 | 254 | 256 | 4403 | 1440 | **3,06** |
| K2 · Pro | 1756 | 778 | 207 | 235 | 2976 | 1440 | **2,07** |
| K2 · Elite (bellek içi, **uygulanmadı**) | 1469 | 583 | 177 | 234 | 2464 | 1440 | **1,71** |

_Düzenek süresi 190 s._

### Tur 2 bulguları

- ✓ K1 ilk maç %75'te B (87,7); A %80'de (88,3) — öncelik gerektiriyor.
- ✗ K1 denge A'sı %60'ta da geliyor (88,1, eşiğin 0,1 üstü); hedef A'nın %70–80 gerektirmesi.
- ✓ K2 taban %80'de B (78,6); ✗ K2 Pro %80'de 87,7 B (A %90'da); ✓ Elite %80'de A, %100'de A+.
- ✗ Sepet 37 s'de doluyor (hedef ~90): kırpıntı katsayısı ~0,0074'e inmeli.
- ✓ Büyüme sulanan 2,49 / kuru 1,67 mm; pencerede kalma K1 6,5, K2 2,7 gece (≈ 1 döngü). ✓ Her işi tam yapma oranı > 1 (Elite 1,71). ✓ Sezon iş süresiyle 80 dk; her gün akşama kadar sürerse 108 dk.

## Probe 2 — pay eğrisi ince ayarı (bellek içi, kırpıntı 0,0074)

| Varyant | Nokta | Politika | Maç 1 | Denge | Pencere pay | Bant pay | Nem pay | Onarım s/maç | Pencerede gece | Büyüme sulanan/kuru |
|---|---|---|---|---|---|---|---|---|---|---|
| P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85 | K1 Taban %60 | 0% su, aşınma | 85,4 B | **87,0 B** | 0,41 | 0,84 | 0,33 | 254 | 6,8 | 0,00/1,66 |
| P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85 | K1 Taban %70 | 30% su, aşınma | 86,5 B | **90,4 A** | 0,43 | 0,92 | 0,45 | 246 | 6,5 | 2,47/1,67 |
| P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85 | K1 Taban %80 | 30% su, aşınma | 87,9 B | **93,2 A** | 0,53 | 0,98 | 0,47 | 240 | 6,4 | 2,49/1,67 |
| P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85 | K2 Taban %80 | 60% su | 62,8 C | **78,8 B** | 0,21 | 0,59 | 0,08 | 255 | 2,7 | 3,00/1,71 |
| P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85 | K2 Pro %80 | 60% su | 72,2 C | **89,4 A** | 0,37 | 0,97 | 0,31 | 235 | 2,6 | 3,04/1,72 |
| P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85 | K2 Elite %80 (uygulanmadı) | 60% su | 78,6 B | **93,0 A** | 0,42 | 0,99 | 0,23 | 235 | 2,6 | 3,04/1,78 |
| P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85 | K2 Pro %100 | 60% su | 80,0 B | **93,1 A** | 0,47 | 1,00 | 0,39 | 237 | 2,7 | 3,05/1,75 |
| P1 K1 diz kredisi 0,80 · K2 diz 0,40/0,80, tam 0,85 | K2 Elite %100 (uygulanmadı) | 60% su | 88,8 A | **95,6 A+** | 0,59 | 1,00 | 0,34 | 222 | 2,6 | 3,05/1,82 |
| P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85 | K1 Taban %60 | 0% su, aşınma | 85,4 B | **87,0 B** | 0,41 | 0,84 | 0,33 | 254 | 6,8 | 0,00/1,66 |
| P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85 | K1 Taban %70 | 30% su, aşınma | 86,5 B | **90,4 A** | 0,43 | 0,92 | 0,45 | 246 | 6,5 | 2,47/1,67 |
| P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85 | K1 Taban %80 | 30% su, aşınma | 87,9 B | **93,2 A** | 0,53 | 0,98 | 0,47 | 240 | 6,4 | 2,49/1,67 |
| P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85 | K2 Taban %80 | 60% su | 63,8 C | **79,9 B** | 0,21 | 0,59 | 0,08 | 255 | 2,7 | 3,00/1,71 |
| P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85 | K2 Pro %80 | 60% su | 73,9 C | **90,8 A** | 0,37 | 0,97 | 0,31 | 235 | 2,6 | 3,04/1,72 |
| P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85 | K2 Elite %80 (uygulanmadı) | 60% su | 80,8 B | **93,8 A** | 0,42 | 0,99 | 0,23 | 235 | 2,6 | 3,04/1,78 |
| P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85 | K2 Pro %100 | 60% su | 82,4 B | **93,9 A** | 0,47 | 1,00 | 0,39 | 237 | 2,7 | 3,05/1,75 |
| P2 K1 0,80 · K2 diz 0,38/0,82, tam 0,85 | K2 Elite %100 (uygulanmadı) | 60% su | 90,9 A | **96,3 A+** | 0,59 | 1,00 | 0,34 | 222 | 2,6 | 3,05/1,82 |
| P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85 | K1 Taban %60 | 0% su, aşınma | 85,4 B | **87,0 B** | 0,41 | 0,84 | 0,33 | 254 | 6,8 | 0,00/1,66 |
| P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85 | K1 Taban %70 | 30% su, aşınma | 86,5 B | **90,4 A** | 0,43 | 0,92 | 0,45 | 246 | 6,5 | 2,47/1,67 |
| P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85 | K1 Taban %80 | 30% su, aşınma | 87,9 B | **93,2 A** | 0,53 | 0,98 | 0,47 | 240 | 6,4 | 2,49/1,67 |
| P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85 | K2 Taban %80 | 60% su | 63,6 C | **80,0 B** | 0,21 | 0,59 | 0,08 | 255 | 2,7 | 3,00/1,71 |
| P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85 | K2 Pro %80 | 60% su | 73,6 C | **90,6 A** | 0,37 | 0,97 | 0,31 | 235 | 2,6 | 3,04/1,72 |
| P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85 | K2 Elite %80 (uygulanmadı) | 60% su | 80,4 B | **94,3 A** | 0,42 | 0,99 | 0,23 | 235 | 2,6 | 3,04/1,78 |
| P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85 | K2 Pro %100 | 60% su | 81,9 B | **94,3 A** | 0,47 | 1,00 | 0,39 | 237 | 2,7 | 3,05/1,75 |
| P3 K1 0,80 · K2 diz 0,40/0,85, tam 0,85 | K2 Elite %100 (uygulanmadı) | 60% su | 91,3 A | **96,5 A+** | 0,59 | 1,00 | 0,34 | 222 | 2,6 | 3,05/1,82 |

_Probe süresi 114 s._

**Seçim: P1.** K1 diz kredisi 0,85 → 0,80 (A artık %60'ta değil %70'te); K2 diz payı 0,45 → 0,40, kredi 0,85 → 0,80, tam pay 0,70 → 0,85 (Poyraz örneği: A+ için K2 %85). P2/P3 Pro'yu %80'de daha rahat A yapıyor ama K2 tabanı B'nin üst sınırına yaklaştırıyor; P1 en temkinlisi.

## Tur 3 — son değerler (2026-12-21) ✅

Veri: Tur 2 + kırpıntı 0,0074; P1 pay eğrisi.

#### Sezon akışı (kullanım %75, en iyi politika: kullanım %75 · sulama payı %25 · uyarlamalı kesim)

| Gün | Kademe | Alet | Onarım s | Çizgi s | Sulama s | Biçme s | Sepet | Bant pay | Pencere pay | Nem pay | Boy | Çizgi | Nem | Hasar | Toplam | Not | Gelir | Bakiye | Alınan |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | K1 | Taban | 0 | 0 | 0 | 336 | 3 | – | – | – | – | – | – | – | – | – | – | 0 |  |
| 2 ⚽ | K1 | Taban | 0 | 254 | 27 | 63 | 1 | 0,61 | 0,14 | 0,68 | 63,7 | 100,0 | 98,1 | 100,0 | **87,0** | **B** | 1000 | 1000 |  |
| 3 | K1 | Taban | 188 | 0 | 0 | 168 | 2 | – | – | – | – | – | – | – | – | – | – | 1000 |  |
| 4 | K1 | Taban | 0 | 0 | 0 | 336 | 4 | – | – | – | – | – | – | – | – | – | – | 1000 |  |
| 5 ⚽ ⬆ | K1 | Taban | 0 | 0 | 90 | 252 | 3 | 0,51 | 0,40 | 0,44 | 73,8 | 100,0 | 70,3 | 100,0 | **86,4** | **B** | 1000 | 2000 |  |
| 6 | K2 | Taban | 230 | 0 | 0 | 126 | 1 | – | – | – | – | – | – | – | – | – | – | 2000 |  |
| 7 ⚽ | K2 | Taban | 28 | 254 | 20 | 42 | 1 | 0,47 | 0,12 | 0,02 | 59,2 | 100,0 | 4,1 | 100,0 | **71,3** | **C** | 1250 | 3250 |  |
| 8 | K2 | Karışık | 278 | 0 | 0 | 77 | 1 | – | – | – | – | – | – | – | – | – | – | 750 | Biçme Pro |
| 9 | K2 | Karışık | 39 | 0 | 0 | 310 | 3 | – | – | – | – | – | – | – | – | – | – | 750 |  |
| 10 ⚽ | K2 | Karışık | 0 | 0 | 90 | 258 | 3 | 0,71 | 0,38 | 0,09 | 87,1 | 100,0 | 17,7 | 100,0 | **83,1** | **B** | 2500 | 3250 |  |
| 11 | K2 | Pro | 267 | 0 | 0 | 90 | 2 | – | – | – | – | – | – | – | – | – | – | 750 | Hortum Pro Çizgi Pro |
| 12 | K2 | Pro | 36 | 0 | 0 | 310 | 2 | – | – | – | – | – | – | – | – | – | – | 750 |  |
| 13 ⚽ | K2 | Pro | 0 | 207 | 38 | 103 | 1 | 0,78 | 0,33 | 0,05 | 85,0 | 100,0 | 10,8 | 100,0 | **81,4** | **B** | 2500 | 3250 |  |

Sezon: 13 gün, terfi 5. gün sonunda. İş süresiyle 81 dk (oyuncu işi bitince K'ya basar), her gün akşama kadar sürerse 108 dk.

#### Denge · K1 · Taban (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 0% su, aşınma | 85,4 B | 80,0 B | 85,3 B | 87,4 B | 88,2 A | **87,0 B** | 0,41 | 0,84 | 0,33 | 254 |
| %70 | 25% su, aşınma | 86,4 B | 84,1 B | 89,7 A | 89,7 A | 91,2 A | **90,2 A** | 0,44 | 0,94 | 0,43 | 245 |
| %80 | 25% su, aşınma | 87,8 B | 88,0 B | 93,7 A | 91,8 A | 93,3 A | **92,9 A** | 0,53 | 0,98 | 0,45 | 236 |
| %90 | 50% su, aşınma | 88,5 A | 91,7 A | 96,4 A+ | 93,8 A | 96,4 A+ | **95,5 A+** | 0,57 | 0,98 | 0,59 | 237 |
| %100 | 50% su, aşınma | 89,2 A | 94,3 A | 97,9 A+ | 95,6 A+ | 98,1 A+ | **97,2 A+** | 0,65 | 0,98 | 0,62 | 236 |

#### Denge · K2 · Taban (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 25% su, aşınma, uyarlamalı | 57,3 D | 70,7 C | 70,9 C | 75,4 B | 71,0 C | **72,4 C** | 0,12 | 0,45 | 0,01 | 270 |
| %70 | 50% su, uyarlamalı | 59,5 D | 75,2 B | 73,2 C | 78,7 B | 73,5 C | **75,1 B** | 0,16 | 0,50 | 0,04 | 268 |
| %80 | 50% su, uyarlamalı | 62,9 C | 79,7 B | 77,0 B | 81,8 B | 76,8 B | **78,5 B** | 0,21 | 0,62 | 0,07 | 252 |
| %90 | 50% su, uyarlamalı | 65,3 C | 82,5 B | 79,5 B | 85,3 B | 80,7 B | **81,9 B** | 0,28 | 0,75 | 0,09 | 243 |
| %100 | 50% su, uyarlamalı | 67,7 C | 84,9 B | 81,9 B | 88,2 A | 83,6 B | **84,6 B** | 0,32 | 0,86 | 0,12 | 245 |

#### Denge · K2 · Pro (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 25% su, uyarlamalı | 63,5 C | 79,8 B | 82,2 B | 77,6 B | 81,9 B | **80,6 B** | 0,31 | 0,80 | 0,10 | 245 |
| %70 | 50% su, uyarlamalı | 68,2 C | 84,8 B | 87,3 B | 82,1 B | 86,9 B | **85,4 B** | 0,33 | 0,87 | 0,22 | 246 |
| %80 | 50% su, uyarlamalı | 71,8 C | 88,5 A | 90,3 A | 86,0 B | 90,0 A | **88,8 A** | 0,41 | 0,97 | 0,26 | 234 |
| %90 | 50% su, uyarlamalı | 75,5 B | 90,9 A | 91,8 A | 87,5 B | 91,5 A | **90,3 A** | 0,49 | 0,99 | 0,29 | 236 |
| %100 | 50% su, uyarlamalı | 79,7 B | 92,9 A | 93,3 A | 88,9 A | 92,9 A | **91,7 A** | 0,55 | 1,00 | 0,33 | 228 |

#### Denge · K2 · Elite (bellek içi, **uygulanmadı**) (maçlar 2/5/8/11/14; denge = maç 3–5 ortalaması)

| Kullanım | Politika | Maç 1 | Maç 2 | Maç 3 | Maç 4 | Maç 5 | Denge | Pencere pay (maç 5) | Bant pay | Nem pay | Onarım s/maç |
|---|---|---|---|---|---|---|---|---|---|---|---|
| %60 | 50% su, uyarlamalı | 68,6 C | 85,5 B | 87,4 B | 88,4 A | 81,7 B | **85,9 B** | 0,27 | 0,86 | 0,10 | 237 |
| %70 | 50% su, uyarlamalı | 73,7 C | 90,1 A | 91,6 A | 92,1 A | 85,6 B | **89,8 A** | 0,36 | 0,97 | 0,15 | 232 |
| %80 | 50% su, aşınma, uyarlamalı | 78,2 B | 92,8 A | 93,4 A | 93,9 A | 88,2 A | **91,8 A** | 0,42 | 0,99 | 0,19 | 239 |
| %90 | 50% su, uyarlamalı | 83,3 B | 95,0 A+ | 95,4 A+ | 95,4 A+ | 90,0 A | **93,6 A** | 0,50 | 1,00 | 0,24 | 233 |
| %100 | 50% su, uyarlamalı | 87,5 B | 96,0 A+ | 96,4 A+ | 96,3 A+ | 92,2 A | **95,0 A** | 0,63 | 1,00 | 0,28 | 223 |

#### Metrikler

- Sepet: sezon boyu 27 dolum, biçme süresi 2472 s → ortalama **92 s** / dolum (hedef ~90).
- Gece büyümesi (K1 taban %80): sulanan **2,49 mm**, sulanmayan **1,67 mm** (sağlık 70, nem çarpanı dahil).
- Pencerede kalma: K1 25–35 **6,5 gece**, K2 22–28 **2,7 gece**.
- Çizgi: 716 m boya + 295 m geçiş.

| Kademe · Alet | Tam biçme s | Tam sulama s | Çizgi s | Onarım s/maç | Döngü işi s | Döngü bütçesi s | Oran |
|---|---|---|---|---|---|---|---|
| K1 · Taban | 2856 | 586 | 254 | 236 | 3933 | 1440 | **2,73** |
| K2 · Taban | 2856 | 1037 | 254 | 252 | 4399 | 1440 | **3,05** |
| K2 · Pro | 1756 | 778 | 207 | 234 | 2975 | 1440 | **2,07** |
| K2 · Elite (bellek içi, **uygulanmadı**) | 1469 | 583 | 177 | 239 | 2468 | 1440 | **1,71** |

_Düzenek süresi 199 s._

### Hedef kontrolü (Tur 3)

| Hedef | Sonuç | |
|---|---|---|
| K1 1. maç (2. gün), taban aletler, verimli oyun ≥ B; A öncelik ister | %75 → 87,0 B; A ancak %90'da (88,5) | ✓ |
| K1 sonraki maçlar A, günün ~%70–80'i | %60 → 87,0 B, %70 → 90,2 A, %80 → 92,9 A | ✓ |
| K2 taban C–B | %60 → C, %80 → 78,5 B | ✓ |
| K2 Pro ile A | %80 → 88,8 A (eşiğin 0,8 üstü — dar pay) | ✓ |
| Elite A+'yı kolaylaştırır (**uygulanmadı** — Elite iptal, sezon sonrası içerik, IDEAS) | Elite %80 → 91,8 A (Pro 88,8). Elite %90'da tek tek maçlar A+ (95,0–95,4), denge ortalaması 93,6–95,0 A, A+ eşiğinin hemen altında; Pro hiçbir maçta A+ almıyor (en iyi 93,3) | ✓ (dar) |
| Sahada her iş hiçbir zaman sığmaz | döngü işi / bütçe: 2,73 · 3,05 · 2,07 · 1,71 (Elite) | ✓ |
| Sezon ~60–90 dk | iş süresiyle 81 dk (13 gün); her gün akşama kadar 108 dk | ✓ / ⚠ |
| Sepet ~90 s | 92 s | ✓ |
| Sulanan çim ~2–3 mm/gece | 2,49 mm (kuru 1,67) | ✓ |
| Biçilen hücre K1 penceresinde ~2 döngü, K2 ~1 döngü | 6,5 gece · 2,7 gece | ✓ |
| Determinizm | `Simulation_IsDeterministic` (aynı seed → aynı gün kayıtları) yeşil; Tur 3 varsayılan set özetleri Probe 2 P1 satırlarıyla birebir | ✓ |

⚠ **Sezon süresi:** 13 gün × 8 dk = 104 dk oyun zamanı. 60–90 dk ancak oyuncu işi bitince günü K ile bitirirse tutuyor (kullanım %75 → 81 dk). Günler hep akşama kadar oynanırsa 108 dk. Kısaltma seçenekleri (karar Poyraz'ın): K2 sezonu 2 maç, ya da gün 7 dk.

## Eski → yeni değerler ve gerekçeleri

| Asset · alan | Eski | Yeni | Gerekçe |
|---|---|---|---|
| TimeSystem `_dayLengthRealSeconds` | 180 s | 480 s | Madde 1: 1×'te ~8 dk gün |
| PitchController buharlaşma | 0,1/s | 18/gün (0,0375/s @480) | Günlük toplam aynı kalsın (madde 1) |
| GrassGrowth `baseGrowthMmPerDay` | 1,4 | 4,4 | Sulanan 2,49 mm, kuru 1,67 mm/gece → K1 penceresinde 6,5 gece (madde 3 + karar 6 birlikte tuttu; 2,6 ile kuru büyüme ~1 mm, pencerede 10,5 gece çıkıyordu) |
| GrassGrowth `regrowthGrowthMultiplier` | 4 | 1,3 | Onarılan yamanın mutlak hızı M.6'daki gibi kalsın (1,4 × 4 ≈ 4,4 × 1,3) |
| Tool_PushMower `moveSpeedMultiplier` | 1,0 | 1,5 | Karar 5 |
| Tool_PushMower_Pro `moveSpeedMultiplier` | 1,25 | 1,9 | Karar 5 |
| Biçme `clippingsLPerM2PerMm` (taban + Pro) | 0,35 | 0,0074 | Sezon ortalaması 92 s / dolum (madde 2); kapasiteler 50/80 L aynı |
| Tool_DivotFork `repairRatePerSec` | 90 | 180 | Maç başı onarım 600–800 s → ~240 s (yürüme dahil); 8 dk'lık günde onarım döngünün ~%20'si |
| Tool_DivotFork `repairRadiusM` | 0,7 | 0,9 | Aynı gerekçe: nokta sayısı ve yürüme azalır |
| MatchDamage `wearMax` | 22 | 14 | Eşik altı aşınma iyileşmiyor; 22 × uzun çim ×1,4 K2 eşiğini (30) tek maçta geçiyordu |
| Tool_PushHose / _Pro `coneRadiusM` | 1,2 | 2,0 | K2 nem kalemi hiç ulaşılabilir değildi (sulama hiç seçilmiyordu); debi değil yarıçap: hücre başı doz hızı (birikinti hissi) değişmez |
| SeasonCalendar `firstMatchOffsetDays` | 2 | 1 | Madde 4 |
| Contract_Tier1 `promotionMatchesRequired` | 3 | 2 | Karar 8 |
| League_Tier1 pencere · eğri | σ tekdüzelik | 25–35 · diz 0,50/0,80 · tam 0,70 | Kararlar 1, 2, 7; kredi 0,85 → 0,80 (Probe 2: A %60'ta da geliyordu) |
| League_Tier2 pencere · eğri | σ tekdüzelik | 22–28 · diz 0,40/0,80 · tam 0,85 | Kararlar 1, 2, 7; tam pay Poyraz örneği (%85); diz 0,40: Pro %80'de A |

Düzenekteki oyuncu, 8 dakikalık günün kullanılan kısmını şöyle harcıyor: maç ertesi onarım (aşınma dahil) → maç günü çizgi (tazelik bitince) → maç günü sulama (%25–50) → kalan süre biçme.
