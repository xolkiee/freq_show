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
* **Üst Ekran HUD Barları, Düşük Can Uyarısı & Duraklatma Menüsü (`ArenaHudController`, `HealthUI`, `TeamExperienceManager`, `MusicManager`):**
  * **Büyük ve Simetrik Can / Ayrı EXP Barları:** Sol üstte P1 (**Zümrüt Yeşili**) ve P2 (**Elektrik Mavisi**, yalnızca P2 katıldığında görünür) için `265x32` boyutunda sayısal Can barları; sağ üstte ise P1 (**Altın-Kehribar**) ve P2 (**Kristal Mor-Eflatun**, yalnızca P2 katıldığında görünür) için `295x32` boyutunda **ayrılmış bireysel EXP/Seviye barları** yer alır.
  * **Düşük Can Geri Bildirimi (`<= %30` Can):** Oyuncunun canı `%30` ve altına düştüğünde hem karakterin kendi gövdesi kırmızı kalp atışı ritmiyle yanıp söner (`PlayerHealth`), hem de ekranın 4 kenarında görüşü kapatmayan kızıl bir tehlike çerçevesi nefes alır (`ArenaHudController`).
  * **Frekans İlerleme Barı & Pause:** Ekranın üst ortasında Arena şarkısının senkron yüzdesini ve Boss'a kalan süreyi (`mm:ss`) gösteren bar bulunur; son `6` saniyede Boss uyarısı verir. `ESC` / `P` (Klavye) veya `Start` (Gamepad) ile oyun ve müzik duraklatılabilir. Seviye atlama (`LevelUp`) ekranı açıldığında da müzik `SetLevelUpPause(true)` ile milisaniyesinde duraklar ve seçim bitince kaldığı yerden devam eder.
* **FFT Ses Analizi (`AudioAnalyzer` & `GameEvents`):** Çalan müziği `BlackmanHarris` FFT penceresiyle gerçek zamanlı analiz ederek 3 ana kanalı tetikler:
  * **Sub-Bass (`20Hz - 60Hz`):** `GameEvents.OnSubIntensity(float)`
  * **Kick / Bas Gövdesi (`70Hz - 180Hz`):** `GameEvents.OnKickHit` (`includeLowKickBody` ile `60Hz-110Hz` bas gövdesi kör noktası kapatılmıştır)
  * **Hi-Hat / Tiz (`7500Hz - 10500Hz`):** `GameEvents.OnHiHatHit`
* **FFT Bağlantılı Düşman Üretimi (`EnemySpawner`) ve Ritmik Düşman Davranışları:**
  * **Küçük Sürü Düşmanı (`SwarmerAI` / `SpawmerEnemy`):** `TrebleHiHat` kanalına bağlıdır; müziğin **tiz (Hi-Hat)** vuruşlarıyla **5'li sürü** (halka/beşgen dağılımı) hâlinde doğar (`20` HP, `4` temas hasarı).
  * **Ağır Hücum Düşmanı (`ChargerAI` / `ChargerEnemy`):** `Bass` kanalına bağlıdır; müziğin **bas (Kick + Sub-Bass)** vuruşlarıyla doğar (`85` HP). Yerdeki kırmızı uyarı çizgisi Sub-Bass şiddetiyle kalınlaşıp titreşir ve uyarı süresi dolduğunda sıradaki ilk Bas/Kick darbesiyle senkron olarak oyuncuya atılır (`syncDashWithBassBeat`).
  * **Klasik / Menzilli Düşman (`RangedEchoAI` / `RangedEchoEnemy`):** `Timer` kanalında süreye bağlı doğar (`40` HP, min aralık `0.55s`); daralan uyarı halkası (`telegraphRing`) kapandığında mermisini sıradaki ilk beat (`Kick` / `HiHat`) vuruşuyla ateşler (`syncShotWithBeat`).
* **Demo Boss Sistemi ve Co-op Ölçeklendirme (`BossAI`, `BossHealth`, `BossEncounterManager`):**
  * Temel Boss canı (Arena 1 sonunda ortalama Lv.4–6 oyuncu gücüne uygun olarak) tek oyuncuda **`1450` HP**, 2 kişilik Co-op modda otomatik **`1.70x` (`2465` HP)** olarak ölçeklenir (`BossHealth.scaleWithPlayerCount`).
  * Boss savaşı başladığında `EnemySpawner` durdurulur, sahnedeki küçük düşmanlar ve mermiler temizlenir.
  * Gelen oyuncu mermilerini algılayıp yana dodge atar, oyuncunun hızını tahmin ederek öngörülü ateş eder.
  * **FFT Boss Mekanikleri & Can Barı:** Sub-Bass yoğunluğunda hareket hızı `%15`'e kadar ivmelenir; belirli sayıda `OnKickHit` vuruşunda **360° Ritmik Frekans Halkası** yayar. `%50` can altında şok dalgasıyla Faz 2'ye geçer; üstteki `500x34` Boss can barı sayısal canı ve `[FAZ 2]` geçişini canlı gösterir.
* **Bireysel Oyuncu EXP Havuzları ve Kilitli Seviye Atlama (`TeamExperienceManager`, `LevelUpManager`):**
  * **Ortak Kazanım, Ayrı Havuz & Baygınken EXP Durması:** Toplanan her EXP taşı o an **yalnızca hayatta (baygın veya ölü olmayan)** oyuncuların kendi EXP barına eklenir. Bir oyuncu baygınken (`Downed`) barı `BAYGIN (EXP DURDU)` durumuna geçer ve EXP almaz; böylece ayakta kalan oyuncu tek başına daha yüksek seviyeye ulaşabilir.
  * **Bireysel veya Eşzamanlı Seçim (`EnqueuePlayerLevelUps`):** İki oyuncu aynı anda seviye atlarsa `coopContainer` açılır; yalnızca bir oyuncu seviye atlarsa (diğeri baygınken veya EXP farkından dolayı önden/arkadan seviye atladığında) üst başlıkta kimin seviye atladığı (`OYUNCU 1` / `OYUNCU 2`) yazarak `singlePlayerContainer` yalnızca o oyuncuya açılır.
  * **Seçim Sonrası Gezinme Kilidi:** Kart seçen oyuncunun kendi tarafındaki tüm butonlar anında kilitlenir (`interactable = false`, `sendNavigationEvents = false`), seçilen kart yeşil onay rengine döner ve diğer kartlar arasında yukarı-aşağı gezinilmesi tamamen engellenir.
  * Yüksek XP eğrisi kullanılır: Tek kişide başlangıç **`55` EXP** (`exp * 1.35 + 25`), **2 kişilik Co-op modda ise tüm eğri `1.75x` (`+%75` daha yüksek, başlangıç `96` EXP)** olarak ölçeklenir.
* **Co-op Bayılma, Canlandırma Aurası ve Uyanış Şok Dalgası (`PlayerHealth`, `PlayerReviveZone`, `GameManager`):**
  * 2 kişilik oyunda ilk düşen oyuncu **Baygın (`Downed`)** durumuna geçer; cesedi yerde soluk görünür ve etrafında karakterin ~4 katı çapında (`reviveRadius = 1.6f`) fiziksel collider içermeyen bir **Canlandırma Aurası** açılır.
  * Aura içinde **`5` saniyede** yeşil bar dolar ve kan kaybı sayacı duraklar; dışarı çıkıldığında bar **`0.5x` hızda** azalır ve **`25` saniyelik** kan kaybı sayacı işler.
  * Uyandırılan oyuncu `%50` can, `2` sn dokunulmazlık ve yakındaki mermileri temizleyip düşmanları iten bir **Uyanış Şok Dalgası** (`TriggerReviveShockwave`) ile kalkar. Ekran dışındaysa kamera kenarında yön oku görünür.
* **Görsel Savaş Geri Bildirimleri (`CombatVfxHelper`, `EnemyHealth`, `PlayerController`):**
  * **Hitstop kullanılmaz**; tüm düşmanlarda `0.065s` vuruş flaşı (`EnemyHealth`), kamera sarsıntısı (`GameFeelManager.ShakeCamera`), gerçek zikzaklı şimşek zinciri (`LightningArc`), genişleyen şok dalgası halkaları (`GroundSmash`, `Shield`, `Revive`) ve karakterin ayak altında ince **Dash Dolum Yayı** bulunur.
* **XP, Mıknatıs ve Arena Collectibles (`ExpGem`, `PlayerExpCollector`, `ArenaCollectible`, `CollectibleManager`):**
  * `PlayerExpCollector` yalnızca ana gövde `Collider2D`'sine temas eden taşları toplar.
  * **Mıknatıs** tüm haritadaki aktif EXP taşlarını `22f` hızla çeker; **Can (`+25` HP)** yalnızca canı eksik oyuncu tarafından alınır. Can (`65-95 sn` alan / `%1` düşman) ve Mıknatıs (`75-110 sn` alan / `%0.6` düşman) birbirinden bağımsız çalışır.

---

## 3. Karakterler, Temel Statlar ve Dengelenmiş Yetenek Havuzu
Her oyuncunun en fazla **6 aktif yetenek slotu** (`maxSkillSlots = 6`) vardır.

* **Agile (Hızlı Karakter — `90` HP, `7.0` Hız, `15.5` Dash Hızı / `0.8s` CD, `10` Hasar, `0.14s` Atış):**
  * `PiercingBullet` & `RicochetBullet` *(Çakışan çift — Seken mermi vurulmuş hedefe geri sekmez)*
  * `FireDash` & `DashKnives` *(Çakışan çift — Alev izi veya her 3/2/2 dash'te 6/9/12 bıçak)*
  * `LightningArc` *(En yakın yeni düşmanlara sıçrayan görünür elektrik arkı)*
  * `MultiShot` *(+1/+2/+3 ekstra mermi; `0.70 / 0.58 / 0.50` hasar çarpanı)*
* **Heavy (Ağır Karakter — `140` HP, `5.4` Hız, `12.5` Dash Hızı / `1.1s` CD, `24` Hasar, `0.28s` Atış):**
  * `Shrapnel` & `Cannonball` *(Çakışan çift — `Shrapnel` 4/6/8 parçacığa bölünür ve klonları otomatik temizlenir; `Cannonball` +10/+18/+28 hasar ve yüksek itme verir)*
  * `GroundSmash` & `Shield` *(Çakışan çift — `GroundSmash` şok dalgası vurur; `Shield` Boss mermileri dahil tüm `EnemyBullet` objelerini siler, şok hasarı/itme verir ve otomatik görsel kalkan halkası çizer)*
  * `MagmaPool` *(Mermi çarpma noktasında lav alanı bırakır)*
  * `DamageAura` *(FFT Sub-Bass ile `+%25` büyüyen ve Kick ile nabız yapan ses dalgası aurası)*
* **Ortak Pasif Havuz:** `MaxHealth` (`+20/+25/+35`), `MoveSpeed` (`+0.45/+0.55/+0.70`), `FireRate` (`+%10/+%12/+%15`), `DamageIncrease` (`+3/+4/+6`), `Magnet` (`+1.8/+3.5/+5.5m`).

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
