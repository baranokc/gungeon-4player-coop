using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Dungeonator;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>
    /// Self-test for the endings. Starts with "endings"; scenarios are separated by ';':
    /// endings Marine,Rogue,Guide,Convict a=2 h=1 [no-bullet] [die=1|die=all] [k=2] [speed=2]
    /// a: opens the chest, h: gets shot, die: dies in the past, k: wins the duel (counted from 0).
    /// </summary>
    internal static partial class Sinama
    {
        private static float _hiz = 1f;
        private static GameObject _hizNesnesi;

        /// <summary>Time runs faster in the self-test; the game clears its multipliers, so it is written every frame.</summary>
        internal static void HizUygula()
        {
            if (!Acik || _hiz == 1f || !GameManager.HasInstance) return;
            if (!_hizNesnesi) { _hizNesnesi = new GameObject("self-test speed"); UnityEngine.Object.DontDestroyOnLoad(_hizNesnesi); }
            BraveTime.SetTimeScaleMultiplier(_hiz, _hizNesnesi);
        }

        private static void Bilgi(string s) { Eklenti.Gunluk.LogMessage("TEST ENDINGS | " + s); }

        private static string Oku(string[] p, string ad, string yoksa)
        {
            foreach (string x in p) if (x.StartsWith(ad + "=")) return x.Substring(ad.Length + 1);
            return yoksa;
        }

        private static string Sahne()
        {
            GameLevelDefinition l = GameManager.Instance.GetLastLoadedLevelDefinition();
            return l != null ? l.dungeonSceneName : UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        }

        /// <summary>Distant rooms are inactive; this finds inactive objects too.</summary>
        private static T Sahnede<T>() where T : Component
        {
            foreach (T x in Resources.FindObjectsOfTypeAll<T>())
                if (x.gameObject.scene.IsValid() && x.gameObject.scene.name != null) return x;
            return null;
        }

        private static string Kisi(int id)
        {
            PlayerController p = P(id);
            if (!p) return "P" + (id + 1) + " MISSING";
            Vector2 c = p.CenterPosition;
            CameraController k = GameManager.Instance.MainCameraController;
            return "P" + (id + 1) + " " + p.characterIdentity + (p is PlayerSpaceshipController ? "(ship)" : "") + " (" + c.x.ToString("0") + "," + c.y.ToString("0") + ")"
                + (p.gameObject.activeSelf ? "" : " INACTIVE") + (p.IsGhost ? " ghost" : p.healthHaver.IsDead ? " DEAD" : "") + (p.IsVisible ? "" : " hidden")
                + (k && !k.PointIsVisible(c, 0f) ? " off-screen" : "") + " " + p.CurrentInputState
                + " health " + p.healthHaver.GetCurrentHealth() + "+" + p.healthHaver.Armor + " gun " + (p.CurrentGun ? p.CurrentGun.name.Replace("(Clone)", "") : "-");
        }

        private static string Iz()
        {
            string s = "";
            for (int id = 0; id < Kac; id++) s += Kisi(id);
            HealthHaver b = Boss_();
            return s + (b ? b.GetCurrentHealth().ToString() : "") + GameManager.IsBossIntro + (GameManager.Instance.MainCameraController ? GameManager.Instance.MainCameraController.transform.position.ToString() : "");
        }

        private static void Durum(string ne)
        {
            GameManager gm = GameManager.Instance;
            string s = "";
            for (int id = 0; id < Kac; id++) s += "\n      " + Kisi(id);
            PlayerController b = gm.PrimaryPlayer, i = gm.SecondaryPlayer;
            Bilgi(ne + " [" + Sahne() + ", " + gm.CurrentLevelOverrideState + "] hero " + (b ? "P" + (b.PlayerIDX + 1) : "none") + ", second " + (i ? "P" + (i.PlayerIDX + 1) : "none") + s);
        }

        private static IEnumerator SonAkisi()
        {
            AccessTools.PropertySetter(typeof(InputManager), "SuspendInBackground").Invoke(null, new object[] { false });
            Eklenti.KlavyeOyuncusu.ConfigFile.SaveOnConfigSet = false;
            Eklenti.KlavyeOyuncusu.Value = 0;
            PanelGizle = true;
            int n = 0;
            foreach (string ham in _bolum.Substring("endings".Length).Split(';'))
            {
                string s = ham.Trim();
                if (s.Length == 0) continue;
                if (s == "inspect") { Incele(); continue; }
                n++;
                Bilgi("==== SCENARIO " + n + ": " + s);
                yield return Senaryo(n, s.Split(' '));
                Birak();
                _hiz = 1f;
                if (!GameManager.Instance.IsFoyer || !Foyer.DoMainMenu) yield return AnaMenuyeZorla();
                yield return Bekle(() => Foyer.DoMainMenu && Foyer.Instance != null && !GameManager.Instance.IsLoadingLevel
                    && UnityEngine.Object.FindObjectOfType<MainMenuFoyerController>() != null, 60f);
                yield return 1.5f;
            }
        }

        private static readonly PlayableCharacters[] Gecmisli =
        {
            PlayableCharacters.Convict, PlayableCharacters.Pilot, PlayableCharacters.Guide, PlayableCharacters.Soldier,
            PlayableCharacters.Robot, PlayableCharacters.Bullet, PlayableCharacters.CoopCultist
        };

        private static string Isaretler()
        {
            string s = "";
            foreach (PlayableCharacters c in Gecmisli)
                if (GameStatsManager.Instance.GetCharacterSpecificFlag(c, CharacterSpecificGungeonFlags.KILLED_PAST)) s += " " + c;
            return s.Length == 0 ? " none" : s;
        }

        private static IEnumerator Senaryo(int no, string[] par)
        {
            GameManager gm = GameManager.Instance;
            string[] kim = par[0].Split(',');
            Kac = kim.Length;
            int a = int.Parse(Oku(par, "a", "0")), h = int.Parse(Oku(par, "h", "0"));
            OyunSonu.Kapali = Array.IndexOf(par, "original") >= 0;
            _hiz = float.Parse(Oku(par, "speed", "1"), System.Globalization.CultureInfo.InvariantCulture);
            string on = "endings" + no + "-";

            gm.CurrentGameType = GameManager.GameType.SINGLE_PLAYER;
            AccessTools.Method(typeof(MainMenuFoyerController), "NewGameInternal").Invoke(UnityEngine.Object.FindObjectOfType<MainMenuFoyerController>(), null);
            yield return 4f;
            FoyerCharacterSelectFlag sec = null;
            foreach (FoyerCharacterSelectFlag f in UnityEngine.Object.FindObjectsOfType<FoyerCharacterSelectFlag>())
                if (f.CharacterPrefabPath.EndsWith("Player" + kim[0])) sec = f;
            if (sec == null) { Yaz("P1 selection " + kim[0], 0, false, "not in the Foyer"); yield break; }
            Foyer.Instance.StartCoroutine(Foyer.Instance.OnSelectedCharacter(0f, sec));
            yield return Bekle(() => gm.PrimaryPlayer != null && !gm.IsSelectingCharacter, 15f);
            yield return 2f;
            Sanal.Ac();
            if (Kac > 1)
            {
                Eklenti.Ornek.StartCoroutine(Oyuncular.CoopBaslat());
                yield return Bekle(() => Secim.Secen == 1, 8f);
                yield return 0.6f;
                yield return Sec(1, "Player" + kim[1]);
                for (int id = 2; id < Kac; id++) { Secim.Ekle(id); yield return 0.4f; yield return Sec(id, "Player" + kim[id]); }
            }
            yield return 1f;
            var ist = (Dictionary<PlayableCharacters, GameStats>)AccessTools.Field(typeof(GameStatsManager), "m_characterStats").GetValue(GameStatsManager.Instance);
            foreach (PlayableCharacters c in Gecmisli)
            {
                GameStatsManager.Instance.SetCharacterSpecificFlag(c, CharacterSpecificGungeonFlags.KILLED_PAST, false);
                if (ist.ContainsKey(c)) ist[c].SetFlag(CharacterSpecificGungeonFlags.KILLED_PAST, false);
            }
            var eski = AccessTools.Field(typeof(GameStatsManager), "m_savedSessionStats").GetValue(GameStatsManager.Instance) as GameStats;
            if (eski != null) eski.SetFlag(CharacterSpecificGungeonFlags.KILLED_PAST, false);
            GameStatsManager.Instance.SetFlag(GungeonFlags.BLACKSMITH_BULLET_COMPLETE, true);

            // Forge floor: the curtain after the dragon. The walk through the floor is skipped, the curtain is crossed for real.
            Foyer.Instance.OnDepartedFoyer();
            gm.LoadCustomLevel("tt_forge");
            yield return 1f;
            yield return Bekle(() => Oynanir(), 90f);
            yield return 5f;
            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = false;
            bool kursunsuz = Array.IndexOf(par, "no-bullet") >= 0;
            if (!kursunsuz) gm.PrimaryPlayer.PastAccessible = true;
            Durum("forge floor");
            BulletVeilController perde = Sahnede<BulletVeilController>();
            if (!perde) { Yaz("curtain", 0, false, "none"); yield break; }
            // The floor wasn't walked, so the bullet room is asleep; in the game it is awake by the time you reach the curtain.
            RoomHandler ko = Sahnede<ArkController>().transform.position.GetAbsoluteRoom();
            AccessTools.Method(typeof(RoomHandler), "SetRoomActive").Invoke(ko, new object[] { true });
            for (int id = 0; id < Kac; id++) P(id).WarpToPoint(perde.transform.position.XY() + new Vector2(0f, -5f));
            yield return 1f;
            Vector2 on_ = perde.specRigidbody.UnitBottomCenter + new Vector2(0f, -4f);
            for (int id = 0; id < Kac; id++) P(id).WarpToPoint(on_ + new Vector2(id - 1.5f, 0f));
            yield return 2f;
            Resim(on + "curtain");
            int yurur = Mathf.Min(Kac - 1, a);
            P(yurur).WarpToPoint(on_ + new Vector2(0f, 1f));
            Eller[yurur].Sol = Vector2.up;
            yield return Bekle(() => gm.CurrentLevelOverrideState == GameManager.LevelOverrideState.END_TIMES, 6f);
            if (gm.CurrentLevelOverrideState != GameManager.LevelOverrideState.END_TIMES)
            {
                var wp = perde.GetComponent<WarpPointHandler>();
                Bilgi("walking did not trigger the curtain; P" + (yurur + 1) + " " + P(yurur).specRigidbody.UnitCenter + " curtain " + wp.specRigidbody.UnitBottomLeft + "-" + wp.specRigidbody.UnitTopRight
                    + " target " + AccessTools.Field(typeof(WarpPointHandler), "m_targetWarper").GetValue(wp) + " disabled " + wp.DISABLED_TEMPORARILY + " " + wp.OnlyReceiver);
                AccessTools.Method(typeof(WarpPointHandler), "HandleTriggerEntered").Invoke(wp, new object[] { P(yurur).specRigidbody, null, null });
                yield return Bekle(() => gm.CurrentLevelOverrideState == GameManager.LevelOverrideState.END_TIMES, 6f);
            }
            Birak();
            yield return 4f;
            ArkController sandik = Sahnede<ArkController>();
            Durum("bullet room");
            Resim(on + "bullet-room");
            for (int id = 0; id < Kac; id++)
                Yaz("arriving in the bullet room", id, P(id) && P(id).CurrentRoom == sandik.transform.position.GetAbsoluteRoom(), "");

            // Chest
            Vector2 y = sandik.specRigidbody.UnitBottomCenter;
            for (int id = 0; id < Kac; id++) P(id).WarpToPoint(y + new Vector2((id - 1.5f) * 2f, -1.6f));
            yield return 0.5f;
            P(a).WarpToPoint(y + new Vector2(0f, -1f));
            yield return 0.6f;
            yield return Bas(a, 0.15f, InputControlType.Action1);
            yield return 0.5f;
            var acildi = AccessTools.Field(typeof(ArkController), "m_hasBeenInteracted");
            Yaz("opening the chest", a, (bool)acildi.GetValue(sandik), "");
            ClockhairController ibre = null;
            yield return Bekle(() => (ibre = UnityEngine.Object.FindObjectOfType<ClockhairController>()) != null, 40f);
            yield return 1.5f;
            Resim(on + "gun-in-hand");
            Yaz("taking the gun", a, ibre != null, "");
            if (ibre == null) yield break;
            yield return 2f;
            // Aim with the stick: hold fire once on target, then release.
            // The needle shakes at the end; on a miss, try again like a real player.
            for (int deneme = 0; deneme < 5 && ibre && !TimeTubeCreditsController.IsTimeTubing; deneme++)
            {
                float son = Time.realtimeSinceStartup + 9f, basili = 0f;
                bool cekildi = false;
                while (Time.realtimeSinceStartup < son && ibre && basili < 5f)
                {
                    Vector2 fark = P(h).CenterPosition - (ibre.transform.position.XY() + new Vector2(-0.375f, 0.25f));
                    Eller[a].Sag = fark.magnitude < 0.06f ? Vector2.zero : Vector2.ClampMagnitude(fark * 1.2f, 1f);
                    if (fark.magnitude < 0.5f || basili > 0f) { Eller[a].Basili.Add(Ates(a)); basili += BraveTime.DeltaTime; }
                    if (basili > 1f && !cekildi) { cekildi = true; Resim(on + "aim"); }
                    yield return null;
                }
                Bilgi("aim " + deneme + ": held " + basili.ToString("0.0") + " s" + (ibre ? ", distance " + Vector2.Distance(P(h).CenterPosition, ibre.transform.position.XY() + new Vector2(-0.375f, 0.25f)).ToString("0.00") : ""));
                Birak();
                yield return Bekle(() => TimeTubeCreditsController.IsTimeTubing, 1.2f);
                if (basili == 0f) break;
            }
            bool vuruldu = TimeTubeCreditsController.IsTimeTubing;
            Yaz("can be shot (by P" + (a + 1) + ")", h, vuruldu, "");
            Resim(on + "shot");
            if (!vuruldu) { yield return AnaMenuyeZorla(); yield break; }

            yield return Gecmis(on, par, h);
        }

        private static IEnumerator AnaMenuyeZorla()
        {
            Birak();
            _hiz = 1f;
            Bilgi("forcing a return to the main menu");
            GameManager.Instance.LoadCharacterSelect(true);
            yield return 5f;
        }

        private static bool SonSayfa() { return AmmonomiconController.HasInstance && AmmonomiconController.Instance.IsOpen && !AmmonomiconController.Instance.IsOpening; }

        private static void Tasi(Vector2 v) { for (int id = 0; id < Kac; id++) if (P(id) && P(id).gameObject.activeSelf && !P(id).IsFalling) P(id).WarpToPoint(v + new Vector2((id % 2) * 1.2f - 0.6f, -(id / 2) * 1.2f)); }

        private static bool Serbest(PlayerController p) { return p && p.CurrentInputState == PlayerInputState.AllInput && !GameManager.IsBossIntro; }

        private static HealthHaver Boss_()
        {
            foreach (HealthHaver x in StaticReferenceManager.AllHealthHavers)
                if (x && x.IsBoss && x.IsAlive && x.gameObject.activeInHierarchy && x.aiActor && x.aiActor.HasBeenEngaged && x.IsVulnerable) return x;
            return null;
        }

        private static IEnumerator Gecmis(string on, string[] par, int h)
        {
            GameManager gm = GameManager.Instance;
            string ol = Oku(par, "die", "");
            float bas = Time.realtimeSinceStartup, sinir = float.Parse(Oku(par, "time", "150"));
            float sonLog = 0f, sonIs = 0f, sonVurus = 0f, bossBas = 0f;
            bool geldi = false, konustu = false, bossVar = false, bossOldu = false, jenerik = false, duello = false;
            int arabada = 0;
            int asama = 0, tik = 0;
            string sahne = "", sonIz = "";
            float degisme = bas;
            var gorulen = new HashSet<string>();
            while (Time.realtimeSinceStartup - bas < sinir && !SonSayfa())
            {
                float t = Time.realtimeSinceStartup;
                if (gm.IsLoadingLevel || Dungeon.IsGenerating) { Birak(); yield return 0.2f; continue; }
                bool gecmis = gm.CurrentLevelOverrideState == GameManager.LevelOverrideState.CHARACTER_PAST || Sahne().StartsWith("fs_");
                if (gecmis && !geldi)
                {
                    geldi = true;
                    sahne = Sahne();
                    yield return 2f;
                    Durum("arrival in the past");
                    Resim(on + "arrival");
                    yield return 0.5f;
                    for (int id = 0; id < Kac; id++) Yaz("arriving in the past " + sahne, id, P(id) != null, P(id) ? P(id).name : "none");
                    foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = false;
                }
                // Credits: holding the button speeds them up.
                if (TimeTubeCreditsController.IsTimeTubing)
                {
                    if (geldi && !jenerik) { jenerik = true; Durum("credits"); yield return 1f; Resim(on + "credits"); yield return 1.5f; Resim(on + "credits2"); }
                    for (int id = 0; id < Kac; id++) Eller[id].Basili.Add(InputControlType.Action1);
                    yield return 0.2f;
                    continue;
                }
                // On the ending page A means "Quick Restart".
                if (AmmonomiconController.HasInstance && AmmonomiconController.Instance.IsOpening) { Birak(); yield return 0.2f; continue; }
                string iz = Iz();
                if (iz != sonIz) { sonIz = iz; degisme = t; }
                if (geldi && t - degisme > 35f) { Bilgi("nothing has changed for 35 seconds"); break; }
                if (geldi && t - sonLog > 10f) { sonLog = t; Durum("time " + (t - bas).ToString("0")); Resim(on + "t" + (t - bas).ToString("000")); }

                // Everyone keeps pressing A to advance conversations.
                tik++;
                for (int id = 0; id < Kac; id++) { if (tik % 2 == 0) Eller[id].Basili.Add(InputControlType.Action1); else Eller[id].Basili.Remove(InputControlType.Action1); }
                if (!geldi) { yield return 0.1f; continue; }
                if (!konustu && GameObject.Find("TextBox(Clone)")) { konustu = true; Resim(on + "dialogue"); }

                if (GameManager.PVP_ENABLED && !duello)
                {
                    duello = true;
                    Birak();
                    yield return Duello(on, par);
                    bas = Time.realtimeSinceStartup;
                    continue;
                }

                HealthHaver b = Boss_();
                if (b != null && !GameManager.IsBossIntro)
                {
                    if (!bossVar || !gorulen.Contains(b.name))
                    {
                        bossVar = true; gorulen.Add(b.name); bossBas = t;
                        Bilgi("boss " + b.name + " health " + b.GetMaxHealth());
                        Durum("boss started"); Resim(on + "boss");
                        // Everyone really walks and shoots.
                        yield return SerbestMi(on);
                        if (sahne == "fs_pilot")
                        {
                            Vector2 o = P(h).transform.position.XY();
                            for (int id = 0; id < Kac; id++) if (P(id)) P(id).WarpToPoint(o + new Vector2((id - (Kac - 1) / 2f) * 5f, 0f));
                            yield return 0.4f;
                            Resim(on + "side-by-side");
                            yield return 0.2f;
                            // Damage flash, the blinking after it, and the colour once it ends.
                            for (int id = 0; id < Kac; id++) { P(id).healthHaver.IsVulnerable = true; P(id).healthHaver.ApplyDamage(0.5f, Vector2.zero, "self-test"); }
                            Resim(on + "flash");
                            yield return 0.15f;
                            Resim(on + "flash2");
                            yield return 2f;
                            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = false;
                            Resim(on + "after-flash");
                            yield return 0.2f;
                        }
                        if (ol.Length > 0) { yield return Oldurme(on, ol); ol = ""; }
                    }
                    if (t - sonVurus > 0.6f && b)
                    {
                        sonVurus = t;
                        b.ApplyDamage(b.OnlyAllowSpecialBossDamage ? 1f : b.GetMaxHealth() * 0.2f, Vector2.up, "self-test", b.OnlyAllowSpecialBossDamage ? CoreDamageTypes.SpecialBossDamage : CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                        if (!b || b.IsDead) { bossOldu = true; Bilgi("boss died"); if (sahne == "fs_pilot") { yield return 1.2f; Durum("after the boss died"); Resim(on + "after-boss"); } }
                    }
                }
                else if (t - sonIs > 1.5f)
                {
                    sonIs = t;
                    PlayerController k = Kahraman_(h);
                    if (sahne == "fs_convict") Convict(k, bossOldu, ref arabada);
                    else if (sahne == "fs_soldier") Marine(k, bossVar);
                    else if (sahne == "fs_guide") Guide(k, bossVar);
                    else if (sahne == "fs_robot") Robot(k, bossVar);
                    else if (sahne == "fs_bullet") Bullet(k, ref asama);
                }
                yield return 0.09f;
            }
            Birak();
            Yaz("reaching the ending screen " + sahne, h, SonSayfa(), (Time.realtimeSinceStartup - bas).ToString("0") + " s" + (geldi ? "" : ", never went to the past") + (bossOldu ? ", boss died" : ""));
            yield return 2.5f;
            Durum("endings");
            Resim(on + "final-screen");
            Bilgi("past finished flag:" + Isaretler() + " | shot P" + (h + 1) + " " + (P(h) ? P(h).characterIdentity.ToString() : "none"));
            if (!SonSayfa()) { Yaz("STUCK", h, false, sahne); yield return AnaMenuyeZorla(); yield break; }
            if (Array.IndexOf(par, "restart") >= 0)
            {
                foreach (AmmonomiconDeathPageController s in UnityEngine.Object.FindObjectsOfType<AmmonomiconDeathPageController>())
                    if (!s.isRightPage) { AccessTools.Method(typeof(AmmonomiconDeathPageController), "DoQuickRestart").Invoke(s, new object[] { null, null }); break; }
                _hiz = 1f;
                yield return 4f;
                yield return Bekle(() => !GameManager.Instance.IsLoadingLevel && GameManager.Instance.AllPlayers.Length >= Kac && !SonSayfa(), 40f);
                yield return 5f;
                Durum("after Quick Restart");
                Resim(on + "restart");
                yield return AnaMenuyeZorla();
                yield break;
            }
            foreach (AmmonomiconDeathPageController s in UnityEngine.Object.FindObjectsOfType<AmmonomiconDeathPageController>())
                if (!s.isRightPage) { AccessTools.Method(typeof(AmmonomiconDeathPageController), "DoMainMenu").Invoke(s, new object[] { null, null }); break; }
            _hiz = 1f;
            // The button is "Return to Breach": the game goes to character selection, not the main menu.
            yield return 1f;
            yield return Bekle(() => GameManager.Instance.IsFoyer && Foyer.Instance != null && !GameManager.Instance.IsLoadingLevel, 40f);
            yield return 2.5f;
            Yaz("return to the Breach", 0, GameManager.Instance.IsFoyer && Foyer.Instance != null && !GameManager.Instance.IsLoadingLevel, "hero reset " + (OyunSonu.Kahraman == 0) + ", IsFoyer " + GameManager.Instance.IsFoyer + ", Foyer " + (Foyer.Instance != null) + ", loading " + GameManager.Instance.IsLoadingLevel + ", character selection " + GameManager.Instance.IsSelectingCharacter + ", floor " + GameManager.Instance.CurrentLevelOverrideState);
            Resim(on + "main-menu");
        }

        /// <summary>The player who drives the scenario in a past: whoever the hero is.</summary>
        private static PlayerController Kahraman_(int h) { return GameManager.Instance.PrimaryPlayer; }

        private static IEnumerator SerbestMi(string on)
        {
            Birak();
            yield return 0.3f;
            var once = new Vector2[Kac];
            var yol = new float[Kac];
            foreach (Vector2 yon in new[] { Vector2.left, Vector2.right, Vector2.down, Vector2.up })
            {
                for (int id = 0; id < Kac; id++) if (P(id)) { once[id] = P(id).CenterPosition; Eller[id].Sol = yon; Eller[id].Sag = Vector2.up; Eller[id].Basili.Add(Ates(id)); }
                yield return 0.3f;
                for (int id = 0; id < Kac; id++) if (P(id)) yol[id] = Mathf.Max(yol[id], Vector2.Distance(once[id], P(id).CenterPosition));
            }
            Resim(on + "combat");
            Birak();
            for (int id = 0; id < Kac; id++) Yaz("moving in the boss fight", id, yol[id] > 0.4f, yol[id].ToString("0.0"));
        }

        private static IEnumerator Oldurme(string on, string ol)
        {
            for (int id = 0; id < Kac; id++)
            {
                if (ol != "all" && ol.IndexOf((char)('0' + id)) < 0) continue;
                PlayerController p = P(id);
                if (!p) continue;
                p.healthHaver.IsVulnerable = true;
                p.healthHaver.Armor = 0f;
                p.healthHaver.ApplyDamage(1000f, Vector2.zero, "self-test", CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                Bilgi("killed P" + (id + 1));
                yield return 0.4f;
            }
            yield return 3f;
            Durum("after a death");
            Resim(on + "death");
        }

        private static void Convict(PlayerController k, bool bossOldu, ref int arabada)
        {
            var c = UnityEngine.Object.FindObjectOfType<ConvictPastController>();
            if (!c || !Serbest(k)) return;
            if (!bossOldu) { Tasi(c.BaldoBossTalkDoer.specRigidbody.UnitBottomCenter + new Vector2(0f, -8f)); return; }
            if (arabada++ == 0) Durum("to the car");
            // Only the hero gets in first; if the car hasn't left after 6 tries, the second player gets in too.
            if (arabada == 7)
            {
                Bilgi("the car did not leave, the second player gets in too");
                PlayerController i2 = GameManager.Instance.SecondaryPlayer;
                if (i2) i2.WarpToPoint(c.Car.Sprite.WorldCenter - (i2.CenterPosition - i2.transform.position.XY()));
                return;
            }
            if (arabada > 7) return;
            Tasi(c.Car.Sprite.WorldCenter + new Vector2(0f, 0.3f));
            k.WarpToPoint(c.Car.Sprite.WorldCenter - (k.CenterPosition - k.transform.position.XY()));
        }

        private static void Marine(PlayerController k, bool bossVar)
        {
            var c = UnityEngine.Object.FindObjectOfType<PastLabMarineController>();
            if (!c || bossVar || !Serbest(k)) return;
            Tasi(new Vector2((c.LeftRedMarine.transform.position.x + c.RightRedMarine.transform.position.x) / 2f, c.LeftRedMarine.transform.position.y + 2f));
        }

        private static void Guide(PlayerController k, bool bossVar)
        {
            var c = UnityEngine.Object.FindObjectOfType<GuidePastController>();
            if (!c || bossVar || !Serbest(k)) return;
            Tasi(c.TargetInteractable.specRigidbody.UnitBottomCenter + new Vector2(0f, -1f));
        }

        private static void Robot(PlayerController k, bool bossVar)
        {
            var c = UnityEngine.Object.FindObjectOfType<RobotPastController>();
            if (!c || bossVar || !Serbest(k)) return;
            Tasi(c.EmperorBot.transform.position.XY() + new Vector2(3.5f, -10f));
        }

        private static int _yon;

        private static void Bullet(PlayerController k, ref int asama)
        {
            if (!Serbest(k) || k.IsFalling) return;
            BulletPastRoomController[] odalar = new BulletPastRoomController[4];
            foreach (BulletPastRoomController r in Resources.FindObjectsOfTypeAll<BulletPastRoomController>()) if (r.gameObject.scene.IsValid() && r.gameObject.scene.name != null) odalar[(int)r.RoomIdentifier] = r;
            RoomHandler o = k.CurrentRoom;
            if (asama == 0)
            {
                if (k.CurrentGun == null && odalar[0].OldBulletTalkTrigger)
                {
                    // The trigger is entered on foot; which side is open is unknown, so all four are tried.
                    Vector2 yon = new[] { Vector2.up, Vector2.left, Vector2.down, Vector2.right }[_yon++ % 4];
                    SpeculativeRigidbody t = odalar[0].OldBulletTalkTrigger;
                    Bilgi("trigger " + t.UnitBottomLeft + "-" + t.UnitTopRight + ", walk " + yon);
                    // All four walk together.
                    Tasi(t.UnitCenter - yon * 3f);
                    for (int id = 0; id < Kac; id++) Eller[id].Sol = yon;
                    return;
                }
                for (int id = 0; id < Kac; id++) Eller[id].Sol = Vector2.zero;
                Durum("gun taken"); asama = 1; return;
            }
            if (asama == 1)
            {
                asama = 2;
                foreach (BulletPastRoomController r in odalar) if (r) AccessTools.Method(typeof(RoomHandler), "SetRoomActive").Invoke(r.transform.position.GetAbsoluteRoom(), new object[] { true });
                Tasi(odalar[1].transform.position.GetAbsoluteRoom().GetCenteredVisibleClearSpot(3, 3).ToVector2());
                return;
            }
            if (asama == 2)
            {
                List<AIActor> d = o.GetActiveEnemies(RoomHandler.ActiveEnemyType.All);
                if (d != null && d.Count > 0)
                {
                    foreach (AIActor e in d.ToArray()) if (e && e.healthHaver.IsAlive) e.healthHaver.ApplyDamage(9999f, Vector2.up, "self-test", CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                    return;
                }
                Durum("second room finished"); asama = 3; return;
            }
            if (asama == 3)
            {
                asama = 4;
                Tasi(odalar[2].AgunimFloorChunk.transform.position.XY() + new Vector2(4f, -6f));
                return;
            }
            if (asama == 4)
            {
                // The floor collapses when Agunim dies; fall through the pit.
                IntVector2 h = (IntVector2)AccessTools.Field(typeof(BulletPastRoomController), "m_agunimFloorBasePosition").GetValue(odalar[2]) + new IntVector2(2, 1);
                if (o == odalar[2].transform.position.GetAbsoluteRoom() && !GameManager.Instance.Dungeon.data[h].fallingPrevented)
                { Durum("the floor collapsed"); asama = 5; Resim("pit"); k.WarpToPoint(h.ToVector2()); }
            }
        }

        // ---------- Duel ----------

        private static float Can(PlayerController p) { return p.healthHaver.GetCurrentHealth() * 2f + p.healthHaver.Armor; }

        private static IEnumerator Duello(string on, string[] par)
        {
            GameManager gm = GameManager.Instance;
            Durum("duel started");
            Resim(on + "duel");
            int kazanan = int.Parse(Oku(par, "k", "0"));
            // Everyone walks once the conversation ends (play time starts with player 1's first move).
            var ilk = new Vector2[Kac];
            for (int id = 0; id < Kac; id++) { ilk[id] = P(id).CenterPosition; P(id).healthHaver.IsVulnerable = false; Eller[id].Sol = ilk[id].x < 38f ? Vector2.right : Vector2.left; }
            yield return 0.5f;
            Birak();
            for (int id = 0; id < Kac; id++) Yaz("moving in the duel", id, Vector2.Distance(ilk[id], P(id).CenterPosition) > 0.5f, "");
            foreach (PlayerController p in gm.AllPlayers) p.healthHaver.IsVulnerable = true;
            if (Array.IndexOf(par, "matrix") >= 0)
            {
                Vector2 orta = Vector2.zero;
                for (int id = 0; id < Kac; id++) orta += P(id).CenterPosition / Kac;
                for (int i = 0; i < Kac; i++)
                    for (int j = 0; j < Kac; j++)
                    {
                        if (i == j) continue;
                        for (int x = 0; x < Kac; x++) { P(x).healthHaver.FullHeal(); if (x != i && x != j) P(x).WarpToPoint(orta + new Vector2(x * 1.5f - 3f, 6f)); }
                        P(i).WarpToPoint(orta + new Vector2(-2f, -1f));
                        P(j).WarpToPoint(orta + new Vector2(2f, -1f));
                        P(j).healthHaver.IsVulnerable = true;
                        yield return 0.3f;
                        float once = Can(P(j)), kendi = Can(P(i));
                        float son = Time.realtimeSinceStartup + 4f;
                        while (Time.realtimeSinceStartup < son && P(j) && Can(P(j)) >= once && !P(j).healthHaver.IsDead)
                        {
                            Eller[i].Sag = (P(j).CenterPosition - P(i).CenterPosition).normalized;
                            Eller[i].Basili.Add(Ates(i));
                            yield return 0.12f;
                            Eller[i].Basili.Remove(Ates(i));
                            yield return 0.08f;
                        }
                        Birak();
                        Yaz("P" + (i + 1) + " -> P" + (j + 1) + " bullet damage", i, Can(P(j)) < once, once + " -> " + Can(P(j)) + ", gun " + (P(i).CurrentGun ? P(i).CurrentGun.name : "-"));
                        P(j).healthHaver.IsVulnerable = false;
                        P(j).healthHaver.FullHeal();
                        if (!GameManager.PVP_ENABLED) { Yaz("duel ended early", i, false, ""); yield break; }
                    }
                Resim(on + "matrix");
            }
            var olecek = new List<int>();
            for (int id = 0; id < Kac; id++) if (id != kazanan) olecek.Add(id);
            bool birlikte = Array.IndexOf(par, "together") >= 0;
            for (int i = 0; i < olecek.Count; i++)
            {
                PlayerController p = P(olecek[i]);
                p.healthHaver.IsVulnerable = true;
                p.healthHaver.Armor = 0f;
                p.healthHaver.ApplyDamage(1000f, Vector2.zero, "self-test", CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                Bilgi("killed in the duel P" + (olecek[i] + 1));
                if (birlikte && i == olecek.Count - 1)
                {
                    PlayerController q = P(kazanan);
                    q.healthHaver.IsVulnerable = true;
                    q.healthHaver.Armor = 0f;
                    q.healthHaver.ApplyDamage(1000f, Vector2.zero, "self-test", CoreDamageTypes.None, DamageCategory.Unstoppable, true);
                    Bilgi("killed on the same frame P" + (kazanan + 1));
                }
                yield return null;
                yield return null;
                bool sonuncu = i == olecek.Count - 1;
                Yaz("P" + (olecek[i] + 1) + " dies, the duel " + (sonuncu ? "ends" : "goes on"), olecek[i], GameManager.PVP_ENABLED != sonuncu, "PVP " + GameManager.PVP_ENABLED);
                if (!sonuncu)
                {
                    yield return 3f;
                    Durum("after a death");
                    // Can the dead interfere: try walking, a blank and shooting.
                    Vector2 yer = p.CenterPosition;
                    Eller[olecek[i]].Sol = Vector2.right;
                    Eller[olecek[i]].Basili.Add(Ates(olecek[i]));
                    yield return 0.7f;
                    Birak();
                    Yaz("the dead don't interfere", olecek[i], (!p.IsGhost || !p.IsVisible) && Vector2.Distance(yer, p.CenterPosition) < 0.2f, "distance " + Vector2.Distance(yer, p.CenterPosition).ToString("0.0") + ", ghost " + p.IsGhost + ", visible " + p.IsVisible);
                    Resim(on + "dead" + i);
                    if (!GameManager.PVP_ENABLED) break;
                }
            }
            Durum("duel finished, expected winner P" + (kazanan + 1));
        }
    }

    /// <summary>Self-test only: on a copied save the first ending unlocks a lot; don't let the cards hold up the ending page.</summary>
    [HarmonyPatch(typeof(GameManager), "GetQueuedTrackables")]
    internal static class SinamadaKartYok
    {
        private static void Postfix(List<EncounterDatabaseEntry> __result) { if (Sinama.Acik) __result.Clear(); }
    }

    /// <summary>Self-test only: writes on-screen dialogue to the log.</summary>
    [HarmonyPatch(typeof(TextBoxManager), "SetText")]
    internal static class SinamadaKonusma
    {
        private static void Prefix(string text) { if (Sinama.Acik) Eklenti.Gunluk.LogInfo("DIALOGUE: " + text.Replace("\n", " ")); }
    }
}
