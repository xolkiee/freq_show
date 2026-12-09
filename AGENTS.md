# Proje Bağlamı ve Geliştirme Kuralları (AGENTS.md)

## 1. Oyun Özeti, Ana Mekanik ve Demo Vizyonu
* **Tür:** 2 kişilik Local Co-op, *Enter the Gungeon* (aktif nişan alma, dodge/dash, bullet-hell) ve *Vampire Survivors* (XP toplama, seviye atlama, pasif/otomatik yetenekler, build kurma) karışımı müzik/ritim odaklı aksiyon roguelike.
* **Motor:** Unity (2D / İzometrik).
* **Ana Mekanik (Frekans & Müzik Odaklılık):** Her arena kendine özgü spesifik bir müzik parçasından oluşur; tüm hikâye ve oynanış mekaniği bu müziklere bağlıdır. Müziğin FFT frekanslarına (Sub-Bass, Kick, Hi-Hat/Tiz) göre ortam, düşman üretimi, düşman/boss saldırı zamanlamaları, yetenek güçleri ve oyun dengeleri dinamik olarak değişir.
* **Güncel Ana Hedef (Demo):** **Lobi -> Arena 1 (Şarkı Süresi Boyunca Hayatta Kalma) -> Arena 1 Boss -> Demo Zafer Ekranı** akışını sağlamlaştırmak, cilalamak ve oynanabilir demoyu tamamlamak.
* **Temel Teknik Hedef:** Modüler, kolayca yeni yetenek ve ritim etkileşimi eklenebilir, iki oyuncunun da bağımsız gelişebildiği ve birbirini kilitlemediği akıcı bir co-op oynanış.

---

## 2. Mimari ve Tamamlanan Sistemler
* **Co-op & Girdi (`PlayerInputManager`):** Klavye+Mouse ve Gamepad desteği aktif. `PlayerShooting` ateş etmeyi canlı `InputAction.IsPressed()` üzerinden kontrol eder ve oyun durduğunda (`Time.timeScale == 0` / `LevelUp` / `GameOver` / `Victory`) kilitler.
* **Lobi, Arena Müziği ve Doğal Boss Geçişi (`ArenaPortal`, `MusicManager`, `BossEncounterManager`, `GameManager`):**
  * Lobi müziği döngüde (`loop = true`) başlar; tüm aktif oyuncular portala girdiğinde Arena 1'e ışınlanır, kamera sınırları (`BoxCollider2D`) Arena 1'e kilitlenir.
  * Arena 1 müziği tek seferlik (`loop = false`) çalar ve ilerleme oranı `GameEvents.OnArenaTrackProgress(float)` ile yayınlanır.
  * **Arena 1 şarkısı bittiğinde** (`GameEvents.OnArenaTrackFinished` — eğer oyuncu o an `LevelUp` ekranındaysa seçim bitip oyuna dönüldüğü anda) **otomatik olarak Boss savaşı başlar**.
  * Özel `bossMusic` atanana kadar Boss savaşında sessizlik olmaması ve FFT sistemlerinin beslenmesi için `arena1Music` otomatik döngüye (`loop = true`) geçer; `bossMusic` atandığında doğrudan onu çalar.
  * Boss yenildiğinde `GameState.Victory` tetiklenir ve Demo Tamamlandı / Yeniden Başlat ekranı açılır.
* **FFT Ses Analizi (`AudioAnalyzer` & `GameEvents`):** Çalan müziği `BlackmanHarris` FFT penceresiyle gerçek zamanlı analiz ederek 3 ana kanalı tetikler:
  * **Sub-Bass (`20Hz - 60Hz`):** `GameEvents.OnSubIntensity(float)`
  * **Kick / Bas Gövdesi (`70Hz - 180Hz`):** `GameEvents.OnKickHit` (`includeLowKickBody` ile `60Hz-110Hz` bas gövdesi kör noktası kapatılmıştır)
  * **Hi-Hat / Tiz (`7500Hz - 10500Hz`):** `GameEvents.OnHiHatHit`
* **FFT Bağlantılı Düşman Üretimi (`EnemySpawner`) ve Ritmik Düşman Davranışları:**
  * **Küçük Sürü Düşmanı (`SwarmerAI` / `SpawmerEnemy`):** `TrebleHiHat` kanalına bağlıdır; müziğin **tiz (Hi-Hat)** vuruşlarıyla **5'li sürü** (halka/beşgen dağılımı) hâlinde doğar.
  * **Ağır Hücum Düşmanı (`ChargerAI` / `ChargerEnemy`):** `Bass` kanalına bağlıdır; müziğin **bas (Kick + Sub-Bass)** vuruşlarıyla doğar. Yerdeki kırmızı uyarı çizgisi (`LineRenderer`) Sub-Bass şiddetiyle kalınlaşıp titreşir ve uyarı süresi dolduğunda sıradaki ilk Bas/Kick darbesiyle senkron olarak oyuncuya atılır (`syncDashWithBassBeat`).
  * **Klasik / Menzilli Düşman (`RangedEchoAI` / `RangedEchoEnemy`):** `Timer` kanalında süreye bağlı doğar; daralan uyarı halkası (`telegraphRing`) kapandığında mermisini sıradaki ilk beat (`Kick` / `HiHat`) vuruşuyla ateşler (`syncShotWithBeat`).
* **Demo Boss Sistemi (`BossAI`, `BossHealth`, `BossEncounterManager`):**
  * Boss savaşı başladığında `EnemySpawner` durdurulur, sahnedeki küçük düşmanlar ve mermiler temizlenir.
  * Gelen oyuncu mermilerini algılayıp yana dodge atar, oyuncunun hızını tahmin ederek öngörülü ateş eder.
  * **FFT Boss Mekanikleri:** Sub-Bass yoğunluğunda hareket hızı `%15`'e kadar ivmelenir; belirli sayıda `OnKickHit` vuruşunda bir **360° Ritmik Frekans Halkası** (dönüşümlü açılı mermi dalgası) yayar. `%50` can altında Faz 2'ye geçerek hem normal atışlarını hem de FFT frekans halkalarını sıklaştırır.
* **Seviye Atlama (`LevelUpManager`):** Sadece hayatta olan oyuncuları işler (`"Player"` tag'i ve `!isDead`). Bir oyuncu baygın (`Downed`) veya kalıcı ölü durumdayken hayattaki diğer oyuncu seviye atlarsa yalnızca hayattaki oyuncu tekli panelden seçim yapar; baygın arkadaş uyandırıldığında sonraki seviye atlamalarda otomatik olarak tekrar 2 kişilik Co-op seçimine dönülür.
* **Co-op Bayılma ve Canlandırma Aurası (`PlayerHealth`, `PlayerReviveZone`, `GameManager`):**
  * 2 kişilik oyunda ilk düşen oyuncu direkt kalıcı ölmek yerine **Baygın (`Downed`)** durumuna geçer; cesedi yerde soluk görünür ve etrafında karakterin ~4 katı çapında (`reviveRadius = 1.6f`) bir **Canlandırma Aurası** açılır (fiziksel collider içermez, mesafe bazlı çalışır).
  * Hayattaki takım arkadaşı aura içinde durduğunda yeşil canlandırma yayı **`5` saniyede** dolar ve kan kaybı sayacı duraklar; alandan çıkıldığında canlandırma barı **`0.5x` hızda** geri azalır ve **`25` saniyelik** kan kaybı sayacı geri saymaya devam eder.
  * Süre dolarsa oyuncu kalıcı olarak ölür; zamanında uyandırılırsa `%50` can ve `2` saniyelik kısa dokunulmazlıkla oyuna döner. Düşen arkadaş ekran dışındaysa kamera kenarında yön oku görünür. İki oyuncu aynı anda düşerse doğrudan `GameOver` tetiklenir.
* **Yetenek Veri Modeli (`UpgradeData` & `UpgradeLevelData`):** `ScriptableObject` tabanlıdır. `primaryValue`, `secondaryValue`, `extraCount`, `dashInterval`, `sizeMultiplier`, `speedMultiplier`, `knockbackForce` ve `mutuallyExclusiveWith` alanlarını destekler.
* **Mermi Havuzları (`PlayerShooting`, `EnemyBulletPool`):** Object Pooling ile çalışır.
* **XP, Mıknatıs ve Gövde Collider Koruması (`ExpGem`, `PlayerExpCollector`, `EnemyHealth`):** Düşmanlar ağırlıklı `expDropTable` ile EXP düşürür. Sahnede oyuncuya göre dinamik çalışır (`basePickupRadius + UpgradeID.Magnet`). `ExpGem.PullAllGemsTo` ile global mıknatıs çekimini destekler. `PlayerExpCollector` yalnızca ana oyuncu gövdesindeki `Collider2D` (`col.IsTouching(bodyCollider)`) temas ettiğinde taş toplar; alt objelerdeki görsel veya yetenek alanları (`DamageAura`, `Shield` vb.) XP toplama alanını yanlışlıkla büyütmez.
* **Arena Collectibles (`ArenaCollectible`, `CollectibleManager`):**
  * **Mıknatıs (`CollectibleType.Magnet`):** Alındığında haritadaki tüm aktif `ExpGem`'leri yüksek hızla (`22f`) oyuncuya vakum gibi çeker.
  * **Can (`CollectibleType.Heal`):** Oyuncuya can verir (`+25` HP, `PlayerHealth.Heal`); canı tam olan oyuncu boşa harcamaz (`requireMissingHealth = true`), yaralı Co-op arkadaşına bırakır.
  * Hem **`CollectibleManager`** üzerinden arena sınırları içinde Can (`65-95 sn`, maks `3`) ve Mıknatıs (`75-110 sn`, maks `2`) için birbirinden tamamen bağımsız zamanlayıcılarla doğar, hem de **`EnemyHealth`** üzerinden düşman öldüğünde birbirinden bağımsız düşük olasılıklarla (`healDropChance = %1`, `magnetDropChance = %0.6`) düşer. Özel prefab atanmazsa otomatik `LineRenderer` ikonlarıyla (yeşil `+` ve cyan/pembe `U` mıknatıs) çalışır ve `OnKickHit` ile nabız yapar.
* **Geri Bildirim (`GameFeelManager`):** Co-op akıcılığını ve FPS'i korumak için **hitstop kullanılmaz**; sadece **screen shake** (`ShakeCamera`) kullanılır.

---

## 3. Karakterler ve Mevcut Yetenek Havuzu
Her oyuncunun en fazla **6 aktif yetenek slotu** (`maxSkillSlots = 6`) vardır.

* **Agile (Hızlı Karakter):**
  * `PiercingBullet` & `RicochetBullet` *(Çakışan çift)*
  * `FireDash` *(Dash sırasında arkada ateş izi bırakır)*
  * `DashKnives` *(Her N dash'te bir 360° bıçak fırlatır; `dashInterval` ve `extraCount` kullanır)*
  * `LightningArc` *(Düşmanlar arası sıçrayan şimşek)*
  * `MultiShot` *(Ekstra mermi atar; hasar dengelemesi için `secondaryValue` hasar çarpanı olarak kullanılır)*
* **Heavy (Ağır Karakter):**
  * `Shrapnel` & `Cannonball` *(Çakışan çift)*
  * `MagmaPool` *(Alan hasarı bırakan havuz)*
  * `GroundSmash` & `Shield` *(Çakışan çift — `Shield` her N dash'te bir aktifleşir, `dashInterval` kullanır ve yakındaki `EnemyBullet` objelerini siler)*
  * `DamageAura` *(`DamageAura.cs` / `PlayerDamageAura` ile çalışır; çocuk görsel objede fiziksel collider bulunmaz, hasarı `OverlapCircleAll` ile verir. **FFT bağlantılıdır:** Sub-Bass yoğunluğuyla gerçek hasar ve görsel yarıçapı `+%25`'e kadar genişler, `OnKickHit` vuruşlarında ses dalgası nabzı yapar)*
* **Ortak Pasif Havuz:** `MaxHealth`, `MoveSpeed`, `FireRate`, `DamageIncrease`, `Magnet`.

---

## 4. Kesin Kurallar (Kod Değiştirirken Dikkat Edilecekler)
1. **Her Oturum Başlangıcı ve Sonu:** Çalışmaya başlarken her zaman `AGENTS.md` okunarak bağlam tazelenmeli; yeni bir sistem eklendiğinde veya mevcut bir hedef tamamlandığında `AGENTS.md` güncellenmelidir.
2. **`UpgradeID` Enum Sıralaması:** Unity enum'ları indeks numarasıyla serileştirir. Mevcut `UpgradeID` değerlerinin yerini **asla değiştirme veya aradan silme**. Yeni yetenek ekleneceği zaman **her zaman en son satıra** ekle.
3. **Mermi Hasar Dengesi:** `MultiShot` alındığında tek mermi hasarı `(baseDamage + extraDamage) * secondaryValue` formülüyle hesaplanır (minimum 1).
4. **Co-op Güvenliği:** Tüm yeni yetenekler, düşman AI'ları ve etkileşimler 2 oyuncuyu desteklemeli; oyuncu öldüğünde (`isDead` veya `"Untagged"` değişimi) efektleri/hedefleri (`EnsureValidTarget`) anında temizlemelidir.
5. **Hitstop Yok:** Yeni vuruş efektleri eklerken `Time.timeScale` dondurması (hitstop) ekleme.
6. **Prefab ve Çocuk Collider Kuralı:** Oyuncuyu takip eden efektler (`Shield`, `DamageAura`) karakter prefabı altında çocuk obje olarak `SetActive` ile; yerde sabit kalan efektler (`FireTrail`, `MagmaPool`) `Instantiate` ile yönetilir. Oyuncu altındaki görsel efekt objelerine `Collider2D` eklenmemelidir (ana `Rigidbody2D` ile birleşip hitbox/trigger davranışını bozmaması için).

---

## 5. Sıradaki Hedefler (Demo Odaklı)
* **UI & Görsel Cila:** Ekranın üst kısmına Arena şarkısının ilerleyişini (Boss'a kalan süreyi) gösteren bir *Frekans / Şarkı İlerleme Barı* (`BossEncounterManager.arenaTrackProgressSlider` hazır) ve gerekirse özel Zafer ekranı tasarımı eklemek.
* **Yeni Müzikler ve İnce Denge:** Kalıcı Lobi, Arena 1 ve Boss müzikleri geldiğinde FFT eşiklerinin (`AudioAnalyzer`), düşman can/hasar/XP değerlerinin ve Boss zorluğunun 2 kişilik Co-op için dengelenmesi.
* **Demo Sonrası:** Yeni *Vampire Survivors* / *Enter the Gungeon* tarzı skiller (Orbital Blades, Homing, Otomatik Drone, Co-op Tether vb.) ve farklı müzik türlerine sahip yeni arenalar.
