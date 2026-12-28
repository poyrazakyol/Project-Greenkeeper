# ASSET LIST — Project: Greenkeeper

> Üretim takip listesi. Stil ve teknik kurallar: `ART_DIRECTION.md`.
> Durum: Bekliyor → Üretimde → Temizlik → Oyunda ✅
> Kapsam: bitirme teslimi (4 Ocak 2027). Toplam hedef 10–12 ana model.

---

## Öncelik 1 — Aletler (Hafta 2: 16–22 Kasım)

Oyuncunun sürekli birinci şahıs gördüğü nesneler; görsel kalitenin en çok hissedildiği yer.

| # | Nesne | Yol | Bütçe | Not | Durum |
|---|---|---|---|---|---|
| 1 | İtme çim biçme makinesi | Tripo | 3–8k | Mevcut kutu+silindir yer tutucunun yerine. Arka toplama sepeti görünür olmalı (sepet mekaniği). Sepet kapağı prefab'da (BagLid, M_Tire). Model ofseti 0,45, FOV 60 ile tutamak ~20° aşağı bakışta görünür. | Oyunda ✅ |
| 2 | Çizgi arabası (line marker) | Tripo | 3–8k | Tek tekerli veya iki tekerli boya arabası, üstte boya tankı. | Oyunda ✅ |
| 3 | Hortum + tabanca ucu | Tripo | 2–5k | Birinci şahısta yalnız tabanca ucu görünür; hortum gövdesi kısa bir parça. | Bekliyor |
| 4 | Hortum makarası | Tripo | 2–4k | Saha kenarında sabit sahne nesnesi. | Bekliyor |
| 15 | Silindirli stadyum makinesi (`SM_Mower_Stadium`) | Tripo | 3–8k | En üst biçme makinesi, 1,2 m şerit, önde silindir, büyük sepet. M.10d'de kodla kurulan yer tutucu, model M.10e. Orta kademe için yeni model yok: başlangıç makinesi mevcut modelin yıpranmış, orta kademe aynı modelin temiz ve geniş hâli. | Bekliyor |
| 16 | Fıskiye (`SM_Sprinkler`) | Tripo veya kod | 300–1,5k | Taşınabilir, yere konur; başlık dönebilir (ayrı parça, rig yok). M.10d'de yer tutucu. | Bekliyor |

## Öncelik 2 — Saha nesneleri (Hafta 2–3)

Basit geometri; kodla veya Blender Python ile üretilir.

| # | Nesne | Yol | Bütçe | Not | Durum |
|---|---|---|---|---|---|
| 5 | Kale (direkler + ağ) | Kod / Blender Python | 1–3k | FIFA: 7,32 × 2,44 m, direk çapı ≤ 12 cm. Ağ yarı saydam doku. | Bekliyor |
| 6 | Korner bayrağı | Kod / Blender Python | 300–800 | Direk ≥ 1,5 m, bayrak hafif sallanabilir (shader). | Bekliyor |
| 7 | Divot çatalı / onarım aleti | Tripo | 500–1,5k | M.6 onarım bloğu için. | Bekliyor |

## Öncelik 3 — Stadyum çevresi (Hafta 4–5)

Kademe 1–2 stadyumu: küçük, sade, sahayı çerçeveleyen bir çevre. Tekrarlanan modüllerle kurulur.

| # | Nesne | Yol | Bütçe | Not | Durum |
|---|---|---|---|---|---|
| 8 | Tribün modülü (`SM_Stand_Small`) | Kod / Blender Python | ≤ 2k | Birkaç sıra koltuk + beton basamak; uç uca dizilir. Yer tutucu sahnede (yalnız K2 seti). | Bekliyor |
| 9 | Reklam panosu | Kod / Blender Python | ≤ 500 | Düz kutu; jenerik, sahte içerikli doku. | Bekliyor |
| 10 | Çevre çiti / bariyer | Kod / Blender Python | ≤ 500 | Tekrarlanan modül. | Bekliyor |
| 11 | Saha görevlisi kulübesi (`SM_ToolShed`) | Tripo veya kod | 2–5k | "Günü Bitir" etkileşiminin diegetik yeri (IDEAS: yatak/ofis). Yer tutucu sahnede. | Bekliyor |
| 12 | Işık direği | Kod / Blender Python | 1–2k | Siluet ve ufuk çizgisi için; işlevsel ışık şart değil. | Bekliyor |
| 13 | Yedek kulübesi (`SM_Dugout`) | Tripo veya kod | ≤ 2k | Orta çizginin iki yanında birer tane. Yer tutucu sahnede. | Bekliyor |
| 14 | Ağaç (`SM_Tree_A`) | Tripo veya kod | ≤ 1,5k | Çitin arkasında, farklı boy ve dönüşle tekrarlanır. Yer tutucu sahnede. | Bekliyor |

## Ses (Hafta 5)

| # | Ses | Kaynak | Not | Durum |
|---|---|---|---|---|
| S1 | Biçme makinesi motor döngüsü | CC0 | Prosedürel motorun yerine | Bekliyor |
| S2 | Çim kesim hışırtısı | CC0 | Prosedürel hışırtının yerine | Bekliyor |
| S3 | Hortum spreyi | CC0 | IDEAS: hortum sesi (M.9) | Bekliyor |
| S4 | Çizgi arabası tekerlek / boya | CC0 | | Bekliyor |
| S5 | Stadyum ambiyansı | CC0 | Kuş, uzak şehir; maç günü kalabalık uğultusu | Bekliyor |
| S6 | Yakıt dolumu (`SFX_Refuel`) | CC0 | Yuva M.10d'de; dosya yoksa sessiz | Bekliyor |
| S7 | Fıskiye döngüsü (`SFX_Sprinkler_Loop`) | CC0 | Yuva M.10d'de; dosya yoksa sessiz | Bekliyor |
| S8 | Yağmur döngüsü (`AMB_Rain_Loop`) | CC0 | Yuva M.10d'de; dosya yoksa sessiz | Bekliyor |

## Kapsam dışı (geri ekleme listesi)

- Denetçi karakteri (karakter modeli + animasyon gerektirir)
- Binilen biçme makinesi (Faz 2)
- Kademe 3+ stadyumlar
- Gömülü otomatik sprinkler sistemi (taşınabilir fıskiye M.10d'de kapsama girdi)

## Üretim kayıtları

Her model için kısa not: kullanılan prompt, kaç varyant denendi, Blender'da ne düzeltildi. Rapor yazarken işe yarar.

| Tarih | Nesne | Not |
|---|---|---|
| 2026-11-15 | İtme çim biçme makinesi | Tripo Akıllı Ağ P2.0, 4 varyant; AI doku 2. denemede; tekerlekler Blender script'iyle silindire çevrildi. 6.100 üçgen, 2048² albedo, 2 materyal (M_PushMower, M_Tire). Tripo dokusu JPEG, .jpg olarak tutuldu. |
| 2026-12-14 | İtme çim biçme makinesi — Pro varyantı | Yeni model yok: PF_PushMower'ın prefab varyantı (PF_PushMowerPro), aynı mesh, Model X ölçeği 1,2 (gövde ≈ 0,65 m kesim genişliği). Gövde rengi kırmızı (Poyraz isteği, ART §3 için tek asset istisnası): sahne kurucusu taban albedodan yalnız yeşil-doygun pikselleri (ton 0,20–0,55, doygunluk ≥ 0,25) kırmızıya çevirip T_PushMowerPro_Albedo.png (2048², PNG) üretir; turuncu vurgular, gri metal, antrasit lastik korunur. M_PushMowerPro = M_PushMower kopyası + yeni albedo. Tint denenmedi (URP _BaseColor dokuyla çarpılır, koyu yeşil × kırmızı kahverengiye döner). |
| 2026-12-15 | Çizgi arabası | GPT görseli → Tripo image-to-3D, 4 varyant, Blender yok, Tripo dokusu JPEG. Dört tekerlekli, ön yüz zaten +Z, pivot zaten alt-merkez. Ölçek Blender yerine import Scale Factor 1,47 ile (tutamak 1,00 m; model 0,64 × 1,00 × 1,47 m). 7.721 üçgen, 2048² albedo, 1 materyal (M_LineMarker; lastikler dokuda). PF_LineMarker kökü = boyama noktası, arka tekerleklerin hemen önünde; liner `forwardOffsetM` 0,6 → 1,3 m (boya arabanın altından çıkıyor). Liner Pro aynı modeli kullanır. |
