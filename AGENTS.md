# Proje Bağlamı ve Geliştirme Kuralları (AGENTS.md)

## 1. Oyun Özeti, Ana Mekanik ve Demo Vizyonu
* **Tür:** 2 kişilik Local Co-op, *Enter the Gungeon* (aktif nişan alma, dodge/dash, bullet-hell) ve *Vampire Survivors* (XP toplama, seviye atlama, pasif/otomatik yetenekler, build kurma) karışımı müzik/ritim odaklı aksiyon roguelike.
* **Motor:** Unity (2D / İzometrik).
* **Ana Mekanik (Frekans & Müzik Odaklılık):** Her arena kendine özgü spesifik bir müzik parçasından oluşur; tüm hikâye ve oynanış mekaniği bu müziklere bağlıdır. Müziğin FFT frekanslarına (Sub-Bass, Kick, Hi-Hat/Tiz) göre ortam, düşman üretimi, düşman/boss saldırı zamanlamaları, yetenek güçleri ve oyun dengeleri dinamik olarak değişir.
* **Güncel Ana Hedef (Demo):** **Lobi -> Arena 1 (Şarkı Süresi Boyunca Hayatta Kalma) -> Arena 1 Boss -> Demo Zafer Ekranı** akışını sağlamlaştırmak, cilalamak ve oynanabilir demoyu tamamlamak.
* **Temel Teknik Hedef:** Modüler, kolayca yeni yetenek ve ritim etkileşimi eklenebilir, iki oyuncunun da bağımsız gelişebildiği ve birbirini kilitlemediği akıcı bir co-op oynanış.

---

## 2. Mimari ve Tamamlanan Sistemler
* **Co-op & Girdi (`PlayerInputManager`):** Klavye+Mouse ve Gamepad desteği aktif. `PlayerShooting` ateş etmeyi canlı `InputAction.IsPressed()` üzerinden kontrol eder ve oyun durduğunda (`Time.timeScale == 0` / `LevelUp` / `GameOver` / `Victory` / `Pause`) kilitler.
* **Lobi, Arena Müziği ve Doğal Boss Geçişi (`CharacterSelectManager`, `ArenaPortal`, `MusicManager`, `BossEncounterManager`, `GameManager`):**
  * Lobi müziği döngüde (`loop = true`) başlar; 2. oyuncu karakter seçim aşamasındaysa (`HasPendingSelectingPlayer`) 1. oyuncunun portala girip onu dışarıda kilitlemesi engellenir ve portal etrafında beat ile nefes alan görsel halka bulunur. Tüm aktif oyuncular portala girdiğinde Arena 1'e ışınlanır, kamera sınırları (`BoxCollider2D`) Arena 1'e kilitlenir.
  * Arena 1 müziği tek seferlik (`loop = false`) çalar ve ilerleme oranı `GameEvents.OnArenaTrackProgress(float)` ile yayınlanır.
  * **Arena 1 şarkısı bittiğinde** (`GameEvents.OnArenaTrackFinished` — eğer oyuncu o an `LevelUp` veya `Pause` ekranındaysa oyuna dönüldüğü anda) **otomatik olarak Boss savaşı başlar**.
  * Özel `bossMusic` atanana kadar Boss savaşında sessizlik olmaması ve FFT sistemlerinin beslenmesi için `arena1Music` otomatik döngüye (`loop = true`) geçer; `bossMusic` atandığında doğrudan onu çalar.
  * Boss yenildiğinde `GameState.Victory` tetiklenir ve Demo Tamamlandı / Yeniden Başlat ekranı açılır.
* **Üst Ekran HUD Barları, 6 Yetenek Slotu, Düşük Can Uyarısı & Duraklatma Yetenek İnceleyici (`ArenaHudController`, `HealthUI`, `TeamExperienceManager`, `SkillVisualHelper`, `MusicManager`):**
  * **Simetrik P1 / P2 HUD Blokları, 6 Yetenek Slotu & Biriken Seviye Sayacı:** Sol üstte **P1** (Zümrüt Yeşili `280x30` Can barı, hemen altında Altın-Kehribar `280x26` EXP barı, onun altında **6 Yetenek Slotu** ve en altta **`BİRİKEN SEVİYE: +X` rozeti**); sağ üstte ise 2. oyuncu katıldığında açılan **P2** (Elektrik Mavisi `280x30` Can barı, hemen altında Kristal Mor `280x26` EXP barı, onun altında **6 Yetenek Slotu** ve **`BİRİKEN SEVİYE: +X` rozeti**) simetrik olarak yer alır. Slotlar başlangıçta boş kutu olarak görünür; yetenek alındığında `UpgradeData.icon` (veya yoksa yeteneğe özel renkli rozet kodu) ile altında `Lv.1`..`MAX` seviyesi canlı güncellenir (`GameEvents.OnPlayerUpgradesChanged`).
  * **Düşük Can Geri Bildirimi (`<= %30` Can):** Oyuncunun canı `%30` ve altına düştüğünde hem karakterin kendi gövdesi kırmızı kalp atışı ritmiyle yanıp söner (`PlayerHealth`), hem de ekranın 4 kenarında görüşü kapatmayan kızıl bir tehlike çerçevesi nefes alır (`ArenaHudController`).
  * **Frekans İlerleme Barı, Son 30s/15s Akışı, Durduran Oyuncuya Kilitli Pause & Hızlı `3-2-1` Geri Sayımı:** Ekranın üst ortasında Arena şarkısının senkron yüzdesini ve Boss'a kalan süreyi (`mm:ss`) gösteren bar bulunur; son `30` saniyede düşman spawn'ının kesildiğini, son `15` saniyede ise final yetenek seçimi ve Boss yaklaşımını bildirir. `ESC` / `P` (Klavye) veya `Start` (Gamepad) ile duraklatıldığında **yalnızca oyunu durduran cihaz** menüyü kontrol edebilir (`A/D` veya Sol/Sağ ok / Gamepad D-Pad & Stick ile buton seçimi, `Enter`/`Space`/`Gamepad A` ile onay); o oyuncunun aktif yetenekleri (`2x3` kart düzeni, ikon/rozet, seviye, açıklama ve mevcut seviye istatistikleriyle) detaylı listelenir. Devam edildiğinde oyun bir anda açılmak yerine hızlı bir **`3 → 2 → 1`** (`1.35s`) geri sayımıyla akıcı şekilde başlar.
* **Adaptif Spektral Akı (Spectral Flux) & `%70` Şarkı Tepe Oranı Kapılı Ses Analizi (`AudioAnalyzer` & `GameEvents`):**
  * **Sabit desibel eşiği yerine Şarkı Tepe Yüzdesi (`%70+` Peak Ratio Gate) + Spektral Akı kullanılır:** `1024`-nokta `BlackmanHarris` FFT üzerinde her bant çalan şarkının kendi en yüksek vuruş referansını uzun hafızalı (`peakMemoryDecayRate = 0.025`) olarak tutar. Yalnızca **hem ani sıçrama (transient/flux) yapan hem de şarkının o banttaki tepe vuruş noktasının `%70` ve üzerine (`kickPeakRatioThreshold`, `midPeakRatioThreshold`, `hihatPeakRatioThreshold = 0.70`) çıkan** güçlü Kick, Snare ve Hi-Hat darbeleri tetiklenir; böylece normal melodi notaları ve arka plan armonileri elenir.
  * Uzun süren pad/uğultu seslerini otomatik filtreler, yalnızca gerçek vuruş başlangıçlarını (transient/onset) yakalar; ilgili frekans gerçekten sustuğunda (high-cut vb.) gürültü kapısı (`NoiseGate`) sayesinde sahte vuruş üretmez:
    * **Sub-Bass (`20Hz - 65Hz`):** `GameEvents.OnSubIntensity(float)` (AGC normalize yoğunluk)
    * **Kick / Bas (`60Hz - 175Hz`):** `GameEvents.OnKickHit` + `BassActivity01`
    * **Snare / Mid (`240Hz - 2600Hz`):** `GameEvents.OnSnareMidHit`, küresel sayaç `GameEvents.OnSnareMidBeat(int)` + `MidActivity01`
    * **Hi-Hat / Tiz Perküsyon (`3600Hz - 14000Hz`):** `GameEvents.OnHiHatHit` + `TrebleActivity01` (`3.6kHz`'den başladığı için MP3 sıkıştırmasında kaybolmayan tüm açık/kapalı hi-hat gövdesini ve 16'lık seri vuruşları yakalar)
* **Hibrit Ritim Şarj Kovası (Charge-Bucket & Groove) Tabanlı Düşman Üretimi (`EnemySpawner`):**
  * **Süreye bağlı (Timer) spawn yoktur, cooldown sırasındaki vuruşlar çöpe atılmaz ve son `30` saniyede spawn kesilir:** Her düşman tipinin `0.0 -> 1.35` arasında dolan bir `spawnCharge` kovası vardır. Arka arkaya seri vuruşlarda (ör. hızlı hi-hat sekanslarında) **Groove Çarpanı (`1.0x -> 1.85x`)** devreye girerek hem şarj dolumunu hem de doğma aralığını hızlandırır; yoğun mikslerde (`%72+` tepe yoğunluğunda) canlı bant enerjisi de kovayı destekler. **Arena şarkısının son `30` saniyesinde (`stopSpawningRemainingSeconds = 30f`) yeni düşman üretimi tamamen kesilir** ve 4 evrenin tamamı bu aktif spawn süresine normalize edilir.
  * **4 Evreli Şarkı İlerleme & Spawn Çarpanları (`EvaluatePhaseSpawnMultiplier` — `TrackProgress01`):**
    * **Evre 1 — Giriş (`%0 – %14`):** Sadece **Default (`MidSnare`)** aktif (`1.0x`). Hi-Hat (`Swarmer`), Bass (`Charger`) ve 4. düşman (`PulseTurret`) çarpanları **`0`** (kilitli).
    * **Evre 2 — Yükseliş (`%14 – %40`):** **Swarmer (`TrebleHiHat`)** kilidi açılır (**`0.7x → 1.05x`**). Bass ve 4. düşman hâlâ `0`.
    * **Evre 3 — İlk Drop & High-Cut (`%40 – %72`):** **Ağır (`Charger` — Bass)** ve **4. Düşman (`PulseTurret` — Mid/Snare)** devreye girer (`1.0x → 1.15x`). Şarkının high-cut bölümünde Hi-Hat enerjisi kesildiğinde Swarmer şarjı `0` kalır ve sahne ağır dash tehdidine döner.
    * **Evre 4 — Zirve (`%72 – %100`):** Tüm düşmanların spawn çarpanları **`1.2x → 1.4x`** olur. Düşman can çarpanı da şarkı boyunca `1.0x → 1.2x → 1.35x` yükselir (`EnemyHealth.ApplyHealthMultiplier`).
  * **Single Player (1 Oyuncu) vs Co-op (2 Oyuncu) Dinamik Ölçeklendirme (`EnemySpawner.IsCoopMode`):**
    * **Default (`RangedEchoAI` / `RangedEchoEnemy` — `MidSnare`):** `0.7` ölçek, **`45` HP** sabit, `2.5` hız, `12` temas / `15` mermi hasarı (`6.25` mermi hızı). Solo: `6` vuruş şarjı / `2.4 sn` CD / Max `4` — Co-op: `4` vuruş şarjı / `1.8 sn` CD / Max `6`. **Sahadaki mevcut tüm Default düşmanlar mermilerini her `4` (veya `2`) Snare/Mid vuruşunda bir (`OnSnareMidBeat`) aynı anda uyarı halkası açıp aynı anda ateşler.**
    * **Patern Atıcı — 4. Düşman (`PulseTurretAI` / `PulseTurretEnemy` — `MidSnare`, Evre 3'te açılır):** `0.85` ölçek, yavaş hareket + dur-kalk kule modu (`1.25` hız). Default düşmanla aynı ortak `OnSnareMidBeat` vuruşlarında etrafına **6'lı dönüşümlü halka şeklinde yavaş (`4.2` hız) ama parlak (`14` hasar, `4.5 sn` ömür) neon mermiler** saçar. Solo: **`50` HP**, `10` vuruş / `5.8 sn` CD / Max `1` — Co-op: **`60` HP**, `8` vuruş / `4.5 sn` CD / Max `2`.
    * **Küçük Sürü Düşmanı (`SwarmerAI` / `SpawmerEnemy` — `TrebleHiHat`, Evre 2'de açılır):** `0.4` ölçek, **`23` HP** sabit, `3.7` hız, `10` temas hasarı (mermi atmaz). Tek doğuşta tavanı kilitlememek için **`3-4`'lü çevik paketler** halinde seri akar; Solo: `5` vuruş şarjı / `1.35 sn` CD / Max `10` — Co-op: `4` vuruş şarjı / `0.95 sn` CD / Max `15`.
    * **Ağır Hücum Düşmanı (`ChargerAI` / `ChargerEnemy` — `Bass`, Evre 3'te açılır):** `1.2` ölçek, `2.0` normal / `10.0` dash hızı, `25` dash & temas hasarı, `0.6 sn` dash uyarısı + `1.0 sn` bekleme (`syncDashWithBassBeat`). Solo: **`90` HP**, `12` vuruş / `8.5 sn` CD / Max `1` — Co-op: **`115` HP**, `8` vuruş / `5.5 sn` CD / Max `2`.
* **Demo Boss Sistemi ve Co-op Ölçeklendirme (`BossAI`, `BossHealth`, `BossEncounterManager`):**
  * Temel Boss canı tek oyuncuda **`1425` HP**, 2 kişilik Co-op modda otomatik **`1.65x` (`2351` HP)** olarak ölçeklenir (`2.0` ölçek, **`3.2` hız** — Heavy'den yavaş, Faz 2'de `3.68`, Sub-Bass ile `+%15` hızlanma).
  * Boss savaşı başladığında `EnemySpawner` durdurulur, sahnedeki küçük düşmanlar ve mermiler temizlenir.
  * **Mesafe Koruma & Yakın Dövüş Geri İtmesi:** Oyuncunun üstüne yürümek yerine `4.5m–6.5m` bandında mesafesini koruyarak süzülür. Herhangi bir oyuncu `2.6m` yakınına girerse (`1.8s` CD) kırmızı şok dalgasıyla yakın dövüş vuruşu yaparak **mermisiyle aynı hasarı (`20`)** verir ve oyuncuyu `3.6m` geriye iter.
  * **Üst Üste Hasarda Yok Olup Işınlanma:** `2.0s` içinde üst üste `5` vuruş aldığında (`6.5s` CD) mor şok halkasıyla tamamen yok olur (`1.2–1.8s` görünmez + collider kapalı), ardından oyuncudan `6.5–10.5m` uzakta (arena duvarları içinde) uyarı halkası çıkarıp yeni konumda belirir.
  * **Faz 1 (Hızlı Yaylım Ateşi) & Faz 2 (5'li Yelpaze + Ritmik Halka):** Faz 1'de `0.36s` aralıkla hedef oyuncunun mevcut yeri ile gidebileceği yer arasına (`±14°` sapmayla) hızlı tekli yaylım ateşi sıkar; `%50` can altında şok dalgası + anında 360° patlamayla Faz 2'ye geçer ve **5'li öngörülü yelpaze** (`0.68s` aralık) + her `3` `OnKickHit` vuruşunda **20'li 360° Ritmik Frekans Halkası** yayar. Üstteki `500x34` Boss can barı sayısal canı ve `[FAZ 2]` geçişini canlı gösterir.
* **Kesintisiz Akışlı Biriken Seviye Sistemi, Anlık Patlama ve Son 15 Saniye Seçimi (`TeamExperienceManager`, `LevelUpManager`):**
  * **Akışı Bozmayan Anlık Seviye Ödülü (`+%10` Can + `2x` Hasarlı Patlama) & Biriktirme:** Arena şarkısı sırasında oyuncu seviye atladığında seçim ekranı hemen açılıp müziği/aksiyonu bölmez! Bunun yerine seviye atlayan oyuncu anında **maksimum canının `%10`'u kadar iyileşir** ve etrafındaki `4.2m` yarıçaplı düşmanlara **silah hasarının `2` katı (`(baseDamage + extraDamage) * 2`) hasar verip uzağa iten (`13.5` kuvvet)** bir şok patlaması yayar; kazanılan seviye hakkı ise 6 yetenek slotunun hemen altındaki **`BİRİKEN SEVİYE: +X`** rozetinde birikir.
  * **Son 30 Sn Spawn Kesilmesi → Son 15 Sn Müzik Durmadan Yetenek Seçimi → Boss:** Arena müziğinin **son `30` saniyesinde** düşman üretimi kesilir; **son `15` saniyesinde (`flushLevelUpsRemainingSeconds = 15f`)** ise **müzik hiç durmadan (`pauseMusicDuringLevelUp = false`)** oyuncuların biriktirdiği tüm seviye seçim ekranları arka arkaya açılır. Seçimler tamamlanıp şarkı bittiğinde doğrudan normal Boss savaşına geçilir.
  * **Ortak Kazanım, Ayrı Havuz & Baygınken EXP Durması:** Toplanan her EXP taşı o an **yalnızca hayatta (baygın veya ölü olmayan)** oyuncuların kendi EXP barına eklenir. Bir oyuncu baygınken (`Downed`) barı `BAYGIN (EXP DURDU)` durumuna geçer ve EXP almaz; böylece ayakta kalan oyuncu tek başına daha fazla seviye biriktirebilir.
  * **Bireysel veya Eşzamanlı Seçim & Gezinme Kilidi (`EnqueuePlayerLevelUps`):** İki oyuncunun da birikmiş seviyesi varsa adımlar `coopContainer` ile eşzamanlı açılır; fazla seviyesi olan oyuncunun kalan adımları `singlePlayerContainer` ile yalnızca o oyuncuya açılır. Kart seçen oyuncunun kendi tarafındaki tüm butonlar anında kilitlenir (`interactable = false`, `sendNavigationEvents = false`).
  * Yüksek XP eğrisi kullanılır: Tek kişide başlangıç **`55` EXP** (`exp * 1.35 + 25`), **2 kişilik Co-op modda ise tüm eğri `1.75x` (`+%75` daha yüksek, başlangıç `96` EXP)** olarak ölçeklenir.
* **Co-op Bayılma, Canlandırma Aurası ve Uyanış Şok Dalgası (`PlayerHealth`, `PlayerReviveZone`, `GameManager`):**
  * 2 kişilik oyunda ilk düşen oyuncu **Baygın (`Downed`)** durumuna geçer; cesedi yerde soluk görünür ve etrafında karakterin ~4 katı çapında (`reviveRadius = 1.6f`) fiziksel collider içermeyen bir **Canlandırma Aurası** açılır.
  * Aura içinde **`3.5` saniyede** yeşil bar dolar ve kan kaybı sayacı duraklar; dışarı çıkıldığında bar **`0.5x` hızda** azalır ve **`25` saniyelik** kan kaybı sayacı işler.
  * Uyandırılan oyuncu `%50` can, `2` sn dokunulmazlık ve yakındaki mermileri temizleyip düşmanları iten bir **Uyanış Şok Dalgası** (`TriggerReviveShockwave`) ile kalkar. Ekran dışındaysa kamera kenarında yön oku görünür.
* **Görsel Savaş Geri Bildirimleri, Hitbox & i-frames (`CombatVfxHelper`, `EnemyHealth`, `PlayerHealth`, `Bullet`, `PlayerController`):**
  * **Adil Hitboxlar, Hasar Sonrası i-frames & Temel Knockback:** Oyuncu collider'ı görselin **`%55`**'i (`0.55x0.55`), düşman collider'ları görselin **`%112`**'si (`1.12x1.12`) boyutundadır. Oyuncu hasar aldığında **`0.75 sn`** yanıp sönen dokunulmazlık (i-frames) kazanır (`PlayerHealth.damageInvulnerabilityDuration`). Normal oyuncu mermileri düşmanlara hafif geri itme (`baseKnockbackForce = 2.6`, `0.08s`) uygular (`Bullet`).
  * **Hitstop kullanılmaz**; tüm düşmanlarda `0.065s` vuruş flaşı (`EnemyHealth`), kamera sarsıntısı (`GameFeelManager.ShakeCamera`), gerçek zikzaklı şimşek zinciri (`LightningArc`), genişleyen şok dalgası halkaları (`GroundSmash`, `Shield`, `Revive`) ve karakterin ayak altında ince **Dash Dolum Yayı** bulunur.
* **XP, Mıknatıs ve Arena Collectibles (`ExpGem`, `PlayerExpCollector`, `ArenaCollectible`, `CollectibleManager`):**
  * **Tek Taş & Zorluk Hiyerarşisine Göre EXP Düşme Oranları (`minDropCount = 1, maxDropCount = 1`):** Her düşmandan en fazla **1** EXP taşı düşer (`SpawmerGem: 3 EXP`, `ExpGem: 7 EXP`, `ChargerGem: 10 EXP`):
    * **Swarmer:** `%35` düşme (`%90` Küçük / `%10` Orta)
    * **Ranged Echo:** `%55` düşme (`%55` Küçük / `%40` Orta / `%5` Büyük)
    * **Charger (Tank):** `%80` düşme (`%45` Orta / `%55` Büyük)
    * **Pulse Turret:** `%90` düşme (`%25` Orta / `%75` Büyük)
  * `PlayerExpCollector` yalnızca ana gövde `Collider2D`'sine temas eden taşları toplar.
  * **Mıknatıs** tüm haritadaki aktif EXP taşlarını `22f` hızla çeker; **Can (`+25` HP)** yalnızca canı eksik oyuncu tarafından alınır. Can (`65-95 sn` alan / `%1` düşman) ve Mıknatıs (`75-110 sn` alan / `%0.6` düşman) birbirinden bağımsız çalışır.

---

## 3. Karakterler, Temel Statlar ve 5 Seviyeli Yetenek Havuzu
Her oyuncunun en fazla **6 aktif yetenek slotu** (`maxSkillSlots = 6`) vardır ve **tüm `17` yetenek `5` seviyeli** uzun vadeli ilerleme eğrisine sahiptir.

* **Agile (Hızlı Karakter — *Gungeon* Temposu: `90` HP, `5.6` Hız, `13.2` Dash Hızı / `1.05s` CD, `11` Hasar, `0.22s` Atış, `15.5` Mermi Hızı):**
  * `PiercingBullet` & `RicochetBullet` *(Çakışan çift — 5 Seviye: 1/2/3/4/6 delme veya 1/2/3/4/5 sekme)*
  * `FireDash` & `DashKnives` *(Çakışan çift — 5 Seviye: 6..22 alev hasarı veya 5..14 bıçak, 3/2/2/1/1 dash aralığı)*
  * `LightningArc` *(5 Seviye: 2..6 hedefe 7..24 şimşek hasarı)*
  * `MultiShot` *(5 Seviye: +1..+5 ekstra mermi; `0.72 / 0.62 / 0.54 / 0.48 / 0.43` hasar çarpanı)*
* **Heavy (Ağır Karakter — *Gungeon* Temposu: `140` HP, `4.4` Hız, `10.8` Dash Hızı / `1.35s` CD, `23` Hasar, `0.42s` Atış, `13.5` Mermi Hızı):**
  * `Shrapnel` & `Cannonball` *(Çakışan çift — 5 Seviye: 3/4/6/7/9 şarapnel veya +8..+35 gülle hasarı ve yüksek itme)*
  * `GroundSmash` & `Shield` *(Çakışan çift — 5 Seviye: 15..52 deprem hasarı veya 1.4..2.8s Boss mermisi silen kalkan, 3/2/2/1/1 dash aralığı)*
  * `MagmaPool` *(5 Seviye: 5..20 lav tik hasarı, 2.0..4.2s süre)*
  * `DamageAura` *(5 Seviye: 4..16 hasar, 2.0..3.7m temel yarıçap + Sub-Bass ile `+%25` genişleme)*
* **Ortak Pasif Havuz (Tümü 5 Seviye):** `MoveSpeed` (`+0.28..+0.42`, toplam `+1.75`), `FireRate` (`+%8..+%12`, Lv.5'te `0.59x` aralık), `MaxHealth` (`+15..+30`, toplam `+110`), `DamageIncrease` (`+2..+6`, toplam `+20`), `Magnet` (`+1.5..+7.0m`).

---

## 4. Kesin Kurallar (Kod Değiştirirken Dikkat Edilecekler)
1. **Her Oturum Başlangıcı ve Sonu:** Çalışmaya başlarken her zaman `AGENTS.md` okunarak bağlam tazelenmeli; yeni bir sistem eklendiğinde veya mevcut bir hedef tamamlandığında `AGENTS.md` güncellenmelidir.
2. **`UpgradeID` Enum Sıralaması:** Unity enum'ları indeks numarasıyla serileştirir. Mevcut `UpgradeID` değerlerinin yerini **asla değiştirme veya aradan silme**. Yeni yetenek ekleneceği zaman **her zaman en son satıra** ekle.
3. **Mermi Hasar Dengesi:** `MultiShot` alındığında tek mermi hasarı `(baseDamage + extraDamage) * secondaryValue` formülüyle hesaplanır (minimum 1).
4. **Co-op Güvenliği:** Tüm yeni yetenekler, düşman AI'ları ve etkileşimler 2 oyuncuyu desteklemeli; oyuncu öldüğünde (`isDead` veya `"Untagged"` değişimi) efektleri/hedefleri (`EnsureValidTarget`) anında temizlemelidir.
5. **Hitstop Yok:** Yeni vuruş efektleri eklerken `Time.timeScale` dondurması (hitstop) ekleme.
6. **Prefab ve Çocuk Collider Kuralı:** Oyuncuyu takip eden efektler (`Shield`, `DamageAura`) karakter prefabı altında çocuk obje olarak `SetActive` (veya collider'sız `LineRenderer`) ile; yerde sabit kalan efektler (`FireTrail`, `MagmaPool`) `Instantiate` ile yönetilir. Oyuncu altındaki görsel efekt objelerine `Collider2D` eklenmemelidir.

---

## 5. Sıradaki Hedefler (Demo & Sonrası)
* **Ses Efektleri (SFX) & Kalıcı Müzikler:** Ateş etme, düşman vurulma, seviye atlama, canlandırma ve Boss faz geçişi için SFX eklenmesi; kalıcı Arena 1 & Boss müzikleri geldiğinde FFT eşiklerinin ince ayarı.
* **Lobi & Görsel Cila:** Lobide karakter stat/yetenek özeti kartları, özel piksel/vektör collectible ve yetenek ikonları.
* **Demo Sonrası:** Yeni *Vampire Survivors* / *Enter the Gungeon* tarzı skiller (Orbital Blades, Homing, Otomatik Drone, Co-op Frekans Bağı / Tether vb.) ve farklı müzik türlerine sahip yeni arenalar.
