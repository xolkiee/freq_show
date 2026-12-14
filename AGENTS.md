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
  * **Simetrik P1 / P2 HUD Blokları ve 6 Yetenek Slotu:** Sol üstte **P1** (Zümrüt Yeşili `280x30` Can barı, hemen altında Altın-Kehribar `280x26` EXP barı ve onun altında **6 Yetenek Slotu**); sağ üstte ise 2. oyuncu katıldığında açılan **P2** (Elektrik Mavisi `280x30` Can barı, hemen altında Kristal Mor `280x26` EXP barı ve onun altında **6 Yetenek Slotu**) simetrik olarak yer alır. Slotlar başlangıçta boş kutu olarak görünür; yetenek alındığında `UpgradeData.icon` (veya yoksa yeteneğe özel renkli rozet kodu) ile altında `Lv.1`..`MAX` seviyesi canlı güncellenir (`GameEvents.OnPlayerUpgradesChanged`).
  * **Düşük Can Geri Bildirimi (`<= %30` Can):** Oyuncunun canı `%30` ve altına düştüğünde hem karakterin kendi gövdesi kırmızı kalp atışı ritmiyle yanıp söner (`PlayerHealth`), hem de ekranın 4 kenarında görüşü kapatmayan kızıl bir tehlike çerçevesi nefes alır (`ArenaHudController`).
  * **Frekans İlerleme Barı, Durduran Oyuncuya Kilitli Pause & Hızlı `3-2-1` Geri Sayımı:** Ekranın üst ortasında Arena şarkısının senkron yüzdesini ve Boss'a kalan süreyi (`mm:ss`) gösteren bar bulunur; son `6` saniyede Boss uyarısı verir. `ESC` / `P` (Klavye) veya `Start` (Gamepad) ile duraklatıldığında **yalnızca oyunu durduran cihaz** menüyü kontrol edebilir (`A/D` veya Sol/Sağ ok / Gamepad D-Pad & Stick ile buton seçimi, `Enter`/`Space`/`Gamepad A` ile onay); o oyuncunun aktif yetenekleri (`2x3` kart düzeni, ikon/rozet, seviye, açıklama ve mevcut seviye istatistikleriyle) detaylı listelenir. Devam edildiğinde oyun bir anda açılmak yerine hızlı bir **`3 → 2 → 1`** (`1.35s`) geri sayımıyla akıcı şekilde başlar. Seviye atlama (`LevelUp`) ekranı açıldığında da müzik `SetLevelUpPause(true)` ile milisaniyesinde duraklar ve seçim bitince kaldığı yerden devam eder.
* **FFT Ses Analizi (`AudioAnalyzer` & `GameEvents`):** Çalan müziği `BlackmanHarris` FFT penceresiyle gerçek zamanlı analiz ederek 3 ana kanalı tetikler:
  * **Sub-Bass (`20Hz - 60Hz`):** `GameEvents.OnSubIntensity(float)`
  * **Kick / Bas Gövdesi (`70Hz - 180Hz`):** `GameEvents.OnKickHit` (`includeLowKickBody` ile `60Hz-110Hz` bas gövdesi kör noktası kapatılmıştır)
  * **Hi-Hat / Tiz (`7500Hz - 10500Hz`):** `GameEvents.OnHiHatHit`
* **FFT Bağlantılı Dinamik Düşman Üretimi (`EnemySpawner`) ve Ritmik Düşman Davranışları:**
  * **Single Player (1 Oyuncu) vs Co-op (2 Oyuncu) Dinamik Ölçeklendirme (`EnemySpawner.IsCoopMode`):**
    * **Swarmer (Hi-Hat):** Can her iki modda `23` sabit; Solo: her `11` (`10–12`) Hi-Hat / `3.4 sn` CD / Max `5` — Co-op: her `7` (`6–8`) Hi-Hat / `2.0 sn` CD / Max `8`.
    * **Default (Timer):** Can her iki modda `45` sabit; Solo: `4.5 sn` aralık / Max `3` — Co-op: `2.8 sn` aralık / Max `5`.
    * **Ağır / Charger (Bass):** Solo: **`90` HP**, her `20` (`18–22`) Bass / `12.0 sn` CD / Max `1` — Co-op: **`115` HP**, her `14` (`12–16`) Bass / `8.0 sn` CD / Max `2`.
  * **Şarkı İlerleme Oranına (`%0 → %50 → %100`) Bağlı Spawn & Can Çarpanları (`scaleFftWithMusicProgression`):** Sabit dakika/saniye yerine çalan şarkının ilerleme yüzdesine (`TrackProgress01`) göre en düşükten başlayıp şarkının son evresine kadar sürekli yükselir:
    * **Swarmer Cooldown:** `2.0 sn` (Başlangıç `%0`) → `1.4 sn` (Orta `%50`) → **`0.9 sn`** (Son `%100`) — vuruş eşiği de orantılı hızlanır.
    * **Default (Süre Tabanlı) Spawn Aralığı:** `2.8 sn` (`%0`) → `2.0 sn` (`%50`) → **`1.5 sn`** (`%100`).
    * **Ağır / Charger Cooldown:** `8.0 sn` (`%0`) → `6.0 sn` (`%50`) → **`4.5 sn`** (`%100`) — bas vuruş eşiği de orantılı hızlanır.
    * **Düşman Can Çarpanı (`EnemyHealth.ApplyHealthMultiplier`):** **`1.0x`** (`%0`) → **`1.2x`** (`%50`) → **`1.35x`** (`%100`).
  * **Küçük Sürü Düşmanı (`SwarmerAI` / `SpawmerEnemy`):** `TrebleHiHat` kanalına bağlıdır; başlangıçta her **`6–8` (`7`) Hi-Hat** vuruşunda bir (`2.0 sn` min. cooldown, aynı anda **max `8`**) doğar (`0.4` ölçek, **`23` HP**, **`3.7` hız** [`3.6–3.8`], **`10` temas hasarı**; **mermi atmaz**).
  * **Klasik / Default Düşman (`RangedEchoAI` / `RangedEchoEnemy`):** `Timer` kanalında süre tabanlı (`2.8 sn → 1.5 sn`, aynı anda **max `5`**) doğar (`0.7` ölçek, **`45` HP**, **`2.5` hız** [`2.4–2.6`], **`12` temas hasarı**); **`6.25` hızında** [`6.0–6.5`] ve **`15` hasarlı** mermi ateşler (`syncShotWithBeat`).
  * **Ağır Hücum Düşmanı (`ChargerAI` / `ChargerEnemy`):** `Bass` kanalına bağlıdır; başlangıçta her **`12–16` (`14`) Bass** vuruşunda bir (`8.0 sn` min. cooldown, aynı anda **max `2`**) doğar (`1.2` ölçek, **`115` HP**, **`2.0` normal / `10.0` dash hızı**, **`25` dash & temas hasarı**, **`0.6 sn` dash uyarısı + `1.0 sn` bekleme**). Yerdeki kırmızı uyarı çizgisi Sub-Bass şiddetiyle titreşir ve bas vuruşuyla senkron atılır (`syncDashWithBassBeat`).
* **Demo Boss Sistemi ve Co-op Ölçeklendirme (`BossAI`, `BossHealth`, `BossEncounterManager`):**
  * Temel Boss canı tek oyuncuda **`1425` HP**, 2 kişilik Co-op modda otomatik **`1.65x` (`2351` HP)** olarak ölçeklenir (`2.0` ölçek, **`3.2` hız** — Heavy'den yavaş, Faz 2'de `3.68`, Sub-Bass ile `+%15` hızlanma).
  * Boss savaşı başladığında `EnemySpawner` durdurulur, sahnedeki küçük düşmanlar ve mermiler temizlenir.
  * **Mesafe Koruma & Yakın Dövüş Geri İtmesi:** Oyuncunun üstüne yürümek yerine `4.5m–6.5m` bandında mesafesini koruyarak süzülür. Herhangi bir oyuncu `2.6m` yakınına girerse (`1.8s` CD) kırmızı şok dalgasıyla yakın dövüş vuruşu yaparak **mermisiyle aynı hasarı (`20`)** verir ve oyuncuyu `3.6m` geriye iter.
  * **Üst Üste Hasarda Yok Olup Işınlanma:** `2.0s` içinde üst üste `5` vuruş aldığında (`6.5s` CD) mor şok halkasıyla tamamen yok olur (`1.2–1.8s` görünmez + collider kapalı), ardından oyuncudan `6.5–10.5m` uzakta (arena duvarları içinde) uyarı halkası çıkarıp yeni konumda belirir.
  * **Faz 1 (Hızlı Yaylım Ateşi) & Faz 2 (5'li Yelpaze + Ritmik Halka):** Faz 1'de `0.36s` aralıkla hedef oyuncunun mevcut yeri ile gidebileceği yer arasına (`±14°` sapmayla) hızlı tekli yaylım ateşi sıkar; `%50` can altında şok dalgası + anında 360° patlamayla Faz 2'ye geçer ve **5'li öngörülü yelpaze** (`0.68s` aralık) + her `3` `OnKickHit` vuruşunda **20'li 360° Ritmik Frekans Halkası** yayar. Üstteki `500x34` Boss can barı sayısal canı ve `[FAZ 2]` geçişini canlı gösterir.
* **Bireysel Oyuncu EXP Havuzları ve Kilitli Seviye Atlama (`TeamExperienceManager`, `LevelUpManager`):**
  * **Ortak Kazanım, Ayrı Havuz & Baygınken EXP Durması:** Toplanan her EXP taşı o an **yalnızca hayatta (baygın veya ölü olmayan)** oyuncuların kendi EXP barına eklenir. Bir oyuncu baygınken (`Downed`) barı `BAYGIN (EXP DURDU)` durumuna geçer ve EXP almaz; böylece ayakta kalan oyuncu tek başına daha yüksek seviyeye ulaşabilir.
  * **Bireysel veya Eşzamanlı Seçim (`EnqueuePlayerLevelUps`):** İki oyuncu aynı anda seviye atlarsa `coopContainer` açılır; yalnızca bir oyuncu seviye atlarsa (diğeri baygınken veya EXP farkından dolayı önden/arkadan seviye atladığında) üst başlıkta kimin seviye atladığı (`OYUNCU 1` / `OYUNCU 2`) yazarak `singlePlayerContainer` yalnızca o oyuncuya açılır.
  * **Seçim Sonrası Gezinme Kilidi:** Kart seçen oyuncunun kendi tarafındaki tüm butonlar anında kilitlenir (`interactable = false`, `sendNavigationEvents = false`), seçilen kart yeşil onay rengine döner ve diğer kartlar arasında yukarı-aşağı gezinilmesi tamamen engellenir.
  * Yüksek XP eğrisi kullanılır: Tek kişide başlangıç **`55` EXP** (`exp * 1.35 + 25`), **2 kişilik Co-op modda ise tüm eğri `1.75x` (`+%75` daha yüksek, başlangıç `96` EXP)** olarak ölçeklenir.
* **Co-op Bayılma, Canlandırma Aurası ve Uyanış Şok Dalgası (`PlayerHealth`, `PlayerReviveZone`, `GameManager`):**
  * 2 kişilik oyunda ilk düşen oyuncu **Baygın (`Downed`)** durumuna geçer; cesedi yerde soluk görünür ve etrafında karakterin ~4 katı çapında (`reviveRadius = 1.6f`) fiziksel collider içermeyen bir **Canlandırma Aurası** açılır.
  * Aura içinde **`3.5` saniyede** yeşil bar dolar ve kan kaybı sayacı duraklar; dışarı çıkıldığında bar **`0.5x` hızda** azalır ve **`25` saniyelik** kan kaybı sayacı işler.
  * Uyandırılan oyuncu `%50` can, `2` sn dokunulmazlık ve yakındaki mermileri temizleyip düşmanları iten bir **Uyanış Şok Dalgası** (`TriggerReviveShockwave`) ile kalkar. Ekran dışındaysa kamera kenarında yön oku görünür.
* **Görsel Savaş Geri Bildirimleri, Hitbox & i-frames (`CombatVfxHelper`, `EnemyHealth`, `PlayerHealth`, `Bullet`, `PlayerController`):**
  * **Adil Hitboxlar, Hasar Sonrası i-frames & Temel Knockback:** Oyuncu collider'ı görselin **`%55`**'i (`0.55x0.55`), düşman collider'ları görselin **`%112`**'si (`1.12x1.12`) boyutundadır. Oyuncu hasar aldığında **`0.75 sn`** yanıp sönen dokunulmazlık (i-frames) kazanır (`PlayerHealth.damageInvulnerabilityDuration`). Normal oyuncu mermileri düşmanlara hafif geri itme (`baseKnockbackForce = 2.6`, `0.08s`) uygular (`Bullet`).
  * **Hitstop kullanılmaz**; tüm düşmanlarda `0.065s` vuruş flaşı (`EnemyHealth`), kamera sarsıntısı (`GameFeelManager.ShakeCamera`), gerçek zikzaklı şimşek zinciri (`LightningArc`), genişleyen şok dalgası halkaları (`GroundSmash`, `Shield`, `Revive`) ve karakterin ayak altında ince **Dash Dolum Yayı** bulunur.
* **XP, Mıknatıs ve Arena Collectibles (`ExpGem`, `PlayerExpCollector`, `ArenaCollectible`, `CollectibleManager`):**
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
