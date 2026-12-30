# 2. oyuncunun yapabildikleri: 3. ve 4. oyuncuda durum

Sürüm 0.5.0, 28 Aralık 2026. "Geçti": oyunun içinde, sanal kontrolcünün tuşlarına basılarak denendi ve sonuç ölçüldü.
Gerçek kontrolcüyle, birden çok gerçek insanla ve Remote Play Together ile **hiçbir şey denenmedi**.

| Yetenek | P3 | P4 | Not |
|---|---|---|---|
| Doğma, sırayla karakter seçme | geçti | geçti | |
| Yürüme, nişan alma, ateş, yuvarlanma | geçti | geçti | Tuş düzeni 2. oyuncununkiyle aynı |
| Şarjör doldurma, doldurma çubuğu | geçti | geçti | Aktif doldurma denenmedi |
| Doldur uyarısı | geçti | geçti | |
| Yerden silah alma | geçti | geçti | |
| Silah değiştirme, silah seçme menüsü | geçti | geçti | |
| Silah bırakma, eşya bırakma | geçti | geçti | |
| Aktif eşya değiştirme ve kullanma | geçti | geçti | P3 kurşun derisi iksiri, P4 bomba |
| Boş mermi | geçti | geçti | |
| Silah ve eşya adı yazıları | geçti | geçti | |
| Hasar alma, göstergeye yansıması | geçti | geçti | |
| Verdiği hasarın kendi adına yazılması | geçti | geçti | |
| Haritayı açık tutma | geçti | geçti | Haritadan ışınlanma seçimi denenmedi |
| Oyunu duraklatma, menüde gezinme | geçti | geçti | |
| Kilitli odaya girince ötekilerin gelmesi | geçti | geçti | Odaya P3 girdi, P4 çekildi |
| Işınlanınca hep birlikte gitme | geçti | geçti | Işınlanan P3 idi |
| Çukura düşüp geri gelme | geçti | geçti | |
| Ölünce hayalet olma, hayaletken yürüme | geçti | geçti | |
| Sandıkla dirilme | geçti | geçti | Bir sandık bütün ölüleri diriltir |
| P1 ve P2 ölüyken koşunun sürmesi | geçti | geçti | İkisi de yaşarken denendi; tek başına kalma denenmedi |
| Boss ödülüyle dirilme | denenmedi | denenmedi | P1 ve P2'de geçti |
| Sonraki kata silahlarıyla geçme | geçti | geçti | Kat doğrudan yüklendi; asansöre binilmedi |
| Boss odasında birlikte olma | geçti | geçti | |
| Boss girişini tuşla geçme | geçti | denenmedi | |
| Dükkândan satın alma | geçti | denenmedi | Ortak para |

## Baştan 3 kişiyle oynama (sanal kontrolcüyle, geçti)
Foyer'de üç kişinin seçimi ve doğması, kapıdan yürüyerek zindana girme, kilitli odada savaşıp odayı temizleme, ikinci kata geçme. 4. oyuncunun göstergesi, adı ve silah kutusu hiçbir aşamada görünmedi; düşman canı x1.8. Kat doğrudan yüklendi, asansöre binilmedi; 3 kişiyle boss denenmedi. Sınama: `tools/sina.ps1 -Bolum uckisi`.

## Düşman gücü (oyunda ölçüldü, aynı kat)
| Oyuncu | Can çarpanı | Bullet Kin canı | Gatling Gull (boss) canı | Boss'un saniyede yiyebileceği hasar | Düşman mermisi hızı |
|---|---|---|---|---|---|
| 1 | 1 | 15 | 700 | 30 | 1 |
| 2 (oyunun kendisi) | 1.4 | 21 | 980 | 51 | 0.95 |
| 3 | 1.8 | 27 | 1260 | 57 | 0.95 |
| 4 | 2.2 | 33 | 1540 | 63 | 0.95 |

- Oyun 2 kişide canı 1.4 ile çarpar, boss'un hasar sınırını (1.4 + 2) / 2 ile büyütür, mermiyi yavaşlatır. Düşman sayısını artırmaz. Can kuralı 3 ve 4 kişiye uzatıldı; mermi daha da yavaşlatılmadı, çünkü bu oyunu kolaylaştırırdı.
- Biri kat ortasında katılır ya da çıkarsa var olan düşmanların canı da yeni sayıya uyar.
- Ganimet miktarı 2 kişiliktekiyle aynı kaldı.

## Oyun sonu (sanal kontrolcüyle, hızlandırılmış, boss'a sınama hasarı verilerek)
| Geçmiş | 4 kişi, vurulan | 3 kişi, vurulan | Ölüm halleri |
|---|---|---|---|
| Marine | P1 | denenmedi | yardımcı (P4) öldü: geçti |
| Pilot | P1, P2 | P2 | kahraman, yardımcı ve herkes öldü: geçti |
| Hunter | P3 | P1 | yardımcı (P2) öldü: geçti |
| Convict | P1, P4 | denenmedi | kahraman öldü: geçti |
| Robot | P2 | P1 | herkes öldü: geçti |
| Bullet | P1, P3, P4 | denenmedi | kahraman öldü: geçti |
| Cultist düellosu | P2; P1, P2, P3, P4 birer kez kazandı | P2; P1, P2, P3 birer kez kazandı | aynı anda iki ölüm: geçti |

- Tablodaki her koşuda bitiş sayfasına varıldı. Kazanılan geçmişlerde "geçmiş bitti" işareti vurulanın karakterine yazıldı.
- 1 kişi: Hunter. 2 kişi (P2 Cultist): Marine, Pilot ve oyunun kendi düellosu. Oyundaki gibi sürdü.
- Kurşunsuz bitiş: 4 kişiyle geçti. Quick Restart: 4 kişiyle geçti, P2 kendi karakteriyle başladı.
- Denenmedi: bossların gerçek vuruşlarla yenilmesi, normal hızda oynama, kurşunun koşu içinde yapılması, Bullet'ın perdesinden yürüyerek geçme.

## Kodda ele alındı, oyunda denenmedi
- Yerden kalp, zırh, anahtar, para ve pasif eşya alma; anahtarla sandık açma; masa devirme
- Dirilten eşyalar, klon ve Dark Souls eşyası
- İki kişinin eşyasıyla açılan sinerjiler
- Haritadan pasif eşya bırakma
- Çukurla ya da asansörle kat geçişi
- NPC ile konuşma sırası, dükkânda iki kişilik fiyatlar
- Işınlanan taklada kamera
- Oyundan çıkıp yeniden katılma

## Bilinen farklar
- Yarıda bırakılıp devam edilen kayıtta P3 ve P4 eşyasız katılır; oyun yalnız iki kişinin eşyasını saklar.
- Duraklatma ekranında ve haritada P3 ile P4'ün silah listesi görünmez.
- Cog of Battle etkisi ve haritadaki pasif eşya sırası P2, P3 ve P4 arasında ortaktır.
- Punch-Out üç ve dört kişiyle desteklenmez.
- Bitiş sayfasında Bullet'ın küçük simgesi boş görünür.
- Robot'un bitiş resmi oyunun kendi dosyasında da düz siyahtır; değiştirilmedi.
