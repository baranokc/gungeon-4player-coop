using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Dungeonator;
using Pathfinding;
using HarmonyLib;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>
    /// Endings. The game assumes the hero of a past is always player 1. If someone else was shot, PrimaryPlayer becomes
    /// that player and SecondaryPlayer becomes player 1 (numbers, controllers and HUD positions stay the same).
    /// If player 1 or the Cultist was shot, the hero is 0 and nothing changes in a two-player game.
    /// </summary>
    internal static class OyunSonu
    {
        /// <summary>Self-test only: turns the fixes off to measure the game's original behaviour.</summary>
        internal static bool Kapali;
        internal static int Kahraman;
        /// <summary>The 3rd or 4th player under the needle at the chest.</summary>
        internal static int Nisan = -1;
        /// <summary>While above zero, the player properties return the real player 1 and player 2.</summary>
        internal static int Ham;

        internal static bool Gecmiste
        {
            get { return GameManager.HasInstance && GameManager.Instance.CurrentLevelOverrideState == GameManager.LevelOverrideState.CHARACTER_PAST; }
        }

        /// <summary>Off in a normal two-player past.</summary>
        internal static bool Devrede { get { return !Kapali && Gecmiste && (Esit.Var || Kahraman > 0); } }

        internal static void Sifirla() { Kahraman = 0; Nisan = -1; Duello.Bitir(); Gemiler.Sifirla(); }

        internal static IEnumerable<PlayerController> Otekiler(bool ilkIkiDahil)
        {
            GameManager gm = GameManager.Instance;
            PlayerController k = gm.PrimaryPlayer, i = gm.SecondaryPlayer;
            foreach (PlayerController p in gm.AllPlayers)
                if (p && p != k && (ilkIkiDahil || p != i)) yield return p;
        }

        private static readonly float[] _uzakta = new float[Oyuncular.EnFazla];
        private static bool _arabada;
        private static ConvictPastController _convict;

        internal static void Guncelle()
        {
            if (!Devrede || GameManager.Instance.IsLoadingLevel || Dungeon.IsGenerating || Duello.Acik) { _arabada = false; return; }
            PlayerController k = GameManager.Instance.PrimaryPlayer;
            if (!k) return;
            Araba(k);
            SilahsizKalma(k);
            KonusmadaTopla(k);
        }

        /// <summary>Anyone off screen during a conversation moves next to the hero.</summary>
        private static void KonusmadaTopla(PlayerController k)
        {
            CameraController c = GameManager.Instance.MainCameraController;
            bool uygun = c && c.ManualControl && !TimeTubeCreditsController.IsTimeTubing && !GameManager.Instance.IsPaused && !GameManager.IsBossIntro
                && !k.IsFalling && k.gameObject.activeSelf && !_arabada && c.PointIsVisible(k.CenterPosition, 0f);
            foreach (PlayerController p in Otekiler(true))
            {
                int id = p.PlayerIDX;
                if (id < 0 || id >= _uzakta.Length) continue;
                if (!uygun || !Oyuncular.Yasiyor(p) || !p.gameObject.activeSelf || p.IsFalling || c.PointIsVisible(p.CenterPosition, 0f)) { _uzakta[id] = 0f; continue; }
                _uzakta[id] += BraveTime.DeltaTime;
                if (_uzakta[id] < 0.4f) continue;
                _uzakta[id] = 0f;
                Getir(p, k);
            }
        }

        internal static void Getir(PlayerController p, PlayerController kime)
        {
            Eklenti.Gunluk.LogInfo("P" + (p.PlayerIDX + 1) + " moved next to P" + (kime.PlayerIDX + 1) + ".");
            if (p is PlayerSpaceshipController)
            {
                p.WarpToPoint(kime.transform.position.XY() + new Vector2((p.PlayerIDX - kime.PlayerIDX) * 3f, 0f));
                return;
            }
            Birlesme.Tek = true;
            try { p.ReuniteWithOtherPlayer(kime, true); }
            finally { Birlesme.Tek = false; }
        }

        /// <summary>The Convict's car: the game waits for the second player. When the hero gets in, everyone does.</summary>
        private static void Araba(PlayerController k)
        {
            if (k.characterIdentity != PlayableCharacters.Convict) return;
            if (!_convict) _convict = UnityEngine.Object.FindObjectOfType<ConvictPastController>();
            if (!_convict || !_convict.Car) return;
            Vector2 orta = _convict.Car.Sprite.WorldCenter;
            if (_convict.Car.IsPlaying("getaway_car_open") || _convict.Car.IsPlaying("getaway_car_close"))
            {
                if (!_arabada && Vector2.Distance(orta, k.CenterPosition) < 0.8f)
                {
                    _arabada = true;
                    foreach (PlayerController p in Otekiler(true))
                        p.WarpToPoint(p.transform.position.XY() + (k.CenterPosition - p.CenterPosition));
                }
            }
            if (!_arabada || TimeTubeCreditsController.IsTimeTubing) return;
            foreach (PlayerController p in Otekiler(false))
            {
                if (k.IsVisible) continue;
                p.IsVisible = false;
                p.transform.position = k.transform.position;
                p.specRigidbody.Reinitialize();
            }
        }

        /// <summary>
        /// In the Bullet's own past everyone uses the Bullet's gun; the game only gives it to the first two.
        /// A Bullet helping in someone else's past has no gun either, so they get the one they started the run with.
        /// </summary>
        private static void SilahsizKalma(PlayerController k)
        {
            if (k is PlayerSpaceshipController || k.IsFalling || k.CurrentInputState != PlayerInputState.AllInput) return;
            bool bullet = k.characterIdentity == PlayableCharacters.Bullet;
            if (bullet && !k.CurrentGun) return;
            foreach (PlayerController p in Otekiler(true))
            {
                if (!Oyuncular.Yasiyor(p) || p.inventory == null || p.inventory.AllGuns.Count > 0) continue;
                int no = bullet ? k.CurrentGun.PickupObjectId : p.startingGunIds.Count > 0 ? p.startingGunIds[0] : 38;
                Gun g = PickupObjectDatabase.GetById(no) as Gun;
                if (!g) continue;
                p.inventory.AddGunToInventory(g, true);
                Eklenti.Gunluk.LogInfo("P" + (p.PlayerIDX + 1) + " got a gun in the past: " + g.name);
            }
        }

        /// <summary>In the Pilot's past the game creates only two ships, and the hero is always player 1.</summary>
        internal static void Uretildi(Dungeon d)
        {
            GameManager gm = GameManager.Instance;
            if (Kapali || !Oyuncular.CoopTuru || d.LevelOverrideType != GameManager.LevelOverrideState.CHARACTER_PAST) return;
            PlayerController ilk = null;
            foreach (PlayerController p in UnityEngine.Object.FindObjectsOfType<PlayerController>())
                if (p is PlayerSpaceshipController && p.PlayerIDX == 0) ilk = p;
            if (ilk)
            {
                // Everyone without a ship goes; those from the previous floor waiting to be removed must not keep a number.
                bool gemiVar = false;
                foreach (PlayerController p in UnityEngine.Object.FindObjectsOfType<PlayerController>())
                {
                    if (p is PlayerSpaceshipController) { gemiVar |= p.PlayerIDX == 1; continue; }
                    p.PlayerIDX = -1;
                    p.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(p.gameObject);
                }
                gm.PrimaryPlayer = ilk;
                gm.SecondaryPlayer = null;
                if (!gemiVar) Oyuncular.GemiYap(1);
                for (int id = 2; id < Oyuncular.EnFazla; id++)
                    if (Oyuncular.Istenen(id)) Oyuncular.GemiYap(id);
                if (Kahraman > 0)
                {
                    PlayerController k = Oyuncular.Bul(Kahraman);
                    if (k) { k.PlayerIDX = 0; k.ActorName = "Player ID 0"; ilk.PlayerIDX = Kahraman; ilk.ActorName = "Player ID " + Kahraman; }
                }
                gm.PrimaryPlayer = null;
                gm.SecondaryPlayer = null;
                gm.RefreshAllPlayers();
                Gemiler.Giydir();
                foreach (PlayerController p in gm.AllPlayers) Eklenti.Gunluk.LogInfo("Ship: P" + (p.PlayerIDX + 1) + " " + p.name);
            }
            else if (d.StripPlayerOnArrival)
                foreach (PlayerController p in gm.AllPlayers)
                {
                    if (!Oyuncular.Ek(p)) continue;
                    p.inventory.DestroyAllGuns();
                    p.RemoveAllActiveItems();
                    p.RemoveAllPassiveItems();
                }
        }
    }

    // ---------- Hero ----------

    [HarmonyPatch(typeof(GameManager), "PrimaryPlayer", MethodType.Getter)]
    internal static class KahramanBirinci
    {
        private static bool Prefix(ref PlayerController __result)
        {
            if (OyunSonu.Kahraman <= 0 || OyunSonu.Ham > 0) return true;
            PlayerController p = Oyuncular.Bul(OyunSonu.Kahraman);
            if (!p) return true;
            __result = p;
            return false;
        }
    }

    /// <summary>Player creation writes the number to PrimaryPlayer and the reload warning finds its place by order: the real order is needed.</summary>
    [HarmonyPatch]
    internal static class GercekSira
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Dungeon), "GeneratePlayerIfNecessary");
            yield return AccessTools.Method(typeof(GameUIRoot), "UpdateReloadLabelsOnCameraFinishedFrame");
        }
        private static void Prefix() { OyunSonu.Ham++; }
        private static void Finalizer() { OyunSonu.Ham--; }
    }

    /// <summary>Quick restart stores player 1's costume: reset the hero first.</summary>
    [HarmonyPatch(typeof(GameManager), "QuickRestart")]
    internal static class YenidenBaslarken
    {
        private static void Prefix() { OyunSonu.Sifirla(); }
    }

    /// <summary>On quick restart the game always makes player 2 the Cultist; keep the chosen character.</summary>
    [HarmonyPatch(typeof(GameManager), "CoopPlayerPrefabForNewGame", MethodType.Getter)]
    internal static class IkinciKarakterKalsin
    {
        private static readonly AccessTools.FieldRef<GameObject> Istenen = AccessTools.StaticFieldRefAccess<GameObject>(AccessTools.Field(typeof(GameManager), "m_coopPlayerPrefabForNewGame"));
        private static void Postfix(ref GameObject __result) { GameObject i = Istenen(); if (i) __result = i; }
    }

    [HarmonyPatch(typeof(GameManager), "ClearActiveGameData")]
    internal static class KosuTemizligi
    {
        private static void Prefix() { OyunSonu.Sifirla(); }
    }

    // ---------- Chest ----------

    [HarmonyPatch(typeof(ArkController), "CheckPlayerTarget")]
    internal static class HerkesVurulabilsin
    {
        private static readonly MethodInfo Asil = AccessTools.Method(typeof(ArkController), "CheckPlayerTarget");
        private static bool _icinde;

        private static void Postfix(ArkController __instance, PlayerController target, Transform clockhairTransform, ref bool __result)
        {
            if (_icinde || OyunSonu.Kapali || !Esit.Var) return;
            if (target == Oyuncular.Bul(0)) { OyunSonu.Nisan = -1; return; }
            if (__result && target.PlayerIDX == 1) { OyunSonu.Nisan = -1; return; }
            // When it is the second player's turn, players 3 and 4 are checked too; on a match they become the "second player" for now.
            __result = false;
            OyunSonu.Nisan = -1;
            _icinde = true;
            try
            {
                for (int id = 1; id < Oyuncular.EnFazla; id++)
                {
                    PlayerController p = Oyuncular.Bul(id);
                    if (!Oyuncular.Yasiyor(p) || !(bool)Asil.Invoke(__instance, new object[] { p, clockhairTransform })) continue;
                    __result = true;
                    if (id >= 2) OyunSonu.Nisan = id;
                    return;
                }
            }
            finally { _icinde = false; }
        }
    }

    /// <summary>The bullet was fired: we know who was shot.</summary>
    [HarmonyPatch(typeof(TimeTubeCreditsController), "HandleTimeTubeCredits")]
    internal static class KursunAtildi
    {
        private static void Prefix(TimeTubeCreditsController __instance, int shotPlayerID)
        {
            if (OyunSonu.Kapali) return;
            if (OyunSonu.Kahraman > 0) __instance.ForceNoTimefallForCoop = false;
            if (GameManager.Instance.CurrentLevelOverrideState != GameManager.LevelOverrideState.END_TIMES) return;
            OyunSonu.Nisan = -1;
            OyunSonu.Kahraman = 0;
            Duello.Cagiran = shotPlayerID;
            Gemiler.Sakla();
            PlayerController bir = Oyuncular.Bul(0), v = Oyuncular.Bul(shotPlayerID);
            if (shotPlayerID <= 0 || !v || !bir) return;
            // Player 1 counts as the one who made the bullet; if the past is locked, the ending screen stays as in the game.
            if (!bir.PastAccessible || !GameStatsManager.Instance.GetFlag(GungeonFlags.BLACKSMITH_BULLET_COMPLETE)) return;
            if (v.characterIdentity == PlayableCharacters.CoopCultist) return;
            v.PastAccessible = true;
            OyunSonu.Kahraman = shotPlayerID;
            Eklenti.Gunluk.LogInfo("Shot: P" + (shotPlayerID + 1) + " " + v.characterIdentity + ": hero of the past.");
        }
    }

    /// <summary>The game pulls only one of the others to the chest.</summary>
    [HarmonyPatch(typeof(ArkController), "Interact")]
    internal static class SandigaToplan
    {
        private static void Postfix(PlayerController interactor)
        {
            if (OyunSonu.Kapali || !Esit.Var) return;
            int n = 0;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
            {
                if (p == interactor || !Oyuncular.Yasiyor(p)) continue;
                // Players standing on top of each other can't be shot separately.
                bool cakisik = false;
                foreach (PlayerController o in GameManager.Instance.AllPlayers)
                    if (o != p && o.PlayerIDX < p.PlayerIDX && Vector2.Distance(o.CenterPosition, p.CenterPosition) < 1.3f) cakisik = true;
                float m = Vector2.Distance(p.CenterPosition, interactor.CenterPosition);
                n++;
                if (m <= 7f && m >= 1.3f && !cakisik) continue;
                Vector2 yer = interactor.transform.position.XY() + new Vector2(n == 1 ? -2.2f : n == 2 ? 2.2f : 0f, n == 3 ? -2.2f : -0.5f);
                p.WarpToPoint(yer, true);
            }
        }
    }

    // ---------- Pasts ----------

    [HarmonyPatch(typeof(PastCameraUtility), "LockConversation")]
    internal static class KonusmaKilidi
    {
        private static void Postfix(Vector2 lockPos)
        {
            if (!OyunSonu.Devrede) return;
            foreach (PlayerController p in OyunSonu.Otekiler(false)) p.SetInputOverride("past");
            if (Duello.Acik) return;
            // Leave nobody behind a door: everyone moves next to the player closest to the conversation.
            PlayerController en = null;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
                if (Oyuncular.Yasiyor(p) && p.gameObject.activeSelf && (!en || Vector2.Distance(p.CenterPosition, lockPos) < Vector2.Distance(en.CenterPosition, lockPos))) en = p;
            if (!en || en.IsFalling) return;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
                if (p != en && Oyuncular.Yasiyor(p) && p.gameObject.activeSelf && !p.IsFalling && Vector2.Distance(p.CenterPosition, en.CenterPosition) > 14f) OyunSonu.Getir(p, en);
        }
    }

    [HarmonyPatch(typeof(PastCameraUtility), "UnlockConversation")]
    internal static class KonusmaAcildi
    {
        private static void Postfix()
        {
            if (OyunSonu.Kapali || !GameManager.HasInstance) return;
            foreach (PlayerController p in GameManager.Instance.AllPlayers) if (Oyuncular.Ek(p) || OyunSonu.Kahraman > 0) p.ClearInputOverride("past");
        }
    }

    /// <summary>Some conversations in the pasts only work with player 1; let the hero talk whatever their number is.</summary>
    [HarmonyPatch(typeof(TalkDoerLite), "Interact")]
    internal static class KahramanKonussun
    {
        private static void Prefix(TalkDoerLite __instance, PlayerController interactor)
        {
            if (OyunSonu.Kahraman > 0 && interactor && interactor.PlayerIDX == OyunSonu.Kahraman) __instance.PreventCoopInteraction = false;
        }
    }

    /// <summary>Thought bubbles in the pasts only listen to the first two players.</summary>
    [HarmonyPatch(typeof(BraveInput), "WasAdvanceDialoguePressed", new Type[0])]
    internal static class BalonuGec
    {
        private static bool _icinde;
        private static void Postfix(BraveInput __instance, ref bool __result)
        {
            if (__result || _icinde || !OyunSonu.Devrede || Cihazlar.OyuncuNo(__instance) != 0) return;
            _icinde = true;
            try
            {
                for (int id = 1; id < Oyuncular.EnFazla; id++)
                    if (Oyuncular.Bul(id) && BraveInput.HasInstanceForPlayer(id) && BraveInput.GetInstanceForPlayer(id).WasAdvanceDialoguePressed()) { __result = true; return; }
            }
            finally { _icinde = false; }
        }
    }

    /// <summary>In the Bullet's past the game takes the gun of the second player only; the others start the same way.</summary>
    [HarmonyPatch(typeof(BulletPastRoomController), "Start")]
    internal static class BulletSilahlari
    {
        private static void Prefix(BulletPastRoomController __instance)
        {
            if (!OyunSonu.Devrede || __instance.RoomIdentifier != BulletPastRoomController.BulletRoomCategory.ROOM_A) return;
            foreach (PlayerController p in OyunSonu.Otekiler(true)) if (p.inventory != null) p.inventory.DestroyAllGuns();
        }
    }

    [HarmonyPatch(typeof(PilotPastController), "OnBossKilled")]
    internal static class GemilerDonsun
    {
        private static void Prefix()
        {
            if (!OyunSonu.Devrede) return;
            foreach (PlayerController p in OyunSonu.Otekiler(false)) if (!p.gameObject.activeSelf) p.ResurrectFromBossKill();
        }
    }

    /// <summary>The Bullet's past writes its flag to the character who started the run (P1); it belongs to the hero.</summary>
    [HarmonyPatch(typeof(GameStatsManager), "SetCharacterSpecificFlag", new[] { typeof(CharacterSpecificGungeonFlags), typeof(bool) })]
    internal static class IsaretKahramana
    {
        private static bool Prefix(GameStatsManager __instance, CharacterSpecificGungeonFlags flag, bool value)
        {
            if (OyunSonu.Kahraman <= 0 || flag != CharacterSpecificGungeonFlags.KILLED_PAST) return true;
            PlayerController k = Oyuncular.Bul(OyunSonu.Kahraman);
            if (!k) return true;
            __instance.SetCharacterSpecificFlag(k.characterIdentity, flag, value);
            return false;
        }
    }

    // ---------- Duel ----------

    /// <summary>Cultist duel for three and four players: everyone for themselves, last one standing wins. With two, the game's own duel runs.</summary>
    internal static class Duello
    {
        internal static bool Acik;
        /// <summary>The one shot with the bullet (Cultist).</summary>
        internal static int Cagiran = -1;
        private static bool _savas;

        internal static void Bitir() { Acik = false; _savas = false; }

        internal static int Kalan()
        {
            int n = 0;
            foreach (PlayerController p in GameManager.Instance.AllPlayers) if (Oyuncular.Yasiyor(p)) n++;
            return n;
        }

        /// <summary>The last player can't die: if two die at once, the one hit later survives and wins.</summary>
        internal static bool Olmesin(HealthHaver h)
        {
            if (!Acik) return false;
            PlayerController p = h.GetComponent<PlayerController>();
            if (!p || h.IsAlive) return false;
            if (_savas)
                foreach (PlayerController o in GameManager.Instance.AllPlayers) if (o != p && Oyuncular.Yasiyor(o)) return false;
            if (p.characterIdentity == PlayableCharacters.Robot) h.Armor = 1f; else h.ForceSetCurrentHealth(0.5f);
            h.IsVulnerable = false;
            return true;
        }

        private static void Herkes(Action<PlayerController> is_) { foreach (PlayerController p in GameManager.Instance.AllPlayers) if (p) is_(p); }

        private static void Esitle(PlayerController p)
        {
            // Everyone dies in six hits: three hearts, or six armor for the Robot.
            if (p.characterIdentity == PlayableCharacters.Robot) { p.healthHaver.Armor = 6f; return; }
            p.stats.SetBaseStatValue(PlayerStats.StatType.Health, 3f, p);
            p.healthHaver.Armor = 0f;
            p.healthHaver.FullHeal();
        }

        /// <summary>The gun picture on the table is hidden twice because its content may be set up later.</summary>
        private static void MasalariGizle()
        {
            foreach (RewardPedestal m in UnityEngine.Object.FindObjectsOfType<RewardPedestal>())
            {
                var resim = AccessTools.Field(typeof(RewardPedestal), "m_itemDisplaySprite").GetValue(m) as tk2dBaseSprite;
                Eklenti.Gunluk.LogInfo("Duel table picture: " + (resim ? resim.name : "none"));
                if (resim && resim.gameObject != m.gameObject) resim.gameObject.SetActive(false);
            }
        }

        /// <summary>A corner that can be reached on foot from the middle and fits on one screen.</summary>
        internal static Vector2 Yer(RoomHandler oda, Vector2 orta, int id)
        {
            Vector2 istenen = orta + new Vector2(id % 2 == 0 ? -11f : 11f, id < 2 ? 4f : -2.5f);
            var iki = new IntVector2(2, 2);
            IntVector2? merkez = oda.GetNearestAvailableCell(orta, iki, CellTypes.FLOOR);
            if (!merkez.HasValue) return orta;
            var adaylar = new List<IntVector2>();
            for (int x = -13; x <= 13; x++)
                for (int y = -6; y <= 4; y++)
                {
                    IntVector2 c = orta.ToIntVector2(VectorConversions.Floor) + new IntVector2(x, y);
                    if (GameManager.Instance.Dungeon.data.CheckInBoundsAndValid(c) && c.ToVector2().GetAbsoluteRoom() == oda
                        && Pathfinder.Instance.IsPassable(c, iki, CellTypes.FLOOR)) adaylar.Add(c);
                }
            adaylar.Sort((a, b) => Vector2.Distance(a.ToVector2(), istenen).CompareTo(Vector2.Distance(b.ToVector2(), istenen)));
            for (int n = 0; n < adaylar.Count && n < 60; n++)
            {
                Path yol;
                if (Pathfinder.Instance.GetPath(adaylar[n], merkez.Value, out yol, iki, CellTypes.FLOOR) && yol != null && yol.WillReachFinalGoal)
                    return adaylar[n].ToVector2() + new Vector2(0.5f, 0.5f);
            }
            return merkez.Value.ToVector2() + new Vector2(0.5f, 0.5f);
        }

        /// <summary>
        /// The game starts two players unarmed and puts a gun on each of two tables. That isn't enough for three or four:
        /// the tables are disabled and everyone gets the same gun when the conversation ends.
        /// </summary>
        private static Gun MasaSilahi(RoomHandler oda, ref Vector2 orta)
        {
            Gun g = null;
            Vector2 toplam = Vector2.zero;
            int n = 0;
            foreach (RewardPedestal m in UnityEngine.Object.FindObjectsOfType<RewardPedestal>())
            {
                PickupObject icerik = m.contents ? m.contents : m.SpecificItemId >= 0 ? PickupObjectDatabase.GetById(m.SpecificItemId) : null;
                Eklenti.Gunluk.LogInfo("Duel table @ " + m.transform.position + ": " + (icerik ? icerik.name + " #" + icerik.PickupObjectId : "empty"));
                if (!(icerik is Gun)) continue;
                if (!g) g = PickupObjectDatabase.GetById(icerik.PickupObjectId) as Gun;
                toplam += m.transform.position.XY() + new Vector2(0.9f, 1f);
                n++;
                m.pickedUp = true;
                oda.DeregisterInteractable(m);
                m.enabled = false;
            }
            if (n > 0) orta = toplam / n;
            return g ? g : PickupObjectDatabase.GetById(38) as Gun;
        }

        internal static IEnumerator Akis(CoopPastController sahne)
        {
            GameManager gm = GameManager.Instance;
            Acik = true;
            _savas = false;
            Herkes(p => { p.SetInputOverride("duel"); p.healthHaver.IsVulnerable = false; });
            yield return null;
            Pixelator.Instance.TriggerPastFadeIn();
            GameStatsManager.Instance.SetFlag(GungeonFlags.COOP_PAST_REACHED, true);
            GameStatsManager.Instance.SetFlag(GungeonFlags.ITEMSPECIFIC_SUNLIGHT_SPEAR_UNLOCK, true);
            yield return null;
            // The game puts the players in its own spots as loading ends; the corners are chosen after that.
            while (gm.IsLoadingLevel || Dungeon.IsGenerating) yield return null;
            yield return new WaitForSeconds(0.3f);
            PlayerController bir = Oyuncular.Bul(0), cultist = Oyuncular.Bul(Cagiran) ?? Oyuncular.Bul(1);
            Vector2 orta = (bir.transform.position.XY() + Oyuncular.Bul(1).transform.position.XY()) / 2f;
            RoomHandler oda = bir.CurrentRoom ?? orta.GetAbsoluteRoom();
            Gun silah = MasaSilahi(oda, ref orta);
            Herkes(p =>
            {
                p.inventory.DestroyAllGuns();
                p.RemoveAllActiveItems();
                p.RemoveAllPassiveItems();
                Esitle(p);
                p.WarpToPoint(Yer(oda, orta, p.PlayerIDX));
                p.healthHaver.IsVulnerable = false;
            });
            yield return null;
            Herkes(p => p.ForceIdleFacePoint(p.CenterPosition.x < orta.x ? Vector2.right : Vector2.left));
            MasalariGizle();
            PastCameraUtility.LockConversation(orta);
            yield return new WaitForSeconds(1f);
            Herkes(p => Eklenti.Gunluk.LogInfo("Duel: P" + (p.PlayerIDX + 1) + " " + p.characterIdentity + " @ " + p.CenterPosition + ", hearts " + p.healthHaver.GetCurrentHealth() + ", armor " + p.healthHaver.Armor + ", on screen " + gm.MainCameraController.PointIsVisible(p.CenterPosition, 0f)));
            yield return sahne.StartCoroutine(Konus(cultist, "#COOPPAST_COOP_01", -1));
            yield return sahne.StartCoroutine(Konus(cultist, "#COOPPAST_COOP_02", -1));
            yield return sahne.StartCoroutine(Konus(bir, "#COOPPAST_PLAYER_01", -1));
            yield return sahne.StartCoroutine(Konus(cultist, "#COOPPAST_COOP_03", -1));
            yield return sahne.StartCoroutine(Konus(bir, "#COOPPAST_PLAYER_02", -1));
            yield return sahne.StartCoroutine(Konus(cultist, "#COOPPAST_COOP_04", -1));
            PastCameraUtility.UnlockConversation();
            Herkes(p => { Gun g = p.inventory.AddGunToInventory(silah, true); if (g) g.LocalInfiniteAmmo = true; });
            GameManager.PVP_ENABLED = true;
            _savas = true;
            MasalariGizle();
            Herkes(p => Eklenti.Gunluk.LogInfo("Duel starts: P" + (p.PlayerIDX + 1) + " @ " + p.CenterPosition + ", gun " + (p.CurrentGun ? p.CurrentGun.name : "-")));
            Herkes(p => { p.ClearInputOverride("duel"); p.healthHaver.IsVulnerable = true; });
            gm.DungeonMusicController.SwitchToBossMusic("Play_MUS_Boss_Theme_Beholster", gm.Dungeon.gameObject);

            var elenen = new HashSet<PlayerController>();
            while (Kalan() > 1)
            {
                Herkes(p => { if (!Oyuncular.Yasiyor(p)) Elendi(p, elenen); });
                yield return null;
            }

            Vector2 merkezYer = (oda.GetNearestAvailableCell(orta, new IntVector2(2, 2), CellTypes.FLOOR) ?? orta.ToIntVector2()).ToVector2();
            PlayerController kazanan = null;
            Herkes(p => { if (Oyuncular.Yasiyor(p)) kazanan = p; else Elendi(p, elenen); });
            if (!kazanan) kazanan = bir;
            _savas = false;
            kazanan.healthHaver.IsVulnerable = false;
            GameManager.PVP_ENABLED = false;
            Herkes(p => p.SetInputOverride("duel"));
            OyunSonu.Kahraman = kazanan.PlayerIDX;
            Eklenti.Gunluk.LogInfo("The duel was won by P" + (kazanan.PlayerIDX + 1) + ".");
            CameraController k = gm.MainCameraController;
            k.OverridePosition = k.transform.position.XY();
            k.SetManualControl(true);
            gm.DungeonMusicController.EndBossMusic();
            while (kazanan.IsFalling) { Herkes(p => { if (p != kazanan) Elendi(p, elenen); }); yield return null; }
            for (float t = 0f; t < 3f; t += BraveTime.DeltaTime) { Herkes(p => { if (p != kazanan) Elendi(p, elenen); }); yield return null; }
            Pixelator.Instance.FadeToBlack(1f);
            yield return new WaitForSeconds(1f);
            kazanan.WarpToPoint(merkezYer);
            yield return null;
            k.SetManualControl(false, false);
            PastCameraUtility.LockConversation(kazanan.CenterPosition);
            kazanan.ForceIdleFacePoint(Vector2.down);
            Pixelator.Instance.FadeToBlack(1f, true);
            yield return new WaitForSeconds(2f);
            if (kazanan.characterIdentity == PlayableCharacters.CoopCultist)
            {
                yield return sahne.StartCoroutine(Konus(kazanan, "#COOPPAST_COOP_WIN_01", -1));
                yield return sahne.StartCoroutine(Konus(kazanan, "#COOPPAST_COOP_WIN_02", 0));
                yield return new WaitForSeconds(0.5f);
                yield return sahne.StartCoroutine(Konus(kazanan, "#COOPPAST_COOP_WIN_02", 1));
            }
            else yield return sahne.StartCoroutine(Konus(kazanan, "#COOPPAST_PLAYER_WIN_01", -1));
            yield return new WaitForSeconds(0.5f);
            GameStatsManager.Instance.SetCharacterSpecificFlag(PlayableCharacters.CoopCultist, CharacterSpecificGungeonFlags.KILLED_PAST, true);
            BraveTime.RegisterTimeScaleMultiplier(0f, sahne.gameObject);
            Pixelator.Instance.FreezeFrame();
            for (float t = 0f; t < ConvictPastController.FREEZE_FRAME_DURATION; t += GameManager.INVARIANT_DELTA_TIME) yield return null;
            BraveTime.ClearMultiplier(sahne.gameObject);
            var jenerik = new TimeTubeCreditsController();
            jenerik.ClearDebris();
            GameObject kenar = GameObject.Find("Foyer_Floor_Borders");
            if (kenar)
            {
                tk2dBaseSprite s = kenar.GetComponent<tk2dBaseSprite>();
                s.HeightOffGround -= 5f;
                s.UpdateZDepth();
            }
            yield return sahne.StartCoroutine(jenerik.HandleTimeTubeCredits(kazanan.sprite.WorldCenter, false, null, kazanan.PlayerIDX));
            AmmonomiconController.Instance.OpenAmmonomicon(true, true);
        }

        /// <summary>The body stays; the player is invisible, doesn't collide and ignores input.</summary>
        private static void Elendi(PlayerController p, HashSet<PlayerController> elenen)
        {
            if (elenen.Add(p)) { p.SetInputOverride("duel"); Eklenti.Gunluk.LogInfo("Duel: P" + (p.PlayerIDX + 1) + " is out, remaining " + Kalan()); }
            if (!p.IsGhost) return;
            if (p.IsVisible) p.IsVisible = false;
            p.specRigidbody.Velocity = Vector2.zero;
            if (p.specRigidbody.enabled) p.specRigidbody.enabled = false;
        }

        private static IEnumerator Konus(PlayerController kim, string anahtar, int sira)
        {
            TextBoxManager.ShowTextBox(kim.transform.position + new Vector3(0.5f, 1.5f, 0f), kim.transform, -1f,
                sira < 0 ? StringTableManager.GetString(anahtar) : StringTableManager.GetExactString(anahtar, sira), string.Empty, false,
                TextBoxManager.BoxSlideOrientation.NO_ADJUSTMENT, true);
            yield return null;
            // Nobody has to wait for someone who is away: anyone can skip.
            bool gecildi = false;
            while (!gecildi)
            {
                for (int id = 0; id < Oyuncular.EnFazla; id++)
                    if (Oyuncular.Bul(id) && BraveInput.GetInstanceForPlayer(id).WasAdvanceDialoguePressed()) gecildi = true;
                yield return null;
            }
            TextBoxManager.ClearTextBox(kim.transform);
        }
    }

    [HarmonyPatch(typeof(CoopPastController), "Start")]
    internal static class DuelloBaslar
    {
        private static bool Prefix(CoopPastController __instance)
        {
            if (OyunSonu.Kapali || !Esit.Var) return true;
            __instance.StartCoroutine(Duello.Akis(__instance));
            return false;
        }
    }

    [HarmonyPatch(typeof(CoopPastController), "Update")]
    internal static class DuelloKarari
    {
        private static bool Prefix()
        {
            if (!Duello.Acik) return true;
            GameManager.Instance.IsFoyer = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(HealthHaver), "Die")]
    internal static class SonKisiOlmez
    {
        private static bool Prefix(HealthHaver __instance) { return !Duello.Olmesin(__instance); }
    }
}
