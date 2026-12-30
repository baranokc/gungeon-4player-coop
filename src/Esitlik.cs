using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Dungeonator;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>Shared helpers that give players 3 and 4 what player 2 can do.</summary>
    internal static class Esit
    {
        /// <summary>Is there at least one extra player? If not, no patch changes any behaviour.</summary>
        internal static bool Var
        {
            get { return Oyuncular.CoopAcik && GameManager.Instance.AllPlayers.Length > 2; }
        }

        internal static bool Olu(PlayerController p)
        {
            return p && (p.IsGhost || (p.healthHaver != null && p.healthHaver.IsDead));
        }

        internal static List<PlayerController> Oluler()
        {
            var l = new List<PlayerController>();
            foreach (PlayerController p in GameManager.Instance.AllPlayers) if (Olu(p)) l.Add(p);
            return l;
        }

        internal static List<PlayerController> Yasayanlar(PlayerController haric)
        {
            var l = new List<PlayerController>();
            foreach (PlayerController p in GameManager.Instance.AllPlayers) if (p != haric && Oyuncular.Yasiyor(p)) l.Add(p);
            return l;
        }

        private static readonly AccessTools.FieldRef<PlayerStats, List<float>> Degerler =
            AccessTools.FieldRefAccess<PlayerStats, List<float>>("StatValues");

        /// <summary>Have the stats been calculated? Not yet on the frame the player spawns.</summary>
        internal static bool Hazir(PlayerController p) { return p && p.stats != null && Degerler(p.stats) != null; }

        internal static IEnumerable<PlayerController> Ekler()
        {
            foreach (PlayerController p in GameManager.Instance.AllPlayers) if (Oyuncular.Ek(p)) yield return p;
        }

        // ---------- Bring back anyone left off screen ----------

        private static readonly float[] _disarida = new float[Oyuncular.EnFazla];

        /// <summary>Some shared teleports only move two players; anyone left off screen joins the others after 1.5 s.</summary>
        internal static void GerideKalan()
        {
            GameManager gm = GameManager.Instance;
            CameraController k = gm.MainCameraController;
            bool uygun = Var && !Duello.Acik && !gm.IsPaused && !gm.IsLoadingLevel && !Dungeon.IsGenerating && !GameManager.IsBossIntro
                && k != null && !k.ManualControl && !gm.IsFoyer;
            for (int id = 0; id < _disarida.Length; id++)
            {
                PlayerController p = uygun ? Oyuncular.Bul(id) : null;
                if (!Oyuncular.Yasiyor(p) || p.IsFalling || p.IsInMinecart || p.CurrentInputState != PlayerInputState.AllInput
                    || p.IgnoredByCamera || k.PointIsVisible(p.CenterPosition, 0.05f))
                {
                    _disarida[id] = 0f;
                    continue;
                }
                _disarida[id] += BraveTime.DeltaTime;
                if (_disarida[id] < 1.5f) continue;
                _disarida[id] = 0f;
                foreach (PlayerController b in Yasayanlar(p))
                {
                    if (b.IsFalling || !k.PointIsVisible(b.CenterPosition, 0f)) continue;
                    Eklenti.Gunluk.LogInfo("P" + (id + 1) + " was off screen, moved next to P" + (b.PlayerIDX + 1) + ".");
                    Birlesme.Tek = true;
                    try { p.ReuniteWithOtherPlayer(b, true); }
                    finally { Birlesme.Tek = false; }
                    break;
                }
            }
        }
    }

    // ---------- The "other player" ----------

    /// <summary>
    /// The game knows a single "other". With three or more: if that player is dead, use a living one;
    /// for revives, use a dead one. This way the run also ends only when everyone is dead.
    /// </summary>
    [HarmonyPatch(typeof(GameManager), "GetOtherPlayer")]
    internal static class DigerOyuncu
    {
        internal static int OluAra;

        private static readonly AccessTools.FieldRef<PlayerController, bool> Klon =
            AccessTools.FieldRefAccess<PlayerController, bool>("m_cloneWaitingForCoopDeath");

        private static void Postfix(PlayerController p, ref PlayerController __result)
        {
            if (!Esit.Var) return;
            if (OluAra > 0)
            {
                foreach (PlayerController o in Esit.Oluler()) if (o != p) { __result = o; return; }
                return;
            }
            if (Oyuncular.Yasiyor(__result)) return;
            PlayerController b = Oyuncular.YasayanBaska(p);
            if (b) { __result = b; return; }
            // Everyone is dead: whoever has a pending clone or Dark Souls revive.
            foreach (PlayerController o in GameManager.Instance.AllPlayers)
                if (o && o != p && (Klon(o) || (o.IsDarkSoulsHollow && o.IsGhost))) { __result = o; return; }
        }
    }

    [HarmonyPatch]
    internal static class DiriltenIsler
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(HealPlayerItem), "DoEffect");
            yield return AccessTools.Method(typeof(BulletVeilController), "OnPreWarp");
            yield return AccessTools.Method(typeof(Chest), "Open");
        }
        private static void Prefix() { DigerOyuncu.OluAra++; }
        private static void Finalizer() { DigerOyuncu.OluAra--; }
    }

    // ---------- Revive ----------

    /// <summary>The game turns a chest into a revive chest when one player is left; with three or four, one dead player is enough.</summary>
    [HarmonyPatch(typeof(GameManager), "NumberOfLivingPlayers", MethodType.Getter)]
    internal static class YasayanSayisi
    {
        private static void Postfix(ref int __result)
        {
            if (__result > 1 && Esit.Var && Esit.Oluler().Count > 0) __result = 1;
        }
    }

    [HarmonyPatch]
    internal static class HerkesDirilsin
    {
        private static bool _icinde;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PlayerController), "ResurrectFromBossKill");
            yield return AccessTools.Method(typeof(PlayerController), "ResurrectFromChest");
        }

        /// <summary>The game only looks for the dead among the first two; if it picks a living player, switch to one who is really dead.</summary>
        private static bool Prefix(PlayerController __instance, MethodBase __originalMethod, object[] __args)
        {
            if (Duello.Acik) return false;
            if (_icinde || !Esit.Var) return true;
            List<PlayerController> oluler = Esit.Oluler();
            _icinde = true;
            try
            {
                foreach (PlayerController o in oluler)
                {
                    o.gameObject.SetActive(true);
                    o.specRigidbody.enabled = true;
                    o.sprite.renderer.enabled = true;
                    __originalMethod.Invoke(o, __args);
                    Eklenti.Gunluk.LogInfo("P" + (o.PlayerIDX + 1) + " revived (" + __originalMethod.Name + ").");
                }
            }
            finally { _icinde = false; }
            return false;
        }
    }

    [HarmonyPatch(typeof(Chest), "RoomEntered")]
    internal static class SandikOdasi
    {
        internal static int Icinde;
        private static void Prefix() { Icinde++; }
        private static void Finalizer() { Icinde--; }
    }

    /// <summary>Don't turn a revive chest back just because players 1 and 2 are alive.</summary>
    [HarmonyPatch(typeof(Chest), "UnbecomeCoopChest")]
    internal static class SandikKalsin
    {
        private static bool Prefix() { return SandikOdasi.Icinde == 0 || !Esit.Var || Esit.Oluler().Count == 0; }
    }

    [HarmonyPatch(typeof(HealPlayerItem), "CanBeUsed")]
    internal static class DiriltenEsya
    {
        private static void Postfix(HealPlayerItem __instance, ref bool __result)
        {
            if (!__result && __instance.DoesRevive && Esit.Var && Esit.Oluler().Count > 0) __result = true;
        }
    }

    // ---------- Teleporting together ----------

    [HarmonyPatch(typeof(PlayerController), "ReuniteWithOtherPlayer")]
    internal static class Birlesme
    {
        /// <summary>Move only the player it was called for.</summary>
        internal static bool Tek;

        private static void Postfix(PlayerController __instance, PlayerController other, bool useDefaultVFX)
        {
            // A ghost returns to the screen on its own; that is a single-player move.
            if (Tek || __instance.IsGhost || !Esit.Var) return;
            Tek = true;
            try
            {
                foreach (PlayerController p in Esit.Yasayanlar(other))
                    if (p != __instance) p.ReuniteWithOtherPlayer(other, useDefaultVFX);
            }
            finally { Tek = false; }
        }
    }

    [HarmonyPatch(typeof(PlayerController), "WarpToPointAndBringCoopPartner")]
    internal static class BirlikteTasi
    {
        private static void Postfix(PlayerController __instance, bool useDefaultPoof, bool doFollowers)
        {
            if (!Esit.Var) return;
            foreach (PlayerController p in Esit.Yasayanlar(__instance))
                p.WarpToPoint(__instance.transform.position, useDefaultPoof, doFollowers);
        }
    }

    [HarmonyPatch(typeof(PlayerController), "TeleportToPoint")]
    internal static class BirlikteIsinlan
    {
        private static readonly List<PlayerController> _yapilan = new List<PlayerController>();
        private static int _derinlik;

        private static bool Prefix(PlayerController __instance)
        {
            if (!Esit.Var) return true;
            if (_derinlik > 0 && _yapilan.Contains(__instance)) return false;
            _yapilan.Add(__instance);
            _derinlik++;
            return true;
        }

        private static void Postfix(PlayerController __instance, Vector2 targetPoint, bool useDefaultTeleportVFX)
        {
            if (_derinlik != 1) return;
            foreach (PlayerController p in Esit.Yasayanlar(__instance))
                if (!_yapilan.Contains(p)) p.TeleportToPoint(targetPoint, useDefaultTeleportVFX);
        }

        private static void Finalizer(PlayerController __instance, bool __runOriginal)
        {
            if (!__runOriginal || _derinlik == 0) return;
            if (--_derinlik == 0) _yapilan.Clear();
        }
    }

    /// <summary>Anyone left outside a sealed room is brought in after 1 s. The original only checks players 1 and 2.</summary>
    [HarmonyPatch(typeof(PlayerController), "HandleCoopSpecificTimers")]
    internal static class KilitliOda
    {
        private static readonly float[] _sure = new float[Oyuncular.EnFazla];

        private static bool Prefix(PlayerController __instance)
        {
            int id = __instance.PlayerIDX;
            if (!Esit.Var || id < 0 || id >= _sure.Length) return true;
            PlayerController hedef = null;
            bool benKilitli = __instance.CurrentRoom != null && __instance.CurrentRoom.IsSealed;
            if (!benKilitli)
                foreach (PlayerController p in Esit.Yasayanlar(__instance))
                    if (p.CurrentRoom != null && p.CurrentRoom.IsSealed) { hedef = p; break; }
            if (hedef == null) { _sure[id] = 0f; return false; }
            _sure[id] += BraveTime.DeltaTime;
            if (_sure[id] < 1f) return false;
            _sure[id] = 0f;
            Birlesme.Tek = true;
            try
            {
                if (__instance.IsGhost) LootEngine.DoDefaultPurplePoof(__instance.CenterPosition, true);
                __instance.ReuniteWithOtherPlayer(hedef);
                if (__instance.IsGhost) LootEngine.DoDefaultPurplePoof(__instance.CenterPosition, true);
            }
            finally { Birlesme.Tek = false; }
            __instance.healthHaver.TriggerInvulnerabilityPeriod();
            return false;
        }
    }

    /// <summary>Changing floors through a pit: everyone waits while one falls, and the level loads only once.</summary>
    [HarmonyPatch(typeof(PlayerController), "Fall")]
    internal static class CukurlaGecis
    {
        private static readonly AccessTools.FieldRef<PlayerController, string> Saklanan =
            AccessTools.FieldRefAccess<PlayerController, string>("m_cachedLevelToLoadOnPitfall");

        private static void Prefix(PlayerController __instance)
        {
            if (!Esit.Var || __instance.IsFalling || string.IsNullOrEmpty(__instance.LevelToLoadOnPitfall)) return;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
            {
                if (p == __instance) continue;
                p.LevelToLoadOnPitfall = string.Empty;
                Saklanan(p) = string.Empty;
                p.CurrentInputState = PlayerInputState.NoInput;
            }
        }
    }

    [HarmonyPatch(typeof(PlayerController), "DoCoopArrow")]
    internal static class UzaktakineOk
    {
        private static bool _icinde;
        private static void Postfix(PlayerController __instance)
        {
            if (_icinde || !Esit.Var) return;
            _icinde = true;
            try { foreach (PlayerController p in Esit.Yasayanlar(__instance)) p.DoCoopArrow(); }
            finally { _icinde = false; }
        }
    }

    // ---------- Whose damage is it ----------

    [HarmonyPatch(typeof(PlayerController), "Start")]
    internal static class OyuncuAdi
    {
        private static void Postfix(PlayerController __instance)
        {
            if (Oyuncular.Ek(__instance)) __instance.ActorName = "Player ID " + __instance.PlayerIDX;
        }
    }

    [HarmonyPatch(typeof(Projectile), "Owner", MethodType.Setter)]
    internal static class MermiSahibi
    {
        private static void Postfix(Projectile __instance, GameActor value)
        {
            var p = value as PlayerController;
            if (Oyuncular.Ek(p)) __instance.OwnerName = "Player ID " + p.PlayerIDX;
        }
    }

    /// <summary>
    /// Damage is credited to player 2 as "secondaryplayer": item charge and the boss damage multiplier go to them.
    /// An extra player's damage takes the same path but counts for that player.
    /// </summary>
    [HarmonyPatch(typeof(HealthHaver), "ApplyDamageDirectional")]
    internal static class HasarSahibi
    {
        private static PlayerController _vuran;

        private static void Prefix(ref string damageSource, out PlayerController __state)
        {
            __state = _vuran;
            _vuran = null;
            if (damageSource == null || damageSource.Length != 11 || !damageSource.StartsWith("Player ID ")) return;
            int id = damageSource[10] - '0';
            if (id < 2 || id >= Oyuncular.EnFazla) return;
            _vuran = Oyuncular.Bul(id);
            damageSource = "secondaryplayer";
        }

        private static void Finalizer(PlayerController __state) { _vuran = __state; }

        private static PlayerController Kim(GameManager gm) { return _vuran ? _vuran : gm.SecondaryPlayer; }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> kod)
        {
            MethodInfo asil = AccessTools.PropertyGetter(typeof(GameManager), "SecondaryPlayer");
            int n = 0;
            foreach (CodeInstruction c in kod)
            {
                if (c.operand as MethodInfo == asil)
                {
                    n++;
                    c.opcode = OpCodes.Call;
                    c.operand = AccessTools.Method(typeof(HasarSahibi), "Kim");
                }
                yield return c;
            }
            if (n != 2) Eklenti.Gunluk.LogWarning("Damage owner: expected 2 places, found " + n + ".");
        }
    }

    /// <summary>When players 1 and 2 are dead the game protects the boss's last health; not if player 3 or 4 is alive.</summary>
    [HarmonyPatch(typeof(HealthHaver), "BossHealthSanityCheck")]
    internal static class BossOlebilsin
    {
        private static void Postfix(ref bool __result)
        {
            if (!__result && Esit.Var && Esit.Yasayanlar(null).Count > 0) __result = true;
        }
    }

    // ---------- Shared stats and synergies ----------

    [HarmonyPatch]
    internal static class ToplamDegerler
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PlayerStats), "GetTotalCurse");
            yield return AccessTools.Method(typeof(PlayerStats), "GetTotalCoolness");
        }
        private static void Postfix(MethodBase __originalMethod, ref int __result)
        {
            if (!Esit.Var) return;
            PlayerStats.StatType t = __originalMethod.Name == "GetTotalCurse" ? PlayerStats.StatType.Curse : PlayerStats.StatType.Coolness;
            foreach (PlayerController p in Esit.Ekler())
                if (Esit.Hazir(p)) __result += Mathf.FloorToInt(p.stats.GetStatValue(t));
        }
    }

    [HarmonyPatch(typeof(PlayerStats), "GetTotalEnemyProjectileSpeedMultiplier")]
    internal static class DusmanMermiHizi
    {
        private static void Postfix(ref float __result)
        {
            if (!Esit.Var) return;
            foreach (PlayerController p in Esit.Ekler())
                if (Esit.Hazir(p)) __result *= p.stats.GetStatValue(PlayerStats.StatType.EnemyProjectileSpeedMultiplier);
        }
    }

    [HarmonyPatch(typeof(PlayerStats), "RecalculateStats")]
    internal static class DegerleriYenile
    {
        private static void Postfix(PlayerController owner, bool force, bool recursive)
        {
            if (recursive || !Esit.Var) return;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
                if (p != owner && Esit.Hazir(p)) p.stats.RecalculateStats(p, force, true);
        }
    }

    /// <summary>For synergies the game counts the items of players 1 and 2 together; extra players are added next to player 2.</summary>
    [HarmonyPatch]
    internal static class SinerjiParcasi
    {
        private static bool _icinde;
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(AdvancedSynergyEntry), "PlayerHasPickup");
            yield return AccessTools.Method(typeof(AdvancedSynergyEntry), "PlayerHasSynergyCompletionItem");
        }
        private static void Postfix(AdvancedSynergyEntry __instance, MethodBase __originalMethod, object[] __args, ref bool __result)
        {
            if (__result || _icinde || !Esit.Var || __args[0] as PlayerController != GameManager.Instance.SecondaryPlayer) return;
            _icinde = true;
            try
            {
                var a = (object[])__args.Clone();
                foreach (PlayerController p in Esit.Ekler())
                {
                    a[0] = p;
                    if ((bool)__originalMethod.Invoke(__instance, a)) { __result = true; return; }
                }
            }
            finally { _icinde = false; }
        }
    }

    [HarmonyPatch(typeof(AdvancedSynergyEntry), "SynergyIsActive")]
    internal static class SinerjiAcik
    {
        private static bool _icinde;
        private static void Postfix(AdvancedSynergyEntry __instance, ref bool __result)
        {
            if (__result || _icinde || !Esit.Var) return;
            _icinde = true;
            try { foreach (PlayerController p in Esit.Ekler()) if (__instance.SynergyIsActive(p, null)) { __result = true; return; } }
            finally { _icinde = false; }
        }
    }

    /// <summary>The Cog of Battle flag is made for two; extra players share player 2's flag, and one dropping it doesn't take it from another.</summary>
    [HarmonyPatch]
    internal static class SavasCarki
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CogOfBattleItem), "Drop");
            yield return AccessTools.Method(typeof(CogOfBattleItem), "OnDestroy");
        }
        private static void Postfix(CogOfBattleItem __instance)
        {
            if (!GameManager.HasInstance || !Esit.Var) return;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
            {
                if (p.IsPrimaryPlayer) continue;
                foreach (PassiveItem i in p.passiveItems)
                    if (i is CogOfBattleItem && i != __instance) { Gun.ActiveReloadActivatedPlayerTwo = true; return; }
            }
        }
    }

    [HarmonyPatch(typeof(AmmoPickup), "Pickup")]
    internal static class YayilanMermi
    {
        private static void Postfix(AmmoPickup __instance, PlayerController player)
        {
            if (__instance.mode != AmmoPickup.AmmoPickupMode.SPREAD_AMMO || !Esit.Var) return;
            PlayerController verilen = GameManager.Instance.GetOtherPlayer(player);
            foreach (PlayerController p in Esit.Yasayanlar(player))
            {
                if (p == verilen) continue;
                foreach (Gun g in p.inventory.AllGuns)
                    if (g) g.GainAmmo(Mathf.FloorToInt(g.AdjustedMaxAmmo * __instance.SpreadAmmoOtherGunsPercent));
                if (p.CurrentGun) p.CurrentGun.ForceImmediateReload();
            }
        }
    }

    [HarmonyPatch(typeof(ShopItemController), "ModifiedPrice", MethodType.Getter)]
    internal static class DukkanFiyati
    {
        private static void Postfix(ShopItemController __instance, ref int __result)
        {
            if (!Esit.Var || __instance.CurrencyType != ShopItemController.ShopCurrencyType.COINS
                || __instance.OverridePrice.HasValue || __instance.PrecludeAllDiscounts || __instance.IsResourcefulRatKey) return;
            float c = 1f;
            foreach (PlayerController p in Esit.Ekler()) if (Esit.Hazir(p)) c *= p.stats.GetStatValue(PlayerStats.StatType.GlobalPriceMultiplier);
            if (c != 1f) __result = Mathf.RoundToInt(__result * c);
        }
    }

    // ---------- Rooms ----------

    /// <summary>The game "exits" a room every frame when it thinks nobody is left inside; not if someone else is still there.</summary>
    [HarmonyPatch]
    internal static class OdaGirisCikis
    {
        private static readonly RoomHandler[] _oda = new RoomHandler[Oyuncular.EnFazla];

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(RoomHandler), "PlayerEnter");
            yield return AccessTools.Method(typeof(RoomHandler), "PlayerExit");
        }

        private static bool Prefix(RoomHandler __instance, MethodBase __originalMethod, PlayerController __0)
        {
            int id = __0 ? __0.PlayerIDX : -1;
            if (id < 0 || id >= _oda.Length) return true;
            if (__originalMethod.Name == "PlayerEnter") { _oda[id] = __instance; return true; }
            if (_oda[id] == __instance) { _oda[id] = null; return true; }
            if (!Esit.Var || __0.CurrentRoom == __instance) return true;
            foreach (PlayerController p in Esit.Yasayanlar(__0)) if (p.CurrentRoom == __instance) return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(RoomHandler), "SetRoomActive")]
    internal static class OdaAcikKalsin
    {
        private static bool Prefix(RoomHandler __instance, bool active, ref bool __result)
        {
            if (active || !Esit.Var) return true;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
                if (p.CurrentRoom == __instance) { __result = false; return false; }
            return true;
        }
    }

    [HarmonyPatch(typeof(Minimap), "DeflagPreviousRoom")]
    internal static class HaritaOdasi
    {
        private static bool Prefix(RoomHandler previousRoom)
        {
            if (!Esit.Var) return true;
            foreach (PlayerController p in Esit.Yasayanlar(null)) if (p.CurrentRoom == previousRoom) return false;
            return true;
        }
    }

    /// <summary>Nobody can start a conversation while someone else is in one (the game only checks the "other" player).</summary>
    [HarmonyPatch(typeof(RoomHandler), "GetNearestInteractable")]
    internal static class TekKonusma
    {
        private static void Postfix(PlayerController player, ref IPlayerInteractable __result)
        {
            if (!(__result is TalkDoer || __result is TalkDoerLite) || !Esit.Var) return;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
                if (p != player && p.IsTalking) { __result = null; return; }
        }
    }

    [HarmonyPatch(typeof(TeleporterController), "Update")]
    internal static class IsinlayiciAcilsin
    {
        private static readonly AccessTools.FieldRef<TeleporterController, bool> Acik =
            AccessTools.FieldRefAccess<TeleporterController, bool>("m_activated");
        private static readonly AccessTools.FieldRef<TeleporterController, RoomHandler> Oda =
            AccessTools.FieldRefAccess<TeleporterController, RoomHandler>("m_room");
        private static readonly MethodInfo Ac = AccessTools.Method(typeof(TeleporterController), "Activate");

        private static void Postfix(TeleporterController __instance)
        {
            if (Acik(__instance) || !Esit.Var) return;
            RoomHandler oda = Oda(__instance);
            if (oda == null || oda.HasActiveEnemies(RoomHandler.ActiveEnemyType.RoomClear)) return;
            foreach (PlayerController p in Esit.Ekler())
                if (p.CurrentRoom == oda) { Ac.Invoke(__instance, null); return; }
        }
    }

    [HarmonyPatch(typeof(FoyerGungeonDoor), "OnTriggered")]
    internal static class ZindanKapisi
    {
        private static readonly AccessTools.FieldRef<FoyerGungeonDoor, bool> Tetik =
            AccessTools.FieldRefAccess<FoyerGungeonDoor, bool>("m_triggered");
        private static readonly MethodInfo Animasyon = AccessTools.Method(typeof(FoyerGungeonDoor), "HandleCoopAnimation");

        private static void Postfix(FoyerGungeonDoor __instance, SpeculativeRigidbody __0)
        {
            var p = __0 ? __0.GetComponent<PlayerController>() : null;
            if (!Oyuncular.Ek(p) || !Tetik(__instance) || p.CurrentInputState == PlayerInputState.NoInput) return;
            __instance.StartCoroutine((IEnumerator)Animasyon.Invoke(__instance, new object[] { p }));
        }
    }

    // ---------- Boss intro ----------

    [HarmonyPatch]
    internal static class BossGirisi
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GenericIntroDoer), "TeleportCoopPlayers");
            yield return AccessTools.Method(typeof(GatlingGullIntroDoer), "TeleportCoopPlayers");
        }

        private static void Postfix()
        {
            if (!Esit.Var) return;
            GameManager gm = GameManager.Instance;
            foreach (PlayerController p in Esit.Ekler())
            {
                PlayerController es = p.PlayerIDX == 2 ? gm.PrimaryPlayer : gm.SecondaryPlayer;
                if (!Oyuncular.Yasiyor(es)) es = Oyuncular.YasayanBaska(p);
                if (!Oyuncular.Yasiyor(p) || es == null || Vector2.Distance(p.CenterPosition, es.CenterPosition) <= 3f) continue;
                p.WarpToPoint(es.transform.position, true);
            }
        }
    }

    // ---------- Menus and input ----------

    /// <summary>Let players 3 and 4 use the pause menu and skip the boss intro.</summary>
    [HarmonyPatch(typeof(BraveInput), "SecondaryPlayerInstance", MethodType.Getter)]
    internal static class IkinciGirdi
    {
        internal static int Vekil = -1;
        private static bool Prefix(ref BraveInput __result)
        {
            if (Vekil < 0) return true;
            __result = BraveInput.GetInstanceForPlayer(Vekil);
            return false;
        }
    }

    [HarmonyPatch(typeof(InControlInputAdapter), "ProcessSecondaryPlayerInput")]
    internal static class MenuGirdisi
    {
        private static readonly MethodInfo Asil = AccessTools.Method(typeof(InControlInputAdapter), "ProcessSecondaryPlayerInput");

        private static void Postfix(InControlInputAdapter __instance, ref bool didProcessInput)
        {
            if (IkinciGirdi.Vekil >= 0 || !Esit.Var) return;
            try
            {
                for (int id = 2; id < Oyuncular.EnFazla; id++)
                {
                    if (Oyuncular.Bul(id) == null || !BraveInput.HasInstanceForPlayer(id)) continue;
                    IkinciGirdi.Vekil = id;
                    var a = new object[] { didProcessInput };
                    Asil.Invoke(__instance, a);
                    didProcessInput = (bool)a[0];
                }
            }
            finally { IkinciGirdi.Vekil = -1; }
        }
    }

    [HarmonyPatch(typeof(BraveInput), "MenuInteractPressed", MethodType.Getter)]
    internal static class GecTusu
    {
        private static void Postfix(BraveInput __instance, ref bool __result)
        {
            if (__result || !GameManager.IsBossIntro || Cihazlar.OyuncuNo(__instance) != 1 || !Esit.Var) return;
            foreach (PlayerController p in Esit.Ekler())
                if (BraveInput.GetInstanceForPlayer(p.PlayerIDX).MenuInteractPressed) { __result = true; return; }
        }
    }

    // ---------- Map ----------

    /// <summary>The game closes the map unless player 1 or 2 holds it; keep it open for players 3 and 4 too.</summary>
    [HarmonyPatch(typeof(MinimapUIController), "Update")]
    internal static class HaritaTusu
    {
        private static bool Basili(OneAxisInputControl c)
        {
            if (c.IsPressed) return true;
            if (!Esit.Var) return false;
            foreach (PlayerController p in Esit.Ekler())
            {
                GungeonActions e = BraveInput.GetInstanceForPlayer(p.PlayerIDX).ActiveActions;
                if (e != null && e.MapAction.IsPressed) return true;
            }
            return false;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> kod)
        {
            // The first four checks ask whether to close the map; the fifth is each player's own key and is left alone.
            int n = 0;
            foreach (CodeInstruction c in kod)
            {
                var m = c.operand as MethodInfo;
                if (m != null && m.Name == "get_IsPressed" && ++n <= 4)
                {
                    c.opcode = OpCodes.Call;
                    c.operand = AccessTools.Method(typeof(HaritaTusu), "Basili");
                }
                yield return c;
            }
            if (n != 5) Eklenti.Gunluk.LogWarning("Map key: expected 5 places, found " + n + ".");
        }
    }

    /// <summary>The right item row on the map belongs to players 2, 3 and 4; the owner drops the item.</summary>
    [HarmonyPatch(typeof(MinimapUIController), "DropSelectedItem")]
    internal static class PasifEsyaBirak
    {
        private static readonly AccessTools.FieldRef<MinimapUIController, int> Secili =
            AccessTools.FieldRefAccess<MinimapUIController, int>("m_selectedDockItemIndex");
        private static readonly AccessTools.FieldRef<MinimapUIController, int> Taraf =
            AccessTools.FieldRefAccess<MinimapUIController, int>("m_targetDockIndex");
        private static readonly AccessTools.FieldRef<MinimapUIController, List<Tuple<tk2dSprite, PassiveItem>>> Sag =
            AccessTools.FieldRefAccess<MinimapUIController, List<Tuple<tk2dSprite, PassiveItem>>>("secondaryDockItems");
        private static readonly MethodInfo Temizle = AccessTools.Method(typeof(MinimapUIController), "ClearSynergyHighlights");

        private static bool Prefix(MinimapUIController __instance)
        {
            int i = Secili(__instance);
            if (!Esit.Var || Taraf(__instance) != 1 || i < 0 || i >= Sag(__instance).Count) return true;
            PassiveItem e = Sag(__instance)[i].Second;
            if (!e || !Oyuncular.Ek(e.Owner)) return true;
            Temizle.Invoke(__instance, null);
            if (e.CanActuallyBeDropped(e.Owner))
            {
                e.Owner.DropPassiveItem(e);
                Secili(__instance) = -1;
            }
            return false;
        }
    }

    // ---------- Crosshair and camera ----------

    [HarmonyPatch(typeof(GameCursorController), "DrawCursor")]
    internal static class Nisangah
    {

        private static void Postfix(GameCursorController __instance)
        {
            if (!Esit.Var || GameManager.Instance.IsPaused || GameManager.IsBossIntro || GameManager.Instance.IsLoadingLevel
                || GameCursorController.CursorOverride.Value || !GameManager.Options.PlayerTwoControllerCursor) return;
            int no = GameManager.Options.CurrentCursorIndex;
            Texture2D resim = no >= 0 && no < __instance.cursors.Length ? __instance.cursors[no] : __instance.normalCursor;
            foreach (PlayerController p in Esit.Ekler())
            {
                GungeonActions e = BraveInput.GetInstanceForPlayer(p.PlayerIDX).ActiveActions;
                if (e == null || e.Aim.Vector == Vector2.zero || !(p.CurrentInputState == PlayerInputState.AllInput || p.IsInMinecart)) continue;
                Vector2 v = BraveCameraUtility.ConvertGameViewportToScreenViewport(
                    Camera.main.WorldToViewportPoint(p.CenterPosition + e.Aim.Vector.normalized * 5f));
                Vector2 b = new Vector2(resim.width, resim.height) * (Pixelator.Instance != null ? (int)Pixelator.Instance.ScaleTileScale : 3);
                Color r = Oyuncular.Renkler[p.PlayerIDX] * 0.5f;
                r.a = 0.5f;
                Graphics.DrawTexture(new Rect(v.x * Screen.width + 0.5f - b.x / 2f, (1f - v.y) * Screen.height + 0.5f - b.y / 2f, b.x, b.y),
                    resim, new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, r);
            }
        }
    }

    /// <summary>A teleporting roll tells the camera "player 2 is here"; an extra player's position is their own.</summary>
    [HarmonyPatch(typeof(CameraController), "GetPlayerPosition")]
    internal static class KameraYeri
    {
        private static void Postfix(CameraController __instance, PlayerController targetPlayer, ref Vector2 __result)
        {
            if (Oyuncular.Ek(targetPlayer) && __instance.UseOverridePlayerTwoPosition) __result = targetPlayer.CenterPosition;
        }
    }
}
