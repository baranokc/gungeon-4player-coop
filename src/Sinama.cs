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

namespace GungeonFourPlayer
{
    /// <summary>
    /// Self-test for development. Runs only if BepInEx/GungeonFourPlayer/self-test.txt exists, and deletes that file at once.
    /// Plays on a COPY of the saves; doesn't touch the real save, Steam stats, or the keyboard and mouse.
    /// </summary>
    internal static partial class Sinama
    {
        internal static bool Acik;
        /// <summary>The self-test uses test mode; the panel is hidden so screenshots look like the normal game.</summary>
        internal static bool PanelGizle;
        /// <summary>Number of players in the self-test.</summary>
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
            _klasor = Path.Combine(Paths.BepInExRootPath, "GungeonFourPlayer");
            string isaret = Path.Combine(_klasor, "self-test.txt");
            if (!File.Exists(isaret)) return;
            _bolum = File.ReadAllText(isaret).Trim();
            File.Delete(isaret);
            string kopya = Path.Combine(_klasor, "self-test-save");
            Directory.CreateDirectory(kopya);
            foreach (string f in Directory.GetFiles(SaveManager.SavePath))
                File.Copy(f, Path.Combine(kopya, Path.GetFileName(f)), true);
            SaveManager.SavePath = kopya;
            Acik = true;
            // Logos and intro are skipped only in the self-test; the normal start is unchanged.
            if (!_bolum.Contains("with-intro")) Foyer.DoIntroSequence = false;
            Application.runInBackground = true;
            Eklenti.Gunluk.LogWarning("SELF-TEST on (" + _bolum + "). Save path: " + kopya);
        }

        internal static void Basla() { if (Acik) _isler.Push(Akis()); }

        /// <summary>If a step throws, it counts as FAILED and the test goes on.</summary>
        internal static void Ilerle()
        {
            if (_isler.Count == 0) return;
            if (_bekle > 0f) { _bekle -= Time.unscaledDeltaTime; return; }
            IEnumerator ust = _isler.Peek();
            bool surer;
            try { surer = ust.MoveNext(); }
            catch (Exception e) { Eklenti.Gunluk.LogError("TEST ERROR: " + e); surer = false; }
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

        // ---------- Helpers ----------

        private static void Yaz(string ad, int id, bool gecti, string ek)
        {
            Eklenti.Gunluk.LogMessage("TEST " + (gecti ? "PASSED" : "FAILED") + " | P" + (id + 1) + " | " + ad + (ek.Length > 0 ? " | " + ek : ""));
        }

        private static void Resim(string ad)
        {
            string f = Path.Combine(_klasor, "s" + (_resim++).ToString("00") + "-" + ad + ".png");
            ScreenCapture.CaptureScreenshot(f);
            Eklenti.Gunluk.LogInfo("TEST picture: " + Path.GetFileName(f));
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

        // ---------- Flow ----------

        private static IEnumerator Akis()
        {
            yield return Bekle(() => GameManager.HasInstance && Foyer.DoMainMenu && Foyer.Instance != null
                && UnityEngine.Object.FindObjectOfType<MainMenuFoyerController>() != null && !GameManager.Instance.IsLoadingLevel, 120f);
            yield return Bekle(() => !Foyer.DoIntroSequence, 200f);
            Eklenti.Gunluk.LogMessage("TEST main menu ready after " + Time.realtimeSinceStartup.ToString("0.0") + " s");
            yield return 1f;
            if (_bolum.StartsWith("endings")) { yield return SonAkisi(); Birak(); Eklenti.Gunluk.LogMessage("TEST FINISHED"); yield break; }
            if (_bolum.Contains("startup")) { Resim("main-menu"); yield return 0.5f; Eklenti.Gunluk.LogMessage("TEST FINISHED"); yield break; }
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
            if (_bolum.Contains("portrait")) yield return OyununKarti();
            Foyer.Instance.StartCoroutine(Foyer.Instance.OnSelectedCharacter(0f, sec));
            yield return Bekle(() => gm.PrimaryPlayer != null && !gm.IsSelectingCharacter, 15f);
            yield return 2f;

            if (_bolum.Contains("solo"))
            {
                yield return Zindana();
                yield return Olc(1);
                Eklenti.Gunluk.LogMessage("TEST FINISHED");
                yield break;
            }
            if (_bolum.Contains("no-keyboard")) { yield return SinamaKol.Calis(Yaz, Bekle); Eklenti.Gunluk.LogMessage("TEST FINISHED"); yield break; }
            PanelGizle = true;
            // Spawning and selection the real way, with the virtual controllers' D-pad and A button.
            Sanal.Ac();
            Eklenti.Ornek.StartCoroutine(Oyuncular.CoopBaslat());
            yield return Bekle(() => Secim.Secen == 1, 8f);
            yield return 0.6f;
            Resim("selection-P2");
            Yaz("selection screen", 1, SecimEkrani.Gorunur && SecimEkrani.Eksik.Length == 0, SecimEkrani.Eksik);
            if (_bolum.Contains("portrait"))
            {
                yield return Uzerine(1, "PlayerGuide");
                for (int i = 0; i < 6; i++) { yield return 0.5f; PortreYaz("ours"); Resim("ours-" + i); }
                Eklenti.Gunluk.LogMessage("TEST FINISHED");
                yield break;
            }
            if (_bolum.Contains("three")) { yield return UcKisi(); Birak(); Eklenti.Gunluk.LogMessage("TEST FINISHED"); yield break; }
            // A taken character (P1's Marine) must look faded and can't be chosen.
            yield return Uzerine(1, "PlayerMarine");
            Resim("selection-taken");
            yield return Bas(1, 0.1f, InputControlType.Action1);
            yield return 0.3f;
            Yaz("a taken character can't be chosen", 1, Secim.Secen == 1 && Secim.Uyari.Length > 0, Secim.Uyari);
            Resim("selection-warning");
            yield return Sec(1, "PlayerGuide");
            Secim.Ekle(2);
            yield return 0.4f;
            Resim("selection-P3-P4-empty");
            Secim.Ekle(3);
            foreach (string yol in Secim.Yollar().ToArray())
            {
                yield return Uzerine(2, yol);
                yield return 0.3f;
                Resim("selection-" + yol);
                Yaz("card " + yol, 2, SecimEkrani.Eksik.Length == 0, SecimEkrani.Eksik);
            }
            yield return Sec(2, "PlayerRogue");
            yield return 0.3f;
            Resim("selection-P4");
            if (_bolum.Contains("selection")) { PanelGizle = false; yield return 0.2f; Resim("test-panel"); PanelGizle = true; }
            yield return Bas(3, 0.1f, InputControlType.Action2);
            yield return 0.3f;
            Yaz("cancel with B", 3, Secim.Secen < 0 && P(3) == null && !SecimEkrani.Gorunur, "");
            Secim.Ekle(3);
            yield return Sec(3, "PlayerConvict");
            Yaz("screen closes after selection", 3, !SecimEkrani.Gorunur, "");
            yield return 1f;
            for (int id = 1; id < 4; id++) Yaz("spawning and character selection", id, P(id) != null, P(id) != null ? P(id).name : "none");
            Resim("foyer");
            if (_bolum == "selection") { Eklenti.Gunluk.LogMessage("TEST FINISHED"); yield break; }
            yield return Yurume("walking in the Foyer");

            yield return Zindana();
            for (int id = 1; id < 4; id++) Yaz("entering the dungeon", id, P(id) != null && P(id).CurrentRoom != null, "");
            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = true;
            Resim("dungeon");

            for (int id = 0; id < 4; id++)
                Eklenti.Gunluk.LogInfo("TEST buttons P" + (id + 1) + ": fire " + Ates(id) + ", item " + T(id, GungeonActions.GungeonActionType.UseItem, InputControlType.None)
                    + ", roll " + T(id, GungeonActions.GungeonActionType.DodgeRoll, InputControlType.None) + ", map " + T(id, GungeonActions.GungeonActionType.Map, InputControlType.None));
            if (_bolum.Length == 0 || _bolum.Contains("warning"))
            {
                // All four at the same spot: labels and warnings must not overlap.
                foreach (PlayerController p in gm.AllPlayers) { p.WarpToPoint(P(0).transform.position); p.CurrentGun.ClipShotsRemaining = 0; }
                for (int i = 0; i < 3; i++) { yield return 0.03f; Resim("flash-" + i); }
                for (int i = 0; i < 3; i++) { yield return 0.55f; Resim("warning-" + i); }
                for (int id = 0; id < 4; id++) yield return Bas(id, 0.1f, InputControlType.Action3);
                Resim("reloading");
                yield return 2.5f;
                for (int id = 0; id < 4; id++) { Eller[id].Sag = Vector2.up; Eller[id].Basili.Add(Ates(id)); }
                for (int i = 0; i < 4; i++) { yield return 0.04f; Resim("shot-" + i); }
                Birak();
                yield return 0.3f;
            }
            if (_bolum.Length == 0 || _bolum.Contains("scaling")) yield return Olcek();
            if (_bolum.Length == 0 || _bolum.Contains("death")) yield return Olum();
            if (_bolum.Length == 0 || _bolum.Contains("combat")) yield return Savas();
            if (_bolum.Length == 0 || _bolum.Contains("basics")) yield return Temel();
            if (_bolum.Length == 0 || _bolum.Contains("map")) yield return HaritaVeMenu();
            if (_bolum.Length == 0 || _bolum.Contains("floor")) yield return Kat();
            if (_bolum.Length == 0 || _bolum.Contains("boss")) yield return Boss();
            Birak();
            Eklenti.Gunluk.LogMessage("TEST FINISHED");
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

        // ---------- Enemy strength ----------

        private const string Kursuncu = "01972dee89fc4404a5c408d50007dad5", Marti = "ec6b674e0acd4553b47ee94493d66422";

        private static AIActor Uret(string guid)
        {
            RoomHandler oda = P(0).CurrentRoom;
            AIActor a = AIActor.Spawn(EnemyDatabase.GetOrLoadByGuid(guid), oda.GetCenteredVisibleClearSpot(3, 3), oda, false, AIActor.AwakenAnimationType.Default, false);
            if (a.behaviorSpeculator) a.behaviorSpeculator.enabled = false;
            return a;
        }

        /// <summary>The same enemy and the same boss on the same floor, with the current number of players.</summary>
        private static IEnumerator Olc(int kisi)
        {
            foreach (string g in new[] { Kursuncu, Marti })
            {
                AIActor a = Uret(g);
                yield return 0.15f;
                Projectile.UpdateEnemyBulletSpeedMultiplier();
                Eklenti.Gunluk.LogMessage("TEST MEASURE | " + kisi + " players (counted " + Zorluk.Kisi + ") | " + a.name + " | health " + a.healthHaver.GetMaxHealth().ToString("0.##")
                    + " | prefab " + EnemyDatabase.GetOrLoadByGuid(g).healthHaver.GetMaxHealth().ToString("0.##") + " | boss cap per second " + ((float)BossSiniri.Alan.GetValue(a.healthHaver)).ToString("0.##")
                    + " | bullet speed " + Projectile.EnemyBulletSpeedMultiplier.ToString("0.###"));
                if (g == Kursuncu)
                {
                    // Not just the health number: how many equal hits it takes.
                    a.healthHaver.IsVulnerable = true;
                    int n = 0;
                    while (a && a.healthHaver.IsAlive && n < 200) { a.healthHaver.ApplyDamage(1f, Vector2.zero, "self-test", CoreDamageTypes.None, DamageCategory.Unstoppable, true); n++; }
                    Eklenti.Gunluk.LogMessage("TEST MEASURE | " + kisi + " players | hits of 1 damage to kill: " + n + "");
                }
                else UnityEngine.Object.Destroy(a.gameObject);
                yield return 0.2f;
            }
        }

        private static IEnumerator Olcek()
        {
            foreach (PlayerController p in GameManager.Instance.AllPlayers) p.healthHaver.IsVulnerable = false;
            // Are the enemies placed while the floor was built also scaled for four?
            int bakilan = 0, dogru = 0;
            foreach (AIActor a in StaticReferenceManager.AllEnemies)
            {
                if (!a || a.EnemyGuid != Kursuncu || a.IsBlackPhantom) continue;
                bakilan++;
                if (Mathf.Abs(a.healthHaver.GetMaxHealth() / EnemyDatabase.GetOrLoadByGuid(Kursuncu).healthHaver.GetMaxHealth() - Zorluk.Can(4)) < 0.02f) dogru++;
            }
            Yaz("enemies already on the floor are scaled for 4", 3, bakilan == dogru, dogru + "/" + bakilan + " Bullet Kin");
            yield return Olc(4);
            // When someone leaves, existing enemies get weaker; when they return, stronger.
            AIActor d = Uret(Kursuncu);
            yield return 0.15f;
            float dort = d.healthHaver.GetMaxHealth();
            Oyuncular.SonuncuyuCikar();
            yield return 0.5f;
            Yaz("enemies drop to 3-player health when P4 leaves", 3, Mathf.Abs(d.healthHaver.GetMaxHealth() / dort - Zorluk.Can(3) / Zorluk.Can(4)) < 0.01f, dort + " -> " + d.healthHaver.GetMaxHealth());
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
                if (id == 2) Resim("selection-in-dungeon");
                yield return Sec(id, yol);
                yield return 1.5f;
                Yaz("rejoining in the dungeon", id, P(id) != null, "");
            }
            Yaz("scaled for 4 after rejoining", 3, Zorluk.Kisi == 4, "");
            foreach (PlayerController p in GameManager.Instance.AllPlayers) p.healthHaver.IsVulnerable = true;
        }

        /// <summary>Opens the game's own Foyer card, to compare with the portrait on our screen.</summary>
        private static IEnumerator OyununKarti()
        {
            foreach (FoyerCharacterSelectFlag f in UnityEngine.Object.FindObjectsOfType<FoyerCharacterSelectFlag>())
                if (f.CharacterPrefabPath.EndsWith("PlayerBullet")) { f.CreateOverheadElement(); break; }
            for (int i = 0; i < 8; i++) { yield return 0.5f; PortreYaz("game"); Resim("game-" + i); }
        }

        private static void PortreYaz(string kim)
        {
            foreach (CharacterSelectFacecardIdleDoer d in UnityEngine.Object.FindObjectsOfType<CharacterSelectFacecardIdleDoer>())
            {
                if (!d.coreIdleAnimation.Contains("bullet")) continue;
                Material m = d.sprite.renderer.sharedMaterial;
                Eklenti.Gunluk.LogMessage("TEST PORTRAIT | " + kim + " | " + d.sprite.GetCurrentSpriteDef().name + " | clip " + (d.spriteAnimator.CurrentClip != null ? d.spriteAnimator.CurrentClip.name : "-")
                    + " | idle " + d.coreIdleAnimation + " multiple " + d.usesMultipleIdleAnimations + " " + (d.multipleIdleAnimations != null ? string.Join(",", d.multipleIdleAnimations) : "")
                    + " | colour " + d.sprite.color + " | " + m.shader.name + " / " + (m.mainTexture ? m.mainTexture.name : "-"));
            }
        }

        // ---------- Three players from the start ----------

        private static void DortYok(string nerede)
        {
            string iz = Hud.Izler(3);
            Yaz("no 4th slot: " + nerede, 3, iz.Length == 0 && P(3) == null && GameManager.Instance.AllPlayers.Length == 3 && Zorluk.Kisi == 3,
                "traces [" + iz + "], players " + GameManager.Instance.AllPlayers.Length);
        }

        private static IEnumerator UcKisi()
        {
            Kac = 3;
            GameManager gm = GameManager.Instance;
            yield return Sec(1, "PlayerGuide");
            Secim.Ekle(2);
            yield return 0.4f;
            Resim("three-selection");
            yield return Sec(2, "PlayerRogue");
            yield return 1f;
            for (int id = 1; id < 3; id++) Yaz("spawning and character selection", id, P(id) != null, P(id) != null ? P(id).name : "none");
            Yaz("selection screen doesn't wait for a 4th player", 2, !SecimEkrani.Gorunur && Secim.Secen < 0, "");
            DortYok("Foyer");
            Resim("three-foyer");
            yield return Yurume("walking in the Foyer");

            // Door: P1 is placed in front of it and walks in with the stick.
            FoyerGungeonDoor kapi = null;
            foreach (FoyerGungeonDoor k in UnityEngine.Object.FindObjectsOfType<FoyerGungeonDoor>())
                if (!k.LoadsCustomLevel && !k.ReturnToFoyerFromTutorial && !k.southernDoor && !k.LoadsCharacterSelect) kapi = k;
            for (int id = 0; id < 3; id++) P(id).WarpToPoint(kapi.specRigidbody.UnitBottomCenter + new Vector2(0f, -3f - id));
            yield return 1f;
            Resim("three-door");
            var girdi = AccessTools.Field(typeof(FoyerGungeonDoor), "m_triggered");
            bool once = (bool)girdi.GetValue(kapi);
            for (int id = 0; id < 3; id++) Eller[id].Sol = Vector2.up;
            yield return Bekle(() => !kapi || (bool)girdi.GetValue(kapi), 8f);
            bool gecti = !once && (!kapi || (bool)girdi.GetValue(kapi));
            Yaz("walking in through the door", 0, gecti, "");
            yield return 0.6f;
            Birak();
            if (!gecti) yield break;
            yield return Bekle(() => Oynanir(), 90f);
            yield return 6f;
            for (int id = 0; id < 3; id++) Yaz("entering the dungeon", id, P(id) != null && P(id).CurrentRoom != null, P(id) != null ? P(id).name : "none");
            DortYok("dungeon");
            Resim("three-dungeon");
            yield return Yurume("walking in the dungeon");

            // Combat: P3 enters first; everyone shoots, enemies die from hits.
            RoomHandler oda = Dusmanli();
            if (oda == null) { Yaz("combat room", 2, false, "no suitable room"); yield break; }
            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = false;
            P(2).WarpToPoint(oda.GetCenteredVisibleClearSpot(2, 2).ToCenterVector2());
            yield return 3.5f;
            for (int id = 0; id < 3; id++) Yaz("together in the sealed room", id, P(id).CurrentRoom == oda, "sealed " + oda.IsSealed);
            foreach (AIActor a in oda.GetActiveEnemies(RoomHandler.ActiveEnemyType.All))
                if (a && !a.IsBlackPhantom && EnemyDatabase.GetOrLoadByGuid(a.EnemyGuid) != null)
                    Eklenti.Gunluk.LogMessage("TEST MEASURE | 3 players | " + a.name + " health " + a.healthHaver.GetMaxHealth() + " / prefab " + EnemyDatabase.GetOrLoadByGuid(a.EnemyGuid).healthHaver.GetMaxHealth());
            var hasar = new float[3];
            var isler = new Action<PlayerController, float>[3];
            for (int id = 0; id < 3; id++) { int i = id; isler[id] = (p, d) => hasar[i] += d; P(id).OnDealtDamage += isler[id]; }
            Sanal.Otomatik = true;
            for (int i = 0; i < 3; i++)
            {
                yield return 4f;
                Resim("three-combat-" + i);
                string iz = Hud.Izler(3);
                Yaz("no 4th slot: combat " + i, 3, iz.Length == 0, "traces [" + iz + "]");
            }
            yield return Bekle(() => !oda.IsSealed, 20f);
            Sanal.Otomatik = false;
            Birak();
            for (int id = 0; id < 3; id++) P(id).OnDealtDamage -= isler[id];
            Eklenti.Gunluk.LogMessage("TEST MEASURE | damage dealt in combat: P1 " + hasar[0] + ", P2 " + hasar[1] + ", P3 " + hasar[2]);
            Yaz("clearing the room by shooting", 0, !oda.IsSealed, "");
            if (oda.IsSealed)
            {
                oda.ClearReinforcementLayers();
                foreach (AIActor a in oda.GetActiveEnemies(RoomHandler.ActiveEnemyType.All).ToArray())
                    if (a) a.healthHaver.ApplyDamage(100000f, Vector2.zero, P(2).ActorName, CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                yield return 3f;
                Yaz("room unseals when cleared", 0, !oda.IsSealed, "with help");
            }

            yield return Kat();
            DortYok("second floor");
            Resim("three-second-floor");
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
            // There may be a wall: walk a little in all four directions and keep the longest.
            var yol = new float[4];
            foreach (Vector2 yon in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
            {
                var once = new Vector2[4];
                for (int id = 0; id < Kac; id++) { once[id] = P(id).CenterPosition; Eller[id].Sol = yon; }
                yield return 0.35f;
                for (int id = 0; id < Kac; id++) yol[id] = Mathf.Max(yol[id], Vector2.Distance(once[id], P(id).CenterPosition));
            }
            Birak();
            for (int id = 1; id < Kac; id++) Yaz(ad, id, yol[id] > 0.5f, yol[id].ToString("0.0") + " units");
        }

        private static IEnumerator Temel()
        {
            GameManager gm = GameManager.Instance;
            yield return Yurume("walking");

            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                Eller[id].Sag = Vector2.up;
                yield return 0.3f;
                Yaz("aiming", id, Mathf.Abs(Mathf.DeltaAngle(p.CurrentGun.CurrentAngle, 90f)) < 25f, "angle " + p.CurrentGun.CurrentAngle.ToString("0"));
                int m = p.CurrentGun.ClipShotsRemaining;
                yield return Bas(id, 0.15f, Ates(id));
                Yaz("shooting", id, p.CurrentGun.ClipShotsRemaining < m, m + " -> " + p.CurrentGun.ClipShotsRemaining);
                // Reload bar: X.
                yield return Bas(id, 0.1f, InputControlType.Action3);
                bool dolum = p.CurrentGun.IsReloading;
                if (id == 3) Resim("reload-bar");
                yield return Bekle(() => !p.CurrentGun.IsReloading, 4f);
                Yaz("reloading the clip", id, dolum && p.CurrentGun.ClipShotsRemaining == p.CurrentGun.ClipCapacity, "");
                Eller[id].Sol = Vector2.right;
                yield return Bas(id, 0.08f, T(id, GungeonActions.GungeonActionType.DodgeRoll, InputControlType.LeftBumper));
                Yaz("dodge roll", id, p.IsDodgeRolling, "");
                Eller[id].Sol = Vector2.zero;
                yield return 0.8f;
            }

            // Empty clip: reload warning for everyone.
            for (int id = 0; id < 4; id++) { Eller[id].Sag = Vector2.up; }
            foreach (PlayerController p in gm.AllPlayers) p.CurrentGun.ClipShotsRemaining = 0;
            yield return 0.6f;
            Resim("reload-warning");
            for (int id = 2; id < 4; id++) Yaz("reload warning", id, Hud.UyariAcik(id), "clip " + P(id).CurrentGun.ClipShotsRemaining);
            for (int id = 0; id < 4; id++) yield return Bas(id, 0.1f, InputControlType.Action3);
            yield return 2.5f;

            // Picking up from the floor: A button.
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
                Yaz("picking up a gun", id, p.inventory.AllGuns.Count > n, n + " -> " + p.inventory.AllGuns.Count);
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
            Resim("full-inventory");

            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                Gun g = p.CurrentGun;
                yield return Bas(id, 0.1f, InputControlType.DPadLeft);
                yield return 0.2f;
                Yaz("switching guns", id, p.CurrentGun != g, p.CurrentGun.name);
                if (id > 1) Yaz("gun name label", id, Hud.AdAcik(id, true), "");
            }
            Resim("gun-names");
            yield return 3f;
            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                PlayerItem e = p.CurrentItem;
                yield return Bas(id, 0.1f, InputControlType.DPadUp);
                yield return 0.2f;
                Yaz("switching items", id, p.CurrentItem != e, "item count " + p.activeItems.Count);
                if (id > 1) Yaz("item name label", id, Hud.AdAcik(id, false), "");
            }
            Resim("item-names");
            yield return 3f;

            // Gun menu: hold Y, choose with the D-pad, release.
            for (int id = 0; id < 4; id++)
            {
                PlayerController p = P(id);
                Gun g = p.CurrentGun;
                Eller[id].Basili.Add(InputControlType.Action4);
                yield return 0.7f;
                Resim("gun-menu-P" + (id + 1));
                bool acildi = GameUIRoot.Instance.MetalGearActive;
                yield return Bas(id, 0.1f, InputControlType.DPadRight);
                yield return 0.4f;
                Eller[id].Basili.Remove(InputControlType.Action4);
                yield return 1f;
                Yaz("gun menu", id, acildi && p.CurrentGun != g && !GameUIRoot.Instance.MetalGearActive, (acildi ? "opened, " : "did not open, ") + p.CurrentGun.name);
            }
            Resim("after-menu");

            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                int n = p.inventory.AllGuns.Count, m = p.activeItems.Count, b = p.Blanks;
                yield return Bas(id, 0.8f, InputControlType.DPadDown);
                Yaz("dropping a gun", id, p.inventory.AllGuns.Count == n - 1, n + " -> " + p.inventory.AllGuns.Count);
                PlayerItem kullan = p.CurrentItem;
                int kalan = kullan ? kullan.numberOfUses : 0;
                yield return Bas(id, 0.12f, T(id, GungeonActions.GungeonActionType.UseItem, InputControlType.RightTrigger));
                yield return 0.4f;
                Yaz("using the active item", id, kullan && (kullan.IsOnCooldown || kullan.IsActive || kullan.numberOfUses < kalan || !p.activeItems.Contains(kullan)), kullan ? kullan.name : "no item");
                if (id == 2) Resim("item-used");
                yield return 1.5f;
                m = p.activeItems.Count;
                yield return Bas(id, 0.8f, InputControlType.DPadUp);
                Yaz("dropping an item", id, p.activeItems.Count == m - 1, m + " -> " + p.activeItems.Count);
                p.Blanks = Mathf.Max(b, 2);
                b = p.Blanks;
                yield return Bas(id, 0.12f, InputControlType.LeftStickButton, InputControlType.RightStickButton);
                yield return 0.5f;
                Yaz("blank", id, p.Blanks == b - 1, b + " -> " + p.Blanks);
                yield return 1.5f;
            }

            for (int id = 1; id < 4; id++)
            {
                PlayerController p = P(id);
                p.healthHaver.IsVulnerable = true;
                float c = p.healthHaver.GetCurrentHealth() + p.healthHaver.Armor;
                p.healthHaver.ApplyDamage(0.5f, Vector2.zero, "self-test", CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                yield return 0.2f;
                Yaz("taking damage", id, p.healthHaver.GetCurrentHealth() + p.healthHaver.Armor < c, c + " -> " + (p.healthHaver.GetCurrentHealth() + p.healthHaver.Armor));
            }
            // The most crowded case: many hearts and armor.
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
            Resim("many-hearts");
        }

        private static IEnumerator HaritaVeMenu()
        {
            for (int id = 1; id < 4; id++)
            {
                Eller[id].Basili.Add(T(id, GungeonActions.GungeonActionType.Map, InputControlType.LeftTrigger));
                yield return 0.8f;
                bool acik = Minimap.Instance.IsFullscreen;
                if (id == 2) Resim("map");
                Eller[id].Basili.Remove(T(id, GungeonActions.GungeonActionType.Map, InputControlType.LeftTrigger));
                yield return 0.5f;
                Yaz("holding the map open", id, acik && !Minimap.Instance.IsFullscreen, acik ? "" : "did not open");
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
                if (id == 3) Resim("pause");
                Yaz("pausing the game", id, durdu, "");
                Yaz("moving in the menu", id, once != sonra, (once ? once.name : "none") + " -> " + (sonra ? sonra.name : "none"));
                yield return Bas(id, 0.1f, InputControlType.Start);
                yield return 0.8f;
                Yaz("returning to the game", id, !GameManager.Instance.IsPaused, "");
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
            if (oda == null) { Yaz("combat room", 2, false, "no suitable room"); yield break; }
            // Only P3 enters; the others must be pulled into the sealed room.
            IntVector2 yer = oda.GetCenteredVisibleClearSpot(2, 2);
            P(2).WarpToPoint(yer.ToCenterVector2());
            yield return 3.5f;
            for (int id = 0; id < 4; id++)
                if (id != 2) Yaz("joining P3 when they enter a sealed room", id, P(id).CurrentRoom == oda, "sealed " + oda.IsSealed);
            foreach (PlayerController p in GameManager.Instance.AllPlayers) p.healthHaver.IsVulnerable = false;
            yield return 1f;
            var hasar = new float[4];
            var isler = new Action<PlayerController, float>[4];
            for (int id = 0; id < 4; id++) { int i = id; isler[id] = (p, d) => hasar[i] += d; P(id).OnDealtDamage += isler[id]; }
            for (int id = 2; id < 4; id++)
            {
                List<AIActor> l = oda.GetActiveEnemies(RoomHandler.ActiveEnemyType.All);
                AIActor h = l == null ? null : l.Find(a => a && a.healthHaver.IsAlive && a.HasBeenEngaged);
                if (h == null) { Yaz("damage credited to self", id, false, "no enemies left"); continue; }
                float o2 = hasar[1], ben = hasar[id];
                h.healthHaver.ApplyDamage(1f, Vector2.zero, P(id).ActorName);
                yield return 0.2f;
                Yaz("own damage credited to self", id, hasar[id] > ben && hasar[1] == o2, "own " + (hasar[id] - ben) + ", P2 " + (hasar[1] - o2));
            }
            for (int id = 0; id < 4; id++) P(id).OnDealtDamage -= isler[id];

            Sanal.Otomatik = true;
            yield return 4f;
            Resim("combat-1");
            yield return 5f;
            Resim("combat-2");
            Sanal.Otomatik = false;
            Birak();
            oda.ClearReinforcementLayers();
            List<AIActor> kalan = oda.GetActiveEnemies(RoomHandler.ActiveEnemyType.All);
            if (kalan != null) foreach (AIActor a in kalan.ToArray()) if (a) a.healthHaver.ApplyDamage(100000f, Vector2.zero, P(3).ActorName, CoreDamageTypes.None, DamageCategory.Unstoppable, true);
            yield return 3f;
            Yaz("room unseals when cleared", 3, !oda.IsSealed, "");

            // Teleport: when P3 teleports, everyone goes.
            Vector2 hedef = GameManager.Instance.Dungeon.data.Entrance.GetCenteredVisibleClearSpot(3, 3).ToCenterVector2();
            P(2).TeleportToPoint(hedef, true);
            yield return 4f;
            for (int id = 0; id < 4; id++) Yaz("going along when P3 teleports", id, Vector2.Distance(P(id).CenterPosition, hedef) < 5f, "");

            // Pit: fall and come back.
            for (int id = 2; id < 4; id++)
            {
                PlayerController p = P(id);
                p.healthHaver.IsVulnerable = true;
                p.ForceFall();
                yield return 0.2f;
                bool dustu = p.IsFalling;
                yield return 4f;
                Yaz("falling into a pit and returning", id, dustu && !p.IsFalling && p.CurrentInputState == PlayerInputState.AllInput, "");
            }
        }

        private static void Oldur(int id)
        {
            PlayerController p = P(id);
            p.healthHaver.IsVulnerable = true;
            p.healthHaver.Armor = 0f;
            p.healthHaver.ApplyDamage(1000f, Vector2.zero, "self-test", CoreDamageTypes.None, DamageCategory.Unstoppable, true);
        }

        private static IEnumerator Olum()
        {
            GameManager gm = GameManager.Instance;
            for (int id = 2; id < 4; id++)
            {
                Oldur(id);
                yield return 4f;
                Yaz("becoming a ghost while the run goes on", id, P(id).IsGhost && !KosuBitti(), "");
                Yaz("HUD hidden after death", id, !Hud.Acik(id), "");
                Vector2 once = P(id).CenterPosition;
                Eller[id].Sol = Vector2.right;
                yield return 0.4f;
                Eller[id].Sol = Vector2.zero;
                Yaz("walking as a ghost", id, Vector2.Distance(once, P(id).CenterPosition) > 0.3f, "");
            }
            Resim("two-ghosts");
            // Two of the players are dead; the chest must revive both.
            RoomHandler oda = P(0).CurrentRoom;
            IntVector2 yer = oda.GetBestRewardLocation(new IntVector2(3, 2), RoomHandler.RewardLocationStyle.PlayerCenter);
            Chest s = Chest.Spawn(gm.RewardManager.D_Chest, yer, oda, true);
            s.ForceUnlock();
            yield return 2.5f;
            Resim("revive-chest");
            P(1).WarpToPoint(s.sprite.WorldBottomCenter + new Vector2(0f, -1f));
            yield return 0.5f;
            yield return Bas(1, 0.12f, InputControlType.Action1);
            yield return 5f;
            for (int id = 2; id < 4; id++) Yaz("reviving from the chest", id, Oyuncular.Yasiyor(P(id)) && P(id).CurrentInputState == PlayerInputState.AllInput, "");
            Resim("revived");

            // With P1 and P2 dead the run must go on and the boss must be killable.
            Oldur(0);
            yield return 4f;
            Oldur(1);
            yield return 4f;
            Yaz("run goes on when P1 and P2 are dead", 2, !KosuBitti() && Oyuncular.Yasiyor(P(2)), "");
            Yaz("boss can die when P1 and P2 are dead", 2, (bool)AccessTools.Method(typeof(HealthHaver), "BossHealthSanityCheck").Invoke(P(2).healthHaver, new object[] { 1e6f }), "");
            P(0).ResurrectFromBossKill();
            yield return 4f;
            for (int id = 0; id < 2; id++) Yaz("reviving from the boss reward", id, Oyuncular.Yasiyor(P(id)), "");
            yield return Yurume("walking after a revive");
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
                Yaz("keeping guns on the next floor", id, P(id) != null && P(id).inventory.AllGuns.Count == silah[id] && P(id).CurrentRoom != null, P(id) != null ? silah[id] + " -> " + P(id).inventory.AllGuns.Count : "none");
            for (int id = 1; id < Kac; id++) if (P(id) != null && P(id).CurrentRoom == null) Eklenti.Gunluk.LogWarning("TEST: P" + (id + 1) + " has no room, position " + P(id).CenterPosition);
            Resim("second-floor");
            yield return Yurume("walking on the second floor");
        }

        private static IEnumerator Boss()
        {
            GameManager gm = GameManager.Instance;
            // Shop: P3 buys with their own button.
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
                Resim("shop");
                yield return Bas(2, 0.12f, InputControlType.Action1);
                yield return 0.8f;
                Yaz("buying from the shop", 2, !mal || gm.PrimaryPlayer.carriedConsumables.Currency + P(2).carriedConsumables.Currency < para + o3, "shared money " + para + " -> " + gm.PrimaryPlayer.carriedConsumables.Currency + ", own " + o3 + " -> " + P(2).carriedConsumables.Currency);
                break;
            }
            RoomHandler boss = gm.Dungeon.data.rooms.Find(r => r.area.PrototypeRoomCategory == PrototypeDungeonRoom.RoomCategory.BOSS
                && r.GetActiveEnemies(RoomHandler.ActiveEnemyType.All) != null && r.GetActiveEnemies(RoomHandler.ActiveEnemyType.All).Exists(a => a.healthHaver.IsBoss));
            if (boss == null) { Yaz("boss room", 2, false, "not found"); yield break; }
            RoomHandler on = boss.connectedRooms[0];
            foreach (PlayerController p in gm.AllPlayers) { p.WarpToPoint(on.GetCenteredVisibleClearSpot(3, 3).ToCenterVector2()); p.healthHaver.IsVulnerable = false; }
            yield return 2f;
            // As if through the door: P1 enters the room.
            P(0).WarpToPoint(boss.GetCenteredVisibleClearSpot(3, 3).ToCenterVector2());
            yield return Bekle(() => GameManager.IsBossIntro, 6f);
            bool girdi = GameManager.IsBossIntro;
            yield return 2.5f;
            Resim("boss-intro");
            for (int i = 0; i < 6 && GameManager.IsBossIntro; i++) { yield return Bas(2, 0.12f, InputControlType.Action1); yield return 0.5f; }
            Yaz("button to skip the boss intro", 2, girdi && !GameManager.IsBossIntro, girdi ? "" : "the intro did not start");
            yield return Bekle(() => !GameManager.IsBossIntro, 15f);
            yield return 3f;
            for (int id = 1; id < 4; id++) Yaz("together in the boss room", id, P(id).CurrentRoom == boss, "");
            Sanal.Otomatik = true;
            yield return 5f;
            Resim("boss");
            Sanal.Otomatik = false;
            Birak();
            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = false;
        }
    }

    // ---------- Patches applied only in the self-test ----------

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
