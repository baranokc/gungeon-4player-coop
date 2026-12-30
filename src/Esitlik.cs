using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Dungeonator;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace DortluYerel
{
    /// <summary>2. oyuncunun yapabildigini 3. ve 4. oyuncuya da actiran ortak yardimcilar.</summary>
    internal static class Esit
    {
        /// <summary>Oyunda en az bir ek oyuncu var mi? Yoksa hicbir yama davranisi degistirmez.</summary>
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

        /// <summary>Degerleri hesaplanmis mi? Dogdugu karede henuz degildir.</summary>
        internal static bool Hazir(PlayerController p) { return p && p.stats != null && Degerler(p.stats) != null; }

        internal static IEnumerable<PlayerController> Ekler()
        {
            foreach (PlayerController p in GameManager.Instance.AllPlayers) if (Oyuncular.Ek(p)) yield return p;
        }

        // ---------- Ekran disinda kalan geri gelsin ----------

        private static readonly float[] _disarida = new float[Oyuncular.EnFazla];

        /// <summary>Ortak isinlanmalarin bir kismi yalniz iki kisiyi tasir; ekran disinda kalan 1,5 sn sonra yanina gelir.</summary>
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
                    Eklenti.Gunluk.LogInfo("O" + (id + 1) + " ekran disindaydi, O" + (b.PlayerIDX + 1) + " yanina alindi.");
                    Birlesme.Tek = true;
                    try { p.ReuniteWithOtherPlayer(b, true); }
                    finally { Birlesme.Tek = false; }
                    break;
                }
            }
        }
    }

    // ---------- "Diger oyuncu" ----------

    /// <summary>
    /// Oyun tek bir "diger" bilir. Uc ve fazla kiside: o kisi olmusse yasayan birine bakilir;
    /// dirilten islerde ise olmus birine. "Kosu bitti mi" karari da boylece herkes olunce verilir.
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
            // Herkes oldu: bekleyen klon ya da Dark Souls dirilisi kimdeyse o.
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

    // ---------- Dirilme ----------

    /// <summary>Oyun "geriye tek kisi kaldi mi" diye bakip sandigi dirilten sandik yapar; ucte ve dortte bir olu yeter.</summary>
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

        /// <summary>Oyun oluyu yalniz ilk ikisi icinde arar; yasayan birine geldiyse asil oluye cevrilir.</summary>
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
                    Eklenti.Gunluk.LogInfo("O" + (o.PlayerIDX + 1) + " dirildi (" + __originalMethod.Name + ").");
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

    /// <summary>1. ve 2. oyuncu yasiyor diye dirilten sandik eski haline donmesin.</summary>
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

    // ---------- Birlikte isinlanma ----------

    [HarmonyPatch(typeof(PlayerController), "ReuniteWithOtherPlayer")]
    internal static class Birlesme
    {
        /// <summary>Yalniz cagrilan oyuncu tasinsin.</summary>
        internal static bool Tek;

        private static void Postfix(PlayerController __instance, PlayerController other, bool useDefaultVFX)
        {
            // Hayalet kendi basina ekrana doner; o tek kisilik bir is.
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

    /// <summary>Kilitli odanin disinda kalan 1 sn sonra iceri alinir. Asli yalniz 1. ve 2. oyuncuya bakar.</summary>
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

    /// <summary>Cukurla kat gecisi: biri duserken herkes beklesin, bolum yalniz bir kez yuklensin.</summary>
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

    // ---------- Hasar kimin ----------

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
    /// Hasar "secondaryplayer" diye 2. oyuncuya yazilir: esya dolumu ve boss hasari carpani ona gider.
    /// Ek oyuncunun hasari ayni yoldan ama kendi adina islenir.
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
            if (n != 2) Eklenti.Gunluk.LogWarning("Hasar sahibi: 2 yer bekleniyordu, " + n + " bulundu.");
        }
    }

    /// <summary>1. ve 2. oyuncu olmusken oyun boss'un son canini korur; 3. ya da 4. yasiyorsa korumasin.</summary>
    [HarmonyPatch(typeof(HealthHaver), "BossHealthSanityCheck")]
    internal static class BossOlebilsin
    {
        private static void Postfix(ref bool __result)
        {
            if (!__result && Esit.Var && Esit.Yasayanlar(null).Count > 0) __result = true;
        }
    }

    // ---------- Ortak degerler ve sinerji ----------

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

    /// <summary>Oyun sinerjide 1. ve 2. oyuncunun esyalarini birlikte sayar; ekler 2.'nin yanina katilir.</summary>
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

    /// <summary>Cog of Battle bayragi iki kisilik; ek oyuncular 2.'nin bayragini paylasir, biri birakinca otekinden gitmesin.</summary>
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

    // ---------- Oda ----------

    /// <summary>Oyun, icinde kimse kalmadi sandigi odadan her kare "cikis" yapar; baskasi icerideyse yapmasin.</summary>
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

    /// <summary>Biri konusurken baskasi ayni anda konusma acamaz (oyunda yalniz "diger" oyuncuya bakilir).</summary>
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

    // ---------- Boss girisi ----------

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

    // ---------- Menu ve girdi ----------

    /// <summary>Duraklatma menusunu ve boss girisini gecmeyi 3. ve 4. oyuncu da yapabilsin.</summary>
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

    // ---------- Harita ----------

    /// <summary>Haritayi 1. ya da 2. oyuncu tutmuyorsa oyun kapatir; 3. ve 4. tutunca da acik kalsin.</summary>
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
            // Ilk dort soru "harita kapansin mi"; besincisi her oyuncunun kendi tusu, ona dokunulmaz.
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
            if (n != 5) Eklenti.Gunluk.LogWarning("Harita tusu: 5 yer bekleniyordu, " + n + " bulundu.");
        }
    }

    /// <summary>Haritanin sag esya sirasi 2., 3. ve 4. oyuncunundur; esyayi sahibi birakir.</summary>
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

    // ---------- Nisangah ve kamera ----------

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

    /// <summary>Isinlanan takla kameraya "2. oyuncu burada" der; ek oyuncunun yeri kendi yeridir.</summary>
    [HarmonyPatch(typeof(CameraController), "GetPlayerPosition")]
    internal static class KameraYeri
    {
        private static void Postfix(CameraController __instance, PlayerController targetPlayer, ref Vector2 __result)
        {
            if (Oyuncular.Ek(targetPlayer) && __instance.UseOverridePlayerTwoPosition) __result = targetPlayer.CenterPosition;
        }
    }
}
