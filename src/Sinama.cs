using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using Dungeonator;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace DortluYerel
{
    /// <summary>
    /// Gelistirme icin oz sinama. Yalniz BepInEx/DortluYerel/oz-sinama.txt varsa calisir ve dosyayi hemen siler.
    /// Kayitlarin KOPYASIYLA oynar; asil kayda, Steam istatistiklerine ve klavye/fareye dokunmaz.
    /// </summary>
    internal static partial class Sinama
    {
        internal static bool Acik;
        /// <summary>Sinama deneme modunu kullanir; goruntuler normal oyundaki gibi olsun diye panel gizlenir.</summary>
        internal static bool PanelGizle;
        /// <summary>Sinamadaki kisi sayisi.</summary>
        private static int Kac = 4;
        private static string _klasor;
        private static readonly Stack<IEnumerator> _isler = new Stack<IEnumerator>();
        private static float _bekle;
        private static int _resim;
        private static string _bolum = "";

        internal class El { public Vector2 Sol, Sag; public HashSet<InputControlType> Basili = new HashSet<InputControlType>(); }
        internal static readonly El[] Eller = { new El(), new El(), new El(), new El() };

        internal static void Hazirla()
        {
            _klasor = Path.Combine(Paths.BepInExRootPath, "DortluYerel");
            string isaret = Path.Combine(_klasor, "oz-sinama.txt");
            if (!File.Exists(isaret)) return;
            _bolum = File.ReadAllText(isaret).Trim();
            File.Delete(isaret);
            string kopya = Path.Combine(_klasor, "sinama-kayit");
            Directory.CreateDirectory(kopya);
            foreach (string f in Directory.GetFiles(SaveManager.SavePath))
                File.Copy(f, Path.Combine(kopya, Path.GetFileName(f)), true);
            SaveManager.SavePath = kopya;
            Acik = true;
            // Logolar ve intro yalniz sinamada atlanir; normal acilisa dokunulmaz.
            if (!_bolum.Contains("introlu")) Foyer.DoIntroSequence = false;
            Application.runInBackground = true;
            Eklenti.Gunluk.LogWarning("OZ SINAMA acik (" + _bolum + "). Kayit yolu: " + kopya);
        }

        internal static void Basla() { if (Acik) _isler.Push(Akis()); }

        /// <summary>Bir adim hata verirse o adim KALDI sayilir, sinama surer.</summary>
        internal static void Ilerle()
        {
            if (_isler.Count == 0) return;
            if (_bekle > 0f) { _bekle -= Time.unscaledDeltaTime; return; }
            IEnumerator ust = _isler.Peek();
            bool surer;
            try { surer = ust.MoveNext(); }
            catch (Exception e) { Eklenti.Gunluk.LogError("SINAMA HATA: " + e); surer = false; }
            if (!surer) { _isler.Pop(); return; }
            if (ust.Current is float) _bekle = (float)ust.Current;
            else if (ust.Current is IEnumerator) _isler.Push((IEnumerator)ust.Current);
        }

        internal static void Doldur(SanalCihaz d)
        {
            El e = Eller[d.Oyuncu];
            d.Cubuk(true, e.Sol);
            d.Cubuk(false, e.Sag);
            d.Dugmeler(e.Basili);
        }

        // ---------- Yardimcilar ----------

        private static void Yaz(string ad, int id, bool gecti, string ek)
        {
            Eklenti.Gunluk.LogMessage("SINAMA " + (gecti ? "GECTI" : "KALDI") + " | P" + (id + 1) + " | " + ad + (ek.Length > 0 ? " | " + ek : ""));
        }

        private static void Resim(string ad)
        {
            string f = Path.Combine(_klasor, "s" + (_resim++).ToString("00") + "-" + ad + ".png");
            ScreenCapture.CaptureScreenshot(f);
            Eklenti.Gunluk.LogInfo("SINAMA resim: " + Path.GetFileName(f));
        }

        private static IEnumerator Bas(int id, float sure, params InputControlType[] t)
        {
            foreach (InputControlType x in t) Eller[id].Basili.Add(x);
            yield return sure;
            foreach (InputControlType x in t) Eller[id].Basili.Remove(x);
            yield return 0.12f;
        }

        private static InputControlType T(int id, GungeonActions.GungeonActionType is_, InputControlType yoksa) { return SanalCihaz.Tus(id, is_, yoksa); }
        private static InputControlType Ates(int id) { return T(id, GungeonActions.GungeonActionType.Shoot, InputControlType.RightBumper); }

        private static PlayerController P(int id) { return Oyuncular.Bul(id); }
        private static void Birak() { foreach (El e in Eller) { e.Sol = e.Sag = Vector2.zero; e.Basili.Clear(); } }

        private static IEnumerator Bekle(Func<bool> kosul, float enCok)
        {
            float son = Time.realtimeSinceStartup + enCok;
            while (!kosul() && Time.realtimeSinceStartup < son) yield return null;
        }

        private static bool KosuBitti()
        {
            return GameManager.Instance.IsPaused || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "GameOver";
        }

        private static bool Oynanir()
        {
            GameManager g = GameManager.Instance;
            return !g.IsLoadingLevel && !Dungeon.IsGenerating && g.PrimaryPlayer != null && !g.IsFoyer
                && g.PrimaryPlayer.CurrentRoom != null && g.PrimaryPlayer.CurrentInputState == PlayerInputState.AllInput;
        }

        // ---------- Akis ----------

        private static IEnumerator Akis()
        {
            yield return Bekle(() => GameManager.HasInstance && Foyer.DoMainMenu && Foyer.Instance != null
                && UnityEngine.Object.FindObjectOfType<MainMenuFoyerController>() != null && !GameManager.Instance.IsLoadingLevel, 120f);
            yield return Bekle(() => !Foyer.DoIntroSequence, 200f);
            Eklenti.Gunluk.LogMessage("SINAMA ana menu " + Time.realtimeSinceStartup.ToString("0.0") + " sn'de hazir");
            yield return 1f;
            if (_bolum.StartsWith("son")) { yield return SonAkisi(); Birak(); Eklenti.Gunluk.LogMessage("SINAMA BITTI"); yield break; }
            if (_bolum.Contains("acilis")) { Resim("ana-menu"); yield return 0.5f; Eklenti.Gunluk.LogMessage("SINAMA BITTI"); yield break; }
            AccessTools.PropertySetter(typeof(InputManager), "SuspendInBackground").Invoke(null, new object[] { false });
            Eklenti.KlavyeOyuncusu.ConfigFile.SaveOnConfigSet = false;
            Eklenti.KlavyeOyuncusu.Value = 0;
            GameManager gm = GameManager.Instance;
            gm.CurrentGameType = GameManager.GameType.SINGLE_PLAYER;
            AccessTools.Method(typeof(MainMenuFoyerController), "NewGameInternal")
                .Invoke(UnityEngine.Object.FindObjectOfType<MainMenuFoyerController>(), null);
            yield return 4f;
            FoyerCharacterSelectFlag sec = null;
            foreach (FoyerCharacterSelectFlag f in UnityEngine.Object.FindObjectsOfType<FoyerCharacterSelectFlag>())
                if (f.CharacterPrefabPath.EndsWith("PlayerMarine")) sec = f;
            if (_bolum.Contains("portre")) yield return OyununKarti();
            Foyer.Instance.StartCoroutine(Foyer.Instance.OnSelectedCharacter(0f, sec));
            yield return Bekle(() => gm.PrimaryPlayer != null && !gm.IsSelectingCharacter, 15f);
            yield return 2f;

            if (_bolum.Contains("tekkisi"))
            {
                yield return Zindana();
                yield return Olc(1);
                Eklenti.Gunluk.LogMessage("SINAMA BITTI");
                yield break;
            }
            if (_bolum.Contains("klavyesiz")) { yield return SinamaKol.Calis(Yaz, Bekle); Eklenti.Gunluk.LogMessage("SINAMA BITTI"); yield break; }
            PanelGizle = true;
            // Dogma ve secim: gercek yoldan, sanal kontrolculerin D-pad ve A tusuyla.
            Sanal.Ac();
            Eklenti.Ornek.StartCoroutine(Oyuncular.CoopBaslat());
            yield return Bekle(() => Secim.Secen == 1, 8f);
            yield return 0.6f;
            Resim("secim-P2");
            Yaz("secim ekrani", 1, SecimEkrani.Gorunur && SecimEkrani.Eksik.Length == 0, SecimEkrani.Eksik);
            if (_bolum.Contains("portre"))
            {
                yield return Uzerine(1, "PlayerGuide");
                for (int i = 0; i < 6; i++) { yield return 0.5f; PortreYaz("bizim"); Resim("bizim-" + i); }
                Eklenti.Gunluk.LogMessage("SINAMA BITTI");
                yield break;
            }
            if (_bolum.Contains("uckisi")) { yield return UcKisi(); Birak(); Eklenti.Gunluk.LogMessage("SINAMA BITTI"); yield break; }
            // Alinmis karakter (P1'in Marine'i): soluk cikmali, secilememeli.
            yield return Uzerine(1, "PlayerMarine");
            Resim("secim-alinmis");
            yield return Bas(1, 0.1f, InputControlType.Action1);
            yield return 0.3f;
            Yaz("alinmis karakter secilememeli", 1, Secim.Secen == 1 && Secim.Uyari.Length > 0, Secim.Uyari);
            Resim("secim-uyari");
            yield return Sec(1, "PlayerGuide");
            Secim.Ekle(2);
            yield return 0.4f;
            Resim("secim-P3-P4-bos");
            Secim.Ekle(3);
            foreach (string yol in Secim.Yollar().ToArray())
            {
                yield return Uzerine(2, yol);
                yield return 0.3f;
                Resim("secim-" + yol);
                Yaz("kart " + yol, 2, SecimEkrani.Eksik.Length == 0, SecimEkrani.Eksik);
            }
            yield return Sec(2, "PlayerRogue");
            yield return 0.3f;
            Resim("secim-P4");
            if (_bolum.Contains("secim")) { PanelGizle = false; yield return 0.2f; Resim("deneme-paneli"); PanelGizle = true; }
            yield return Bas(3, 0.1f, InputControlType.Action2);
            yield return 0.3f;
            Yaz("B ile vazgecme", 3, Secim.Secen < 0 && P(3) == null && !SecimEkrani.Gorunur, "");
            Secim.Ekle(3);
            yield return Sec(3, "PlayerConvict");
            Yaz("secim bitince ekran kapanir", 3, !SecimEkrani.Gorunur, "");
            yield return 1f;
            for (int id = 1; id < 4; id++) Yaz("dogma ve karakter secimi", id, P(id) != null, P(id) != null ? P(id).name : "yok");
            Resim("foyer");
            if (_bolum == "secim") { Eklenti.Gunluk.LogMessage("SINAMA BITTI"); yield break; }
            yield return Yurume("Foyer'de yurume");

            yield return Zindana();
            for (int id = 1; id < 4; id++) Yaz("zindana gecis", id, P(id) != null && P(id).CurrentRoom != null, "");
            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = true;
            Resim("zindan");

            for (int id = 0; id < 4; id++)
                Eklenti.Gunluk.LogInfo("SINAMA tuslar O" + (id + 1) + ": ates " + Ates(id) + ", esya " + T(id, GungeonActions.GungeonActionType.UseItem, InputControlType.None)
                    + ", yuvarlan " + T(id, GungeonActions.GungeonActionType.DodgeRoll, InputControlType.None) + ", harita " + T(id, GungeonActions.GungeonActionType.Map, InputControlType.None));
            if (_bolum.Length == 0 || _bolum.Contains("uyari"))
            {
                // Dordu de ayni noktada: etiket ve uyarilar binismemeli.
                foreach (PlayerController p in gm.AllPlayers) { p.WarpToPoint(P(0).transform.position); p.CurrentGun.ClipShotsRemaining = 0; }
                for (int i = 0; i < 3; i++) { yield return 0.03f; Resim("parlama-" + i); }
                for (int i = 0; i < 3; i++) { yield return 0.55f; Resim("uyari-" + i); }
                for (int id = 0; id < 4; id++) yield return Bas(id, 0.1f, InputControlType.Action3);
                Resim("dolarken");
                yield return 2.5f;
                for (int id = 0; id < 4; id++) { Eller[id].Sag = Vector2.up; Eller[id].Basili.Add(Ates(id)); }
                for (int i = 0; i < 4; i++) { yield return 0.04f; Resim("atis-" + i); }
                Birak();
                yield return 0.3f;
            }
            if (_bolum.Length == 0 || _bolum.Contains("olcek")) yield return Olcek();
            if (_bolum.Length == 0 || _bolum.Contains("olum")) yield return Olum();
            if (_bolum.Length == 0 || _bolum.Contains("savas")) yield return Savas();
            if (_bolum.Length == 0 || _bolum.Contains("temel")) yield return Temel();
            if (_bolum.Length == 0 || _bolum.Contains("harita")) yield return HaritaVeMenu();
            if (_bolum.Length == 0 || _bolum.Contains("kat")) yield return Kat();
            if (_bolum.Length == 0 || _bolum.Contains("boss")) yield return Boss();
            Birak();
            Eklenti.Gunluk.LogMessage("SINAMA BITTI");
        }

        private static IEnumerator Zindana()
        {
            GameManager gm = GameManager.Instance;
            foreach (FoyerGungeonDoor k in UnityEngine.Object.FindObjectsOfType<FoyerGungeonDoor>())
            {
                if (k.LoadsCustomLevel || k.ReturnToFoyerFromTutorial || k.southernDoor) continue;
                k.StartCoroutine((IEnumerator)AccessTools.Method(typeof(FoyerGungeonDoor), "HandleLoading").Invoke(k, new object[] { gm.PrimaryPlayer }));
                break;
            }
            yield return Bekle(() => Oynanir(), 90f);
            yield return 6f;
        }

        // ---------- Dusman gucu ----------

        private const string Kursuncu = "01972dee89fc4404a5c408d50007dad5", Marti = "ec6b674e0acd4553b47ee94493d66422";

        private static AIActor Uret(string guid)
        {
            RoomHandler oda = P(0).CurrentRoom;
            AIActor a = AIActor.Spawn(EnemyDatabase.GetOrLoadByGuid(guid), oda.GetCenteredVisibleClearSpot(3, 3), oda, false, AIActor.AwakenAnimationType.Default, false);
            if (a.behaviorSpeculator) a.behaviorSpeculator.enabled = false;
            return a;
        }

        /// <summary>Ayni katta ayni dusman ve ayni boss, su anki kisi sayisiyla.</summary>
        private static IEnumerator Olc(int kisi)
        {
            foreach (string g in new[] { Kursuncu, Marti })
            {
                AIActor a = Uret(g);
                yield return 0.15f;
                Projectile.UpdateEnemyBulletSpeedMultiplier();
                Eklenti.Gunluk.LogMessage("SINAMA OLCUM | " + kisi + " kisi (sayilan " + Zorluk.Kisi + ") | " + a.name + " | can " + a.healthHaver.GetMaxHealth().ToString("0.##")
                    + " | kalip " + EnemyDatabase.GetOrLoadByGuid(g).healthHaver.GetMaxHealth().ToString("0.##") + " | boss saniye siniri " + ((float)BossSiniri.Alan.GetValue(a.healthHaver)).ToString("0.##")
                    + " | mermi hizi " + Projectile.EnemyBulletSpeedMultiplier.ToString("0.###"));
                if (g == Kursuncu)
                {
                    // Can yalniz yazida kalmasin: ayni vurusla kac vurusta oluyor.
                    a.healthHaver.IsVulnerable = true;
                    int n = 0;
                    while (a && a.healthHaver.IsAlive && n < 200) { a.healthHaver.ApplyDamage(1f, Vector2.zero, "sinama", CoreDamageTypes.None, DamageCategory.Unstoppable, true); n++; }
                    Eklenti.Gunluk.LogMessage("SINAMA OLCUM | " + kisi + " kisi | 1 hasarlik vurusla olme: " + n + " vurus");
                }
                else UnityEngine.Object.Destroy(a.gameObject);
                yield return 0.2f;
            }
        }

        private static IEnumerator Olcek()
        {
            foreach (PlayerController p in GameManager.Instance.AllPlayers) p.healthHaver.IsVulnerable = false;
            // Kat kurulurken yerlesmis dusmanlar da 4 kisilik mi?
            int bakilan = 0, dogru = 0;
            foreach (AIActor a in StaticReferenceManager.AllEnemies)
            {
                if (!a || a.EnemyGuid != Kursuncu || a.IsBlackPhantom) continue;
                bakilan++;
                if (Mathf.Abs(a.healthHaver.GetMaxHealth() / EnemyDatabase.GetOrLoadByGuid(Kursuncu).healthHaver.GetMaxHealth() - Zorluk.Can(4)) < 0.02f) dogru++;
            }
            Yaz("kattaki hazir dusmanlar 4 kisilik", 3, bakilan == dogru, dogru + "/" + bakilan + " Kursuncu");
            yield return Olc(4);
            // Oyundan cikan olunca var olan dusman da zayiflar, geri gelince guclenir.
            AIActor d = Uret(Kursuncu);
            yield return 0.15f;
            float dort = d.healthHaver.GetMaxHealth();
            Oyuncular.SonuncuyuCikar();
            yield return 0.5f;
            Yaz("P4 cikinca dusman 3 kisilige iner", 3, Mathf.Abs(d.healthHaver.GetMaxHealth() / dort - Zorluk.Can(3) / Zorluk.Can(4)) < 0.01f, dort + " -> " + d.healthHaver.GetMaxHealth());
            yield return Olc(3);
            Oyuncular.SonuncuyuCikar();
            yield return 0.5f;
            yield return Olc(2);
            UnityEngine.Object.Destroy(d.gameObject);
            foreach (string yol in new[] { "PlayerRogue", "PlayerConvict" })
            {
                int id = yol == "PlayerRogue" ? 2 : 3;
                Secim.Ekle(id);
                yield return 0.5f;
                if (id == 2) Resim("zindanda-secim");
                yield return Sec(id, yol);
                yield return 1.5f;
                Yaz("zindanda yeniden katilma", id, P(id) != null, "");
            }
            Yaz("yeniden katilinca 4 kisilik", 3, Zorluk.Kisi == 4, "");
            foreach (PlayerController p in GameManager.Instance.AllPlayers) p.healthHaver.IsVulnerable = true;
        }

        /// <summary>Oyunun kendi Foyer kartini acar: bizim ekrandaki portreyle karsilastirmak icin.</summary>
        private static IEnumerator OyununKarti()
        {
            foreach (FoyerCharacterSelectFlag f in UnityEngine.Object.FindObjectsOfType<FoyerCharacterSelectFlag>())
                if (f.CharacterPrefabPath.EndsWith("PlayerBullet")) { f.CreateOverheadElement(); break; }
            for (int i = 0; i < 8; i++) { yield return 0.5f; PortreYaz("oyun"); Resim("oyun-" + i); }
        }

        private static void PortreYaz(string kim)
        {
            foreach (CharacterSelectFacecardIdleDoer d in UnityEngine.Object.FindObjectsOfType<CharacterSelectFacecardIdleDoer>())
            {
                if (!d.coreIdleAnimation.Contains("bullet")) continue;
                Material m = d.sprite.renderer.sharedMaterial;
                Eklenti.Gunluk.LogMessage("SINAMA PORTRE | " + kim + " | " + d.sprite.GetCurrentSpriteDef().name + " | klip " + (d.spriteAnimator.CurrentClip != null ? d.spriteAnimator.CurrentClip.name : "-")
                    + " | idle " + d.coreIdleAnimation + " coklu " + d.usesMultipleIdleAnimations + " " + (d.multipleIdleAnimations != null ? string.Join(",", d.multipleIdleAnimations) : "")
                    + " | renk " + d.sprite.color + " | " + m.shader.name + " / " + (m.mainTexture ? m.mainTexture.name : "-"));
            }
        }

        // ---------- Bastan uc kisi ----------

        private static void DortYok(string nerede)
        {
            string iz = Hud.Izler(3);
            Yaz("4. yer yok: " + nerede, 3, iz.Length == 0 && P(3) == null && GameManager.Instance.AllPlayers.Length == 3 && Zorluk.Kisi == 3,
                "iz [" + iz + "], oyuncu " + GameManager.Instance.AllPlayers.Length);
        }

        private static IEnumerator UcKisi()
        {
            Kac = 3;
            GameManager gm = GameManager.Instance;
            yield return Sec(1, "PlayerGuide");
            Secim.Ekle(2);
            yield return 0.4f;
            Resim("uc-secim");
            yield return Sec(2, "PlayerRogue");
            yield return 1f;
            for (int id = 1; id < 3; id++) Yaz("dogma ve karakter secimi", id, P(id) != null, P(id) != null ? P(id).name : "yok");
            Yaz("secim ekrani 4. kisiyi beklemez", 2, !SecimEkrani.Gorunur && Secim.Secen < 0, "");
            DortYok("Foyer");
            Resim("uc-foyer");
            yield return Yurume("Foyer'de yurume");

            // Kapi: P1 kapinin onune konur, iceri cubukla yurur.
            FoyerGungeonDoor kapi = null;
            foreach (FoyerGungeonDoor k in UnityEngine.Object.FindObjectsOfType<FoyerGungeonDoor>())
                if (!k.LoadsCustomLevel && !k.ReturnToFoyerFromTutorial && !k.southernDoor && !k.LoadsCharacterSelect) kapi = k;
            for (int id = 0; id < 3; id++) P(id).WarpToPoint(kapi.specRigidbody.UnitBottomCenter + new Vector2(0f, -3f - id));
            yield return 1f;
            Resim("uc-kapi");
            var girdi = AccessTools.Field(typeof(FoyerGungeonDoor), "m_triggered");
            bool once = (bool)girdi.GetValue(kapi);
            for (int id = 0; id < 3; id++) Eller[id].Sol = Vector2.up;
            yield return Bekle(() => !kapi || (bool)girdi.GetValue(kapi), 8f);
            bool gecti = !once && (!kapi || (bool)girdi.GetValue(kapi));
            Yaz("kapidan yuruyerek girme", 0, gecti, "");
            yield return 0.6f;
            Birak();
            if (!gecti) yield break;
            yield return Bekle(() => Oynanir(), 90f);
            yield return 6f;
            for (int id = 0; id < 3; id++) Yaz("zindana gecis", id, P(id) != null && P(id).CurrentRoom != null, P(id) != null ? P(id).name : "yok");
            DortYok("zindan");
            Resim("uc-zindan");
            yield return Yurume("zindanda yurume");

            // Savas: once P3 girer; herkes ates eder, dusmanlar vurusla olur.
            RoomHandler oda = Dusmanli();
            if (oda == null) { Yaz("savas odasi", 2, false, "uygun oda yok"); yield break; }
            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = false;
            P(2).WarpToPoint(oda.GetCenteredVisibleClearSpot(2, 2).ToCenterVector2());
            yield return 3.5f;
            for (int id = 0; id < 3; id++) Yaz("kilitli odada birlikte olma", id, P(id).CurrentRoom == oda, "kilitli " + oda.IsSealed);
            foreach (AIActor a in oda.GetActiveEnemies(RoomHandler.ActiveEnemyType.All))
                if (a && !a.IsBlackPhantom && EnemyDatabase.GetOrLoadByGuid(a.EnemyGuid) != null)
                    Eklenti.Gunluk.LogMessage("SINAMA OLCUM | 3 kisi | " + a.name + " can " + a.healthHaver.GetMaxHealth() + " / kalip " + EnemyDatabase.GetOrLoadByGuid(a.EnemyGuid).healthHaver.GetMaxHealth());
            var hasar = new float[3];
            var isler = new Action<PlayerController, float>[3];
            for (int id = 0; id < 3; id++) { int i = id; isler[id] = (p, d) => hasar[i] += d; P(id).OnDealtDamage += isler[id]; }
            Sanal.Otomatik = true;
            for (int i = 0; i < 3; i++)
            {
                yield return 4f;
                Resim("uc-savas-" + i);
                string iz = Hud.Izler(3);
                Yaz("4. yer yok: savas " + i, 3, iz.Length == 0, "iz [" + iz + "]");
            }
            yield return Bekle(() => !oda.IsSealed, 20f);
            Sanal.Otomatik = false;
            Birak();
            for (int id = 0; id < 3; id++) P(id).OnDealtDamage -= isler[id];
            Eklenti.Gunluk.LogMessage("SINAMA OLCUM | savasta verilen hasar: P1 " + hasar[0] + ", P2 " + hasar[1] + ", P3 " + hasar[2]);
            Yaz("odayi ateslerle temizleme", 0, !oda.IsSealed, "");
            if (oda.IsSealed)
            {
                oda.ClearReinforcementLayers();
                foreach (AIActor a in oda.GetActiveEnemies(RoomHandler.ActiveEnemyType.All).ToArray())
                    if (a) a.healthHaver.ApplyDamage(100000f, Vector2.zero, P(2).ActorName, CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                yield return 3f;
                Yaz("oda temizlenince kilit acilma", 0, !oda.IsSealed, "yardimla");
            }

            yield return Kat();
            DortYok("ikinci kat");
            Resim("uc-ikinci-kat");
        }

        private static IEnumerator Uzerine(int id, string yol)
        {
            yield return Bekle(() => Secim.Secen == id && Cihazlar.Sahip(id) != null, 5f);
            for (int i = 0; i < 12 && Secim.SecilenYol != yol; i++) yield return Bas(id, 0.08f, InputControlType.DPadRight);
        }

        private static IEnumerator Sec(int id, string yol)
        {
            yield return Uzerine(id, yol);
            yield return Bas(id, 0.1f, InputControlType.Action1);
            yield return 0.8f;
        }

        private static IEnumerator Yurume(string ad)
        {
            // Bir yonde duvar olabilir: dort yone de kisa kisa gider, en uzunu sayilir.
            var yol = new float[4];
            foreach (Vector2 yon in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
            {
                var once = new Vector2[4];
                for (int id = 0; id < Kac; id++) { once[id] = P(id).CenterPosition; Eller[id].Sol = yon; }
                yield return 0.35f;
                for (int id = 0; id < Kac; id++) yol[id] = Mathf.Max(yol[id], Vector2.Distance(once[id], P(id).CenterPosition));
            }
            Birak();
            for (int id = 1; id < Kac; id++) Yaz(ad, id, yol[id] > 0.5f, yol[id].ToString("0.0") + " birim");
        }

        private static IEnumerator Temel()
        {
            GameManager gm = GameManager.Instance;
            yield return Yurume("yurume");

            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                Eller[id].Sag = Vector2.up;
                yield return 0.3f;
                Yaz("nisan alma", id, Mathf.Abs(Mathf.DeltaAngle(p.CurrentGun.CurrentAngle, 90f)) < 25f, "aci " + p.CurrentGun.CurrentAngle.ToString("0"));
                int m = p.CurrentGun.ClipShotsRemaining;
                yield return Bas(id, 0.15f, Ates(id));
                Yaz("ates etme", id, p.CurrentGun.ClipShotsRemaining < m, m + " -> " + p.CurrentGun.ClipShotsRemaining);
                // Doldurma cubugu: X.
                yield return Bas(id, 0.1f, InputControlType.Action3);
                bool dolum = p.CurrentGun.IsReloading;
                if (id == 3) Resim("doldurma-cubugu");
                yield return Bekle(() => !p.CurrentGun.IsReloading, 4f);
                Yaz("sarjor doldurma", id, dolum && p.CurrentGun.ClipShotsRemaining == p.CurrentGun.ClipCapacity, "");
                Eller[id].Sol = Vector2.right;
                yield return Bas(id, 0.08f, T(id, GungeonActions.GungeonActionType.DodgeRoll, InputControlType.LeftBumper));
                Yaz("yuvarlanma", id, p.IsDodgeRolling, "");
                Eller[id].Sol = Vector2.zero;
                yield return 0.8f;
            }

            // Bos sarjor: herkeste doldur uyarisi.
            for (int id = 0; id < 4; id++) { Eller[id].Sag = Vector2.up; }
            foreach (PlayerController p in gm.AllPlayers) p.CurrentGun.ClipShotsRemaining = 0;
            yield return 0.6f;
            Resim("doldur-uyarisi");
            for (int id = 2; id < 4; id++) Yaz("doldur uyarisi", id, Hud.UyariAcik(id), "sarjor " + P(id).CurrentGun.ClipShotsRemaining);
            for (int id = 0; id < 4; id++) yield return Bas(id, 0.1f, InputControlType.Action3);
            yield return 2.5f;

            // Yerden alma: A tusu.
            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                int n = p.inventory.AllGuns.Count;
                DebrisObject yerde = LootEngine.SpawnItem(PickupObjectDatabase.GetById(15).gameObject, p.CenterPosition, Vector2.down, 0f);
                yield return 1.2f;
                p.WarpToPoint(yerde.GetComponentInChildren<tk2dBaseSprite>().WorldCenter);
                yield return 0.3f;
                yield return Bas(id, 0.12f, InputControlType.Action1);
                yield return 0.5f;
                Yaz("yerden silah alma", id, p.inventory.AllGuns.Count > n, n + " -> " + p.inventory.AllGuns.Count);
                yield return 0.3f;
            }
            for (int id = 0; id < 4; id++)
            {
                foreach (int s in new[] { 51, 38, 15 })
                {
                    var g = PickupObjectDatabase.GetById(s) as Gun;
                    if (g != null && !P(id).HasGun(s)) LootEngine.TryGiveGunToPlayer(g.gameObject, P(id));
                }
                P(id).ownerlessStatModifiers.Add(new StatModifier { statToBoost = PlayerStats.StatType.AdditionalItemCapacity, amount = 2f, modifyType = StatModifier.ModifyMethod.ADDITIVE });
                P(id).stats.RecalculateStats(P(id));
                foreach (int e in new[] { 64, 108 }) LootEngine.TryGivePrefabToPlayer(PickupObjectDatabase.GetById(e).gameObject, P(id));
            }
            yield return 2f;
            Resim("dolu-envanter");

            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                Gun g = p.CurrentGun;
                yield return Bas(id, 0.1f, InputControlType.DPadLeft);
                yield return 0.2f;
                Yaz("silah degistirme", id, p.CurrentGun != g, p.CurrentGun.name);
                if (id > 1) Yaz("silah adi yazisi", id, Hud.AdAcik(id, true), "");
            }
            Resim("silah-adlari");
            yield return 3f;
            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                PlayerItem e = p.CurrentItem;
                yield return Bas(id, 0.1f, InputControlType.DPadUp);
                yield return 0.2f;
                Yaz("esya degistirme", id, p.CurrentItem != e, "esya sayisi " + p.activeItems.Count);
                if (id > 1) Yaz("esya adi yazisi", id, Hud.AdAcik(id, false), "");
            }
            Resim("esya-adlari");
            yield return 3f;

            // Silah secme menusu: Y basili, D-pad ile sec, birak.
            for (int id = 0; id < 4; id++)
            {
                PlayerController p = P(id);
                Gun g = p.CurrentGun;
                Eller[id].Basili.Add(InputControlType.Action4);
                yield return 0.7f;
                Resim("silah-menusu-O" + (id + 1));
                bool acildi = GameUIRoot.Instance.MetalGearActive;
                yield return Bas(id, 0.1f, InputControlType.DPadRight);
                yield return 0.4f;
                Eller[id].Basili.Remove(InputControlType.Action4);
                yield return 1f;
                Yaz("silah secme menusu", id, acildi && p.CurrentGun != g && !GameUIRoot.Instance.MetalGearActive, (acildi ? "acildi, " : "acilmadi, ") + p.CurrentGun.name);
            }
            Resim("menuden-sonra");

            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                int n = p.inventory.AllGuns.Count, m = p.activeItems.Count, b = p.Blanks;
                yield return Bas(id, 0.8f, InputControlType.DPadDown);
                Yaz("silah birakma", id, p.inventory.AllGuns.Count == n - 1, n + " -> " + p.inventory.AllGuns.Count);
                PlayerItem kullan = p.CurrentItem;
                int kalan = kullan ? kullan.numberOfUses : 0;
                yield return Bas(id, 0.12f, T(id, GungeonActions.GungeonActionType.UseItem, InputControlType.RightTrigger));
                yield return 0.4f;
                Yaz("aktif esya kullanma", id, kullan && (kullan.IsOnCooldown || kullan.IsActive || kullan.numberOfUses < kalan || !p.activeItems.Contains(kullan)), kullan ? kullan.name : "esya yok");
                if (id == 2) Resim("esya-kullanildi");
                yield return 1.5f;
                m = p.activeItems.Count;
                yield return Bas(id, 0.8f, InputControlType.DPadUp);
                Yaz("esya birakma", id, p.activeItems.Count == m - 1, m + " -> " + p.activeItems.Count);
                p.Blanks = Mathf.Max(b, 2);
                b = p.Blanks;
                yield return Bas(id, 0.12f, InputControlType.LeftStickButton, InputControlType.RightStickButton);
                yield return 0.5f;
                Yaz("bos mermi", id, p.Blanks == b - 1, b + " -> " + p.Blanks);
                yield return 1.5f;
            }

            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                p.healthHaver.IsVulnerable = true;
                float c = p.healthHaver.GetCurrentHealth() + p.healthHaver.Armor;
                p.healthHaver.ApplyDamage(0.5f, Vector2.zero, "sinama", CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                yield return 0.2f;
                Yaz("hasar alma", id, p.healthHaver.GetCurrentHealth() + p.healthHaver.Armor < c, c + " -> " + (p.healthHaver.GetCurrentHealth() + p.healthHaver.Armor));
            }
            // En kalabalik hal: cok kalp ve zirh.
            foreach (PlayerController p in gm.AllPlayers)
            {
                var ek = new StatModifier { statToBoost = PlayerStats.StatType.Health, amount = 9f, modifyType = StatModifier.ModifyMethod.ADDITIVE };
                p.ownerlessStatModifiers.Add(ek);
                p.stats.RecalculateStats(p);
                p.healthHaver.FullHeal();
                p.healthHaver.Armor += 3f;
                p.Blanks = 5;
            }
            yield return 1.5f;
            Resim("cok-kalp");
        }

        private static IEnumerator HaritaVeMenu()
        {
            for (int id = 1; id < 4; id++)
            {
                Eller[id].Basili.Add(T(id, GungeonActions.GungeonActionType.Map, InputControlType.LeftTrigger));
                yield return 0.8f;
                bool acik = Minimap.Instance.IsFullscreen;
                if (id == 2) Resim("harita");
                Eller[id].Basili.Remove(T(id, GungeonActions.GungeonActionType.Map, InputControlType.LeftTrigger));
                yield return 0.5f;
                Yaz("haritayi acik tutma", id, acik && !Minimap.Instance.IsFullscreen, acik ? "" : "acilmadi");
            }
            for (int id = 1; id < 4; id++)
            {
                yield return Bas(id, 0.1f, InputControlType.Start);
                yield return 0.7f;
                bool durdu = GameManager.Instance.IsPaused;
                dfControl once = dfGUIManager.ActiveControl;
                yield return Bas(id, 0.1f, InputControlType.DPadDown);
                yield return 0.2f;
                dfControl sonra = dfGUIManager.ActiveControl;
                if (id == 3) Resim("duraklatma");
                Yaz("oyunu duraklatma", id, durdu, "");
                Yaz("menude gezme", id, once != sonra, (once ? once.name : "yok") + " -> " + (sonra ? sonra.name : "yok"));
                yield return Bas(id, 0.1f, InputControlType.Start);
                yield return 0.8f;
                Yaz("oyuna donme", id, !GameManager.Instance.IsPaused, "");
                if (GameManager.Instance.IsPaused) GameManager.Instance.Unpause();
                yield return 0.5f;
            }
        }

        private static RoomHandler Dusmanli()
        {
            foreach (RoomHandler r in GameManager.Instance.Dungeon.data.rooms)
                if (r.visibility == RoomHandler.VisibilityStatus.OBSCURED && r.area.PrototypeRoomCategory == PrototypeDungeonRoom.RoomCategory.NORMAL
                    && r.HasActiveEnemies(RoomHandler.ActiveEnemyType.RoomClear) && r.GetActiveEnemies(RoomHandler.ActiveEnemyType.RoomClear).Count > 2) return r;
            return null;
        }

        private static IEnumerator Savas()
        {
            RoomHandler oda = Dusmanli();
            if (oda == null) { Yaz("savas odasi", 2, false, "uygun oda yok"); yield break; }
            // Yalniz O3 iceri girer; digerleri kilitli odaya cekilmeli.
            IntVector2 yer = oda.GetCenteredVisibleClearSpot(2, 2);
            P(2).WarpToPoint(yer.ToCenterVector2());
            yield return 3.5f;
            for (int id = 0; id < 4; id++)
                if (id != 2) Yaz("P3 kilitli odaya girince yanina gelme", id, P(id).CurrentRoom == oda, "kilitli " + oda.IsSealed);
            foreach (PlayerController p in GameManager.Instance.AllPlayers) p.healthHaver.IsVulnerable = false;
            yield return 1f;
            var hasar = new float[4];
            var isler = new Action<PlayerController, float>[4];
            for (int id = 0; id < 4; id++) { int i = id; isler[id] = (p, d) => hasar[i] += d; P(id).OnDealtDamage += isler[id]; }
            for (int id = 2; id < 4; id++)
            {
                List<AIActor> l = oda.GetActiveEnemies(RoomHandler.ActiveEnemyType.All);
                AIActor h = l == null ? null : l.Find(a => a && a.healthHaver.IsAlive && a.HasBeenEngaged);
                if (h == null) { Yaz("hasar kendi adina", id, false, "dusman kalmadi"); continue; }
                float o2 = hasar[1], ben = hasar[id];
                h.healthHaver.ApplyDamage(1f, Vector2.zero, P(id).ActorName);
                yield return 0.2f;
                Yaz("verdigi hasar kendi adina yazilma", id, hasar[id] > ben && hasar[1] == o2, "kendi " + (hasar[id] - ben) + ", O2 " + (hasar[1] - o2));
            }
            for (int id = 0; id < 4; id++) P(id).OnDealtDamage -= isler[id];

            Sanal.Otomatik = true;
            yield return 4f;
            Resim("savas-1");
            yield return 5f;
            Resim("savas-2");
            Sanal.Otomatik = false;
            Birak();
            oda.ClearReinforcementLayers();
            List<AIActor> kalan = oda.GetActiveEnemies(RoomHandler.ActiveEnemyType.All);
            if (kalan != null) foreach (AIActor a in kalan.ToArray()) if (a) a.healthHaver.ApplyDamage(100000f, Vector2.zero, P(3).ActorName, CoreDamageTypes.None, DamageCategory.Unstoppable, true);
            yield return 3f;
            Yaz("oda temizlenince kilit acilma", 3, !oda.IsSealed, "");

            // Isinlanma: O3 isinlaninca herkes.
            Vector2 hedef = GameManager.Instance.Dungeon.data.Entrance.GetCenteredVisibleClearSpot(3, 3).ToCenterVector2();
            P(2).TeleportToPoint(hedef, true);
            yield return 4f;
            for (int id = 0; id < 4; id++) Yaz("P3 isinlaninca birlikte gitme", id, Vector2.Distance(P(id).CenterPosition, hedef) < 5f, "");

            // Cukur: dusup geri gelme.
            for (int id = 2; id < 4; id++)
            {
                PlayerController p = P(id);
                p.healthHaver.IsVulnerable = true;
                p.ForceFall();
                yield return 0.2f;
                bool dustu = p.IsFalling;
                yield return 4f;
                Yaz("cukura dusup donme", id, dustu && !p.IsFalling && p.CurrentInputState == PlayerInputState.AllInput, "");
            }
        }

        private static void Oldur(int id)
        {
            PlayerController p = P(id);
            p.healthHaver.IsVulnerable = true;
            p.healthHaver.Armor = 0f;
            p.healthHaver.ApplyDamage(1000f, Vector2.zero, "sinama", CoreDamageTypes.None, DamageCategory.Unstoppable, true);
        }

        private static IEnumerator Olum()
        {
            GameManager gm = GameManager.Instance;
            for (int id = 2; id < 4; id++)
            {
                Oldur(id);
                yield return 4f;
                Yaz("olunce hayalet olma, kosu surer", id, P(id).IsGhost && !KosuBitti(), "");
                Yaz("olunce gostergesi gizlenme", id, !Hud.Acik(id), "");
                Vector2 once = P(id).CenterPosition;
                Eller[id].Sol = Vector2.right;
                yield return 0.4f;
                Eller[id].Sol = Vector2.zero;
                Yaz("hayaletken yurume", id, Vector2.Distance(once, P(id).CenterPosition) > 0.3f, "");
            }
            Resim("iki-hayalet");
            // Uc oyuncudan ikisi olu, sandik ikisini de diriltsin.
            RoomHandler oda = P(0).CurrentRoom;
            IntVector2 yer = oda.GetBestRewardLocation(new IntVector2(3, 2), RoomHandler.RewardLocationStyle.PlayerCenter);
            Chest s = Chest.Spawn(gm.RewardManager.D_Chest, yer, oda, true);
            s.ForceUnlock();
            yield return 2.5f;
            Resim("dirilten-sandik");
            P(1).WarpToPoint(s.sprite.WorldBottomCenter + new Vector2(0f, -1f));
            yield return 0.5f;
            yield return Bas(1, 0.12f, InputControlType.Action1);
            yield return 5f;
            for (int id = 2; id < 4; id++) Yaz("sandiktan dirilme", id, Oyuncular.Yasiyor(P(id)) && P(id).CurrentInputState == PlayerInputState.AllInput, "");
            Resim("dirildiler");

            // O1 ve P2 olunce kosu bitmemeli, boss oldurulebilmeli.
            Oldur(0);
            yield return 4f;
            Oldur(1);
            yield return 4f;
            Yaz("P1 ve P2 olunce kosunun surmesi", 2, !KosuBitti() && Oyuncular.Yasiyor(P(2)), "");
            Yaz("P1 ve P2 olunce boss'un olebilmesi", 2, (bool)AccessTools.Method(typeof(HealthHaver), "BossHealthSanityCheck").Invoke(P(2).healthHaver, new object[] { 1e6f }), "");
            P(0).ResurrectFromBossKill();
            yield return 4f;
            for (int id = 0; id < 2; id++) Yaz("boss odulunden dirilme", id, Oyuncular.Yasiyor(P(id)), "");
            yield return Yurume("dirildikten sonra yurume");
        }

        private static IEnumerator Kat()
        {
            var silah = new int[4];
            for (int id = 0; id < Kac; id++) silah[id] = P(id).inventory.AllGuns.Count;
            GameManager.Instance.LoadNextLevel();
            yield return 3f;
            yield return Bekle(() => Oynanir(), 90f);
            yield return 6f;
            for (int id = 1; id < Kac; id++)
                Yaz("sonraki kata silahlariyla gecme", id, P(id) != null && P(id).inventory.AllGuns.Count == silah[id] && P(id).CurrentRoom != null, P(id) != null ? silah[id] + " -> " + P(id).inventory.AllGuns.Count : "yok");
            for (int id = 1; id < Kac; id++) if (P(id) != null && P(id).CurrentRoom == null) Eklenti.Gunluk.LogWarning("SINAMA: O" + (id + 1) + " odasi bos, yer " + P(id).CenterPosition);
            Resim("ikinci-kat");
            yield return Yurume("ikinci katta yurume");
        }

        private static IEnumerator Boss()
        {
            GameManager gm = GameManager.Instance;
            // Dukkan: O3 kendi tusuyla satin alsin.
            foreach (BaseShopController d in UnityEngine.Object.FindObjectsOfType<BaseShopController>())
            {
                RoomHandler oda = d.GetAbsoluteParentRoom();
                ShopItemController mal = null;
                foreach (ShopItemController m in d.GetComponentsInChildren<ShopItemController>()) if (m.CurrencyType == ShopItemController.ShopCurrencyType.COINS) { mal = m; break; }
                if (mal == null || oda == null) continue;
                gm.PrimaryPlayer.carriedConsumables.Currency += 500;
                foreach (PlayerController p in gm.AllPlayers) p.WarpToPoint(oda.GetCenteredVisibleClearSpot(3, 3).ToCenterVector2());
                yield return 2f;
                P(2).WarpToPoint(mal.sprite.WorldBottomCenter + new Vector2(-0.4f, -1.2f));
                yield return 0.6f;
                int para = gm.PrimaryPlayer.carriedConsumables.Currency, o3 = P(2).carriedConsumables.Currency;
                Resim("dukkan");
                yield return Bas(2, 0.12f, InputControlType.Action1);
                yield return 0.8f;
                Yaz("dukkandan satin alma", 2, !mal || gm.PrimaryPlayer.carriedConsumables.Currency + P(2).carriedConsumables.Currency < para + o3, "ortak para " + para + " -> " + gm.PrimaryPlayer.carriedConsumables.Currency + ", kendi " + o3 + " -> " + P(2).carriedConsumables.Currency);
                break;
            }
            RoomHandler boss = gm.Dungeon.data.rooms.Find(r => r.area.PrototypeRoomCategory == PrototypeDungeonRoom.RoomCategory.BOSS
                && r.GetActiveEnemies(RoomHandler.ActiveEnemyType.All) != null && r.GetActiveEnemies(RoomHandler.ActiveEnemyType.All).Exists(a => a.healthHaver.IsBoss));
            if (boss == null) { Yaz("boss odasi", 2, false, "bulunamadi"); yield break; }
            RoomHandler on = boss.connectedRooms[0];
            foreach (PlayerController p in gm.AllPlayers) { p.WarpToPoint(on.GetCenteredVisibleClearSpot(3, 3).ToCenterVector2()); p.healthHaver.IsVulnerable = false; }
            yield return 2f;
            // Kapidan girmis gibi: odaya O1 girer.
            P(0).WarpToPoint(boss.GetCenteredVisibleClearSpot(3, 3).ToCenterVector2());
            yield return Bekle(() => GameManager.IsBossIntro, 6f);
            bool girdi = GameManager.IsBossIntro;
            yield return 2.5f;
            Resim("boss-girisi");
            for (int i = 0; i < 6 && GameManager.IsBossIntro; i++) { yield return Bas(2, 0.12f, InputControlType.Action1); yield return 0.5f; }
            Yaz("boss girisini gecme tusu", 2, girdi && !GameManager.IsBossIntro, girdi ? "" : "giris baslamadi");
            yield return Bekle(() => !GameManager.IsBossIntro, 15f);
            yield return 3f;
            for (int id = 1; id < 4; id++) Yaz("boss odasinda birlikte olma", id, P(id).CurrentRoom == boss, "");
            Sanal.Otomatik = true;
            yield return 5f;
            Resim("boss");
            Sanal.Otomatik = false;
            Birak();
            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = false;
        }
    }

    // ---------- Yalniz oz sinamada takilan yamalar ----------

    [HarmonyPatch(typeof(GameManager), "OnApplicationFocus")]
    internal static class SinamaOdak
    {
        private static bool Prepare() { return Sinama.Acik; }
        private static bool Prefix() { return false; }
    }

    [HarmonyPatch]
    internal static class SinamaIstatistik
    {
        private static bool Prepare() { return Sinama.Acik; }
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PlatformInterface), "AchievementUnlock");
            foreach (string ad in new[] { "SetStat", "IncrementStat", "StoreStats" })
            {
                MethodInfo m = AccessTools.DeclaredMethod(typeof(PlatformInterfaceSteam), ad);
                if (m != null) yield return m;
            }
        }
        private static bool Prefix() { return false; }
    }

    [HarmonyPatch]
    internal static class SinamaTercih
    {
        private static bool Prepare() { return Sinama.Acik; }
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string ad in new[] { "SetInt", "SetFloat", "SetString" }) yield return AccessTools.Method(typeof(Brave.PlayerPrefs), ad);
        }
        private static bool Prefix() { return false; }
    }
}
