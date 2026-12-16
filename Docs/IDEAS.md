# IDEAS — Park Alanı

> Kapsam dışı fikirlerin park alanı. Buraya yazmak = uygulamak DEĞİLDİR.
> Kural: tek satır, tarih, kaynak (ben / Claude Code). Değerlendirme yalnızca faz geçişlerinde yapılır.

| Tarih | Kaynak | Fikir |
|---|---|---|
| 2026-06-11 | Claude Code | Pattern stamp'inde alpha blend yerine "son yazan kazanır" varyantı — kesişen zıt stroke'larda yönlerin ortalanıp desenin silikleşmesini önler (F0.6 Faz 0 kabulü) |
| 2026-06-12 | Claude Code | "Günü Bitir" için diegetik yatak/ofis etkileşim noktası (TDD §8'in tarif ettiği; M.1'de K tuşu) — M.9 cilasında değerlendirilir |
| 2026-06-12 | Poyraz | Gün içi atmosfer/ışık geçişi (sabah-öğle-akşam görsel fark) — M.9 cila kapsamında değerlendirilebilir |
| 2026-06-12 | Poyraz | **Çizgi rehberlik sistemi (ghost line overlay):** ideal çizgi geometrisi (LineGeometry) zeminde yarı saydam/hayalet overlay olarak gösterilmeli; şu an oyuncu nereye çizgi çekeceğini bilemiyor. M.2'de skorlama matematiği önceliklendi, rehberlik eksik kaldı. **M.4 denetçi bloğundan ÖNCE ele alınmalı.** GDD §4.2 ekipman ilerlemesiyle ilişkilendirilebilir (amatör kademede zayıf/yok, üst kademede güçlü rehberlik). |
| 2026-06-12 | Poyraz | **Onboarding / temel kullanım anlatımı:** oyuncu hiçbir tuş veya hedef bilgisi almıyor (WASD harici Q/E/K/T/scroll, sahanın amacı). M.9 cila kapsamına girebilir ama açıkça planlanmadı, gözden kaçmamalı. |
| 2026-06-12 | Poyraz | **Sözleşme kabul + ilk maç akışı:** GDD §4.4 sözleşme yapısını tanımlıyor ama oyuncunun bir sözleşmeyi nasıl kabul ettiği, maç gününün nasıl tetiklendiği belirsiz. M.4-M.5 arası doğal yeri olabilir, denetçi sistemiyle birlikte planlanmalı. |
| 2026-06-12 | Poyraz | **Kayıt/yükleme kullanıcı akışı:** TDD §9 teknik formatı tanımlıyor ama slot seçimi, otomatik/manuel kayıt, ana menüye dönüş gibi kullanıcı tarafı GDD'de yok. M.8'le birlikte ele alınmalı. |
| 2026-10-13 | Claude Code | Hortum sesi (sprey hışırtısı, debiye bağlı) — M.3 planında bilinçli ertelendi; `HoseTool.SmoothedSprayRate01` sinyali hazır, M.9 his cilasında değerlendirilir |
| 2026-11-15 | Poyraz | Ayarlar menüsünde MSAA seçeneği (kapalı/2x/4x) — M.9 |
| 2026-11-15 | Poyraz | Ayarlar menüsünde FOV kaydırıcısı (M.9), varsayılan 60 — **M.8b'ye alındı (2026-12-16)** |
| 2026-11-16 | Poyraz | **Stroke kaydının ömrü:** `LinerTool.Strokes` hiç temizlenmiyor; her gün büyüyor (skor maliyeti ve bellek), ve M.8 kaydında kaybolursa yüklemeden sonra çizgi kalemi 0'a düşer (boya PaintCoverage'da durur ama stroke yok). Gün/boya solmasına bağlı budama + TDD §9 Douglas-Peucker kaydı M.8'de ele alınmalı — **M.8: stroke'lar kayıpsız kaydediliyor (DP yok, skor determinizmi); budama M.9 (Poyraz kararı, 2026-12-16)** |
| 2026-12-14 | Poyraz | Sabah özeti oyuncu hareket etmeye başlayınca kendiliğinden kapansın (M.9) |
| 2026-06-12 | Poyraz | **Maç günü risk uyarısı:** saha kötü giderse maç ertelenip itibar kaybı oluyor (GDD), ama oyuncu bu riski önceden nasıl görecek? Bir uyarı/gösterge sistemi gerekebilir. M.4-M.5 denetçi/maç bloklarıyla birlikte değerlendirilmeli. |
| 2026-12-14 | Claude Code | Maç günü gerçek zamanlı geri sayım + hızlandırma kilidi (TDD §8) — M.5'ten ertelendi (Poyraz kararı); M.9 veya Faz 2 adayı |
| 2026-12-14 | Claude Code | Maç skip/izleme sahnesi (statik tribün + ambiyans, TDD §7/§12) — M.5'ten ertelendi (Poyraz kararı); M.9 veya Faz 2/3 adayı |
| 2026-12-14 | Poyraz | **M.9 cila — divot kenarları:** maç hasarı lekeleri 0,5 m hücre çözünürlüğü + bilinear örnekleme yüzünden yumuşak kenarlı kare/elmas görünüyor, yakında bulanık. Aday çözüm: çim/zemin shader'ında A kanalına dünya-uzayı gürültü + daha keskin eşik (M.5a görsel kontrolü) |
| 2026-12-14 | Poyraz | **M.9 cila — genel maç aşınması görünmüyor:** aşınma katmanı (≤ ~22) birinci şahısta okunmuyor, yalnız F1'de; kale ağzı yoğunlaşması yalnız divot sıklığından anlaşılıyor. Aday çözüm: zemin ve yaprak tonunda düşük eşikli koyulaşma/solma (M.5a görsel kontrolü) |
| 2026-12-15 | Poyraz | Liner boyama noktası 0,6 → 1,3 m: 1,3 m oyun testinde doğrulandı (2026-12-15), eğri çizimi zorlaşmadı. (art/line-marker) |
| 2026-12-15 | Claude Code | Düşük sağlık → sonraki maçta daha hızlı hasar (GDD §3.2.1 ihmal zinciri) — M.6'da uygulanmadı; erozyon yalnız hasarı büyütüp sağlığı düşürüyor, maç hasar üreteci sağlığı okumuyor. M.9 denge veya Faz 2 adayı |
| 2026-12-15 | Claude Code | Tohum torbası + çim rulosu (TDD §4.5) — M.6 daraltılmış kapsamında yok (Poyraz kararı); `RegrowthNights` sayacı tohumun yerini tutuyor. Faz 2 adayı |
| 2026-12-15 | Claude Code | Oyuncuya yönelik alet HUD'u (onarım nişanı + hasar değeri, hortum basıncı, biçme yüksekliği): şu an yalnız F6'yla gizlenen debug HUD'larda — M.9 |
| 2026-12-15 | Claude Code | **M.6 kalibrasyon notu:** 1 maçın tam onarımı 173,7 sn çatal süresi (hedef ≤ 180, testle sabit, pay dar); 3 onarımsız maç + geceler sonrası tam onarım ≈ 18 dk (1331 nişan) — koridor aşınması + erozyon yayılması. Oyun testinde "maç arası onarım" temposu M.9 dengesinde gözden geçirilmeli (gerekirse `repairRatePerSec` veya erozyon yayılması) |
| 2026-12-15 | Claude Code | **Taze çim tonu boya bağlı:** açık yeşil yama `state.r` (boy) ile anahtarlı — 10–15 mm'de biçilen veya scalp edilen çim de hafif açık görünür (bilinçli kabul). Gece SeedFromGrid sonrası yama hücre kareleri olarak söner. Ayrı "taze" kanalı gerekirse M.9 |
| 2026-12-15 | Claude Code | **Build riski:** `PitchMoistureSync`, `PitchPaintFade`, `PitchDamageSync` shader'ları `Shader.Find` ile bulunuyor ama GraphicsSettings "Always Included Shaders"da değil — player build'de null dönebilir. ✅ Çözüldü 2026-12-16 (M.6 cilası): Always Included Shaders'a eklendi, `ShaderBuildInclusionTests` koruyor |
| 2026-12-16 | Poyraz | **M.9 cila — onarım yamasının düz konturu:** taze çim tonu hücre başına yuvarlak stamp'lerden oluşan düz, yonca biçimli bir leke olarak okunuyor (ton kapalıyken 15 mm yama görünmüyor; görünen yalnız ton). Aday çözüm: yama kenarına dünya-uzayı gürültü + yaprak bazlı ton varyasyonu (divot kenarları notuyla birlikte ele alınabilir) |
| 2026-12-16 | Poyraz | **Kısmi onarımda kel nokta sayısı geçici artıyor:** bir divot ortasından onarılınca 4-komşu kümesi ikiye bölünebiliyor, "Kalan kel nokta" bir anlığına 1 artıyor (ör. 183 → 184 → 183). İstenirse sayım maç sonrası kümelere (başlangıç etiketleri) bağlanabilir — M.9 değerlendirmesi |
| 2026-12-16 | Claude Code | M.7'nin M.5b'ye alınmayan kalanı — itibar, günlük gider, sarf malzemesi (M.7 M.5b'ye birleştirildi): M.9 denge veya Faz 2 adayı |
