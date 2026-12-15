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
| 2026-11-15 | Poyraz | Ayarlar menüsünde FOV kaydırıcısı (M.9), varsayılan 60 |
| 2026-11-16 | Poyraz | **Stroke kaydının ömrü:** `LinerTool.Strokes` hiç temizlenmiyor; her gün büyüyor (skor maliyeti ve bellek), ve M.8 kaydında kaybolursa yüklemeden sonra çizgi kalemi 0'a düşer (boya PaintCoverage'da durur ama stroke yok). Gün/boya solmasına bağlı budama + TDD §9 Douglas-Peucker kaydı M.8'de ele alınmalı |
| 2026-12-14 | Poyraz | Sabah özeti oyuncu hareket etmeye başlayınca kendiliğinden kapansın (M.9) |
| 2026-06-12 | Poyraz | **Maç günü risk uyarısı:** saha kötü giderse maç ertelenip itibar kaybı oluyor (GDD), ama oyuncu bu riski önceden nasıl görecek? Bir uyarı/gösterge sistemi gerekebilir. M.4-M.5 denetçi/maç bloklarıyla birlikte değerlendirilmeli. |
| 2026-12-14 | Claude Code | Maç günü gerçek zamanlı geri sayım + hızlandırma kilidi (TDD §8) — M.5'ten ertelendi (Poyraz kararı); M.9 veya Faz 2 adayı |
| 2026-12-14 | Claude Code | Maç skip/izleme sahnesi (statik tribün + ambiyans, TDD §7/§12) — M.5'ten ertelendi (Poyraz kararı); M.9 veya Faz 2/3 adayı |
| 2026-12-14 | Poyraz | **M.9 cila — divot kenarları:** maç hasarı lekeleri 0,5 m hücre çözünürlüğü + bilinear örnekleme yüzünden yumuşak kenarlı kare/elmas görünüyor, yakında bulanık. Aday çözüm: çim/zemin shader'ında A kanalına dünya-uzayı gürültü + daha keskin eşik (M.5a görsel kontrolü) |
| 2026-12-14 | Poyraz | **M.9 cila — genel maç aşınması görünmüyor:** aşınma katmanı (≤ ~22) birinci şahısta okunmuyor, yalnız F1'de; kale ağzı yoğunlaşması yalnız divot sıklığından anlaşılıyor. Aday çözüm: zemin ve yaprak tonunda düşük eşikli koyulaşma/solma (M.5a görsel kontrolü) |
| 2026-12-15 | Poyraz | Liner boyama noktası 0,6 → ~1,2 m; oyun testinde kontrol hissi doğrulanacak, kötüyse geri alınır. (Uygulanan değer 1,3 m: tutamağın 20° aşağı bakışta ekranda görünmesi için; art/line-marker) |
