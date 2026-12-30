using System;
using System.Collections.Generic;
using System.Reflection;
using Dungeonator;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace GungeonFourPlayer
{
    // ---------- Player list ----------

    /// <summary>The game only sorts 2 players; its setters write to m_players[0] and [1], so the order must be PlayerIDX.</summary>
    [HarmonyPatch(typeof(GameManager), "AllPlayers", MethodType.Getter)]
    internal static class SiraliOyuncular
    {
        private static int Anahtar(PlayerController p) { return p && p.PlayerIDX >= 0 ? p.PlayerIDX : 99; }

        private static void Postfix(PlayerController[] __result)
        {
            if (__result == null || __result.Length < 3) return;
            for (int i = 1; i < __result.Length; i++)
            {
                PlayerController p = __result[i];
                int a = Anahtar(p), j = i - 1;
                if (Anahtar(__result[j]) <= a) continue;
                while (j >= 0 && Anahtar(__result[j]) > a) { __result[j + 1] = __result[j]; j--; }
                __result[j + 1] = p;
            }
        }
    }

    /// <summary>The original picks the first Cultist who isn't player 1; don't let it take player 3 for player 2.</summary>
    [HarmonyPatch(typeof(GameManager), "SecondaryPlayer", MethodType.Getter)]
    internal static class IkinciOyuncu
    {
        private static bool Prefix(GameManager __instance, ref PlayerController ___m_secondaryPlayer, ref PlayerController __result)
        {
            if (__instance.CurrentGameType == GameManager.GameType.SINGLE_PLAYER) return true;
            if (OyunSonu.Ham == 0 && (OyunSonu.Nisan >= 2 || OyunSonu.Kahraman > 0))
            {
                // If the hero changed, the "second" is now player 1.
                PlayerController v = Oyuncular.Bul(OyunSonu.Nisan >= 2 ? OyunSonu.Nisan : 0);
                if (v) { __result = v; return false; }
            }
            if (!___m_secondaryPlayer)
            {
                PlayerController[] hepsi = __instance.AllPlayers;
                PlayerController aday = null;
                for (int i = 0; i < hepsi.Length; i++)
                {
                    if (hepsi[i].PlayerIDX == 1) { aday = hepsi[i]; break; }
                    if (aday == null && hepsi[i].PlayerIDX < 0 && hepsi[i].characterIdentity == PlayableCharacters.CoopCultist)
                        aday = hepsi[i];
                }
                ___m_secondaryPlayer = aday;
            }
            __result = ___m_secondaryPlayer;
            return false;
        }
    }

    [HarmonyPatch(typeof(GameManager), "GetRandomActivePlayer")]
    internal static class RastgeleOyuncu
    {
        private static bool Prefix(GameManager __instance, ref PlayerController __result)
        {
            if (!Oyuncular.CoopAcik || __instance.AllPlayers.Length < 3) return true;
            var canli = new List<PlayerController>();
            foreach (PlayerController p in __instance.AllPlayers) if (Oyuncular.Yasiyor(p)) canli.Add(p);
            if (canli.Count == 0) return true;
            __result = canli[UnityEngine.Random.Range(0, canli.Count)];
            return false;
        }
    }

    [HarmonyPatch(typeof(GameManager), "BestActivePlayer", MethodType.Getter)]
    internal static class EnUygunOyuncu
    {
        private static void Postfix(GameManager __instance, ref PlayerController __result)
        {
            if (!__result || __instance.AllPlayers.Length < 3 || Oyuncular.Yasiyor(__result)) return;
            PlayerController b = Oyuncular.YasayanBaska(__result);
            if (b) __result = b;
        }
    }

    [HarmonyPatch(typeof(Dungeon), "GeneratePlayerIfNecessary")]
    internal static class ZindanUretimi
    {
        private static void Postfix(Dungeon __instance)
        {
            try { Oyuncular.ZindanOyunculariUretti(); OyunSonu.Uretildi(__instance); }
            catch (Exception e) { Eklenti.Gunluk.LogError(e); }
        }
    }

    /// <summary>When a room is cleared the game only charges the items of the first two players.</summary>
    [HarmonyPatch(typeof(PlayerController), "OnRoomCleared")]
    internal static class OdaTemizlendi
    {
        private static void Postfix(PlayerController __instance)
        {
            if (!__instance.IsPrimaryPlayer) return;
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
                if (Oyuncular.Ek(p)) p.OnRoomCleared();
        }
    }

    // ---------- Input ----------

    [HarmonyPatch(typeof(InputManager), "GetActiveDeviceForPlayer")]
    internal static class OyuncununCihazi
    {
        private static bool Prefix(int playerID, ref InputDevice __result)
        {
            if (!Oyuncular.CoopAcik) return true;
            __result = Cihazlar.Sahip(playerID);
            return false;
        }
    }

    [HarmonyPatch(typeof(BraveInput), "AssignActionsDevice")]
    internal static class CihazAtama
    {
        private static void Postfix(BraveInput __instance)
        {
            if (!Oyuncular.CoopAcik) return;
            GungeonActions e = Cihazlar.Eylemler(__instance);
            if (e == null) return;
            int id = Cihazlar.OyuncuNo(__instance);
            e.Device = Cihazlar.Sahip(id);
            // With a null Device InControl falls back to the last used controller; a player without one must stay silent.
            // In test mode, if the keyboard drives another player, its real owner must stay silent too.
            bool sus = id == Cihazlar.KlavyeKimde ? Sanal.Yonetilen >= 0 : e.Device == null;
            if (e.ForceDisable != sus) e.ForceDisable = sus;
        }
    }

    [HarmonyPatch(typeof(BraveInput), "CheckForActionInitialization")]
    internal static class EylemKurulumu
    {
        private static void Prefix(BraveInput __instance, out bool __state)
        {
            __state = Cihazlar.Eylemler(__instance) == null;
        }
        private static void Postfix(BraveInput __instance, bool __state)
        {
            if (__state && Oyuncular.CoopAcik) Cihazlar.BaglamalariSinirla(__instance);
        }
    }

    [HarmonyPatch(typeof(BraveInput), "ReassignAllControllers")]
    internal static class TopluAtama
    {
        private static void Postfix()
        {
            if (Oyuncular.CoopAcik) Cihazlar.EylemleriYenile();
        }
    }

    /// <summary>The game loops over m_instances[0..Count-1]; if the 3rd instance is created before the 2nd, that throws a key error.</summary>
    [HarmonyPatch(typeof(BraveInput), "GetInstanceForPlayer")]
    internal static class BoslukBirakma
    {
        private static void Prefix(int id)
        {
            if (id >= 2 && BraveInput.HasInstanceForPlayer(0) && !BraveInput.HasInstanceForPlayer(id - 1))
                BraveInput.GetInstanceForPlayer(id - 1);
        }
    }

    /// <summary>The game saves everyone but player 1 as "player 2 bindings"; let player 2 have the last word.</summary>
    [HarmonyPatch(typeof(BraveInput), "SaveBindingInfoToOptions")]
    internal static class TusKaydi
    {
        private static void Postfix()
        {
            if (!Oyuncular.CoopAcik || !BraveInput.HasInstanceForPlayer(2) || !BraveInput.HasInstanceForPlayer(1)) return;
            GungeonActions e = BraveInput.GetInstanceForPlayer(1).ActiveActions;
            if (e != null) GameManager.Options.playerTwoBindingDataV2 = e.Save();
        }
    }

    // ---------- HUD: keep players 3 and 4 from writing to player 2's display ----------

    [HarmonyPatch]
    internal static class HudKoruma
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type t = typeof(GameUIRoot);
            foreach (string ad in new[]
            {
                "UpdatePlayerBlankUI", "UpdatePlayerHealthUI", "SetAmmoCountColor", "UpdateGunData", "UpdateItemData",
                "InformNeedsReload", "StartPlayerReloadBar", "DisableCoopPlayerUI", "ReenableCoopPlayerUI"
            })
            {
                MethodInfo m = AccessTools.Method(t, ad);
                if (m != null) yield return m;
                else Eklenti.Gunluk.LogWarning("HUD method missing: " + ad);
            }
        }

        private static bool Prefix(MethodBase __originalMethod, object[] __args)
        {
            for (int i = 0; i < __args.Length; i++)
            {
                var p = __args[i] as PlayerController;
                if (p == null) continue;
                if (!Oyuncular.Ek(p)) return true;
                Hud.Yonlendir(__originalMethod.Name, __args, p);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GameUIRoot), "Start")]
    internal static class HudKurulumu
    {
        private static void Prefix(GameUIRoot __instance) { Hud.Kur(__instance); }
    }

    [HarmonyPatch(typeof(GameUIRoot), "UpdateScale")]
    internal static class HudOlcegi
    {
        private static void Postfix(GameUIRoot __instance) { Hud.OlcekDegisti(__instance); }
    }

    [HarmonyPatch(typeof(GameUIRoot), "GetReloadBarForPlayer")]
    internal static class DoldurmaCubugu
    {
        private static void Postfix(PlayerController p, ref GameUIReloadBarController __result)
        {
            GameUIReloadBarController c = Hud.Cubuk(p);
            if (c) __result = c;
        }
    }

    [HarmonyPatch(typeof(GameUIRoot), "AttemptActiveReload")]
    internal static class AktifDoldurma
    {
        private static bool Prefix(PlayerController targetPlayer, ref bool __result)
        {
            if (!Oyuncular.Ek(targetPlayer)) return true;
            GameUIReloadBarController c = Hud.Cubuk(targetPlayer);
            __result = c && c.AttemptActiveReload();
            return false;
        }
    }

    /// <summary>Without a copied bar, an extra player must not write to player 2's bar.</summary>
    [HarmonyPatch(typeof(GameUIReloadBarController), "UpdateStatusBars")]
    internal static class DurumCubuklari
    {
        private static bool Prefix(GameUIReloadBarController __instance, PlayerController player)
        {
            return !Oyuncular.Ek(player) || __instance == Hud.Cubuk(player);
        }
    }

    /// <summary>Gun menu: an extra player opens it in their own panel.</summary>
    [HarmonyPatch(typeof(GameUIRoot), "TriggerMetalGearGunSelect")]
    internal static class SilahMenusu
    {
        private static bool Prefix(PlayerController sourcePlayer)
        {
            if (!Oyuncular.Ek(sourcePlayer))
            {
                if (sourcePlayer.inventory.AllGuns.Count > 1) Hud.MenudeKim = sourcePlayer.PlayerIDX;
                return true;
            }
            Hud.SilahMenusuAc(sourcePlayer);
            return false;
        }
    }

    [HarmonyPatch(typeof(GameUIRoot), "HandlePauseInventoryFolding")]
    internal static class SilahMenusuKutulari
    {
        private static void Postfix(PlayerController targetPlayer, ref System.Collections.IEnumerator __result)
        {
            if (Oyuncular.Ek(targetPlayer)) __result = Hud.Sar(__result, targetPlayer);
        }
    }

    [HarmonyPatch(typeof(GameUIRoot), "UpdateReloadLabelsOnCameraFinishedFrame")]
    internal static class UyariYeri
    {
        private static void Postfix() { Hud.UyariYeri(); }
    }

    [HarmonyPatch(typeof(GameUIRoot), "ForceClearReload")]
    internal static class DoldurmaTemizligi
    {
        private static void Postfix(int targetPlayerIndex) { Hud.DoldurmayiTemizle(targetPlayerIndex); }
    }

    /// <summary>These calls only say whether it is player 1; the actual caller comes from CagiranOyuncu.</summary>
    [HarmonyPatch]
    internal static class AdYazilari
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string ad in new[] { "TemporarilyShowGunName", "TemporarilyShowItemName", "ClearGunName", "ClearItemName" })
                yield return AccessTools.Method(typeof(GameUIRoot), ad);
        }
        private static bool Prefix(MethodBase __originalMethod) { return !Hud.AdIste(__originalMethod.Name); }
    }

    [HarmonyPatch(typeof(PlayerController), "ChangeItem")]
    internal static class CagiranOyuncu
    {
        private static void Prefix(PlayerController __instance, out PlayerController __state)
        {
            __state = Hud.Cagiran;
            Hud.Cagiran = Oyuncular.Ek(__instance) ? __instance : null;
        }
        private static void Finalizer(PlayerController __state) { Hud.Cagiran = __state; }
    }

    /// <summary>Separate map markers for players 3 and 4.</summary>
    [HarmonyPatch(typeof(Minimap), "UpdatePlayerPositionExact")]
    internal static class HaritaIsareti
    {
        private static bool Prefix(Minimap __instance, Vector3 worldPosition, PlayerController player, bool isDying,
            List<Tuple<Transform, Renderer>> ___m_playerMarkers)
        {
            if (!Oyuncular.Ek(player)) return true;
            int no = player.PlayerIDX;
            // Player 1's call sets up the markers first.
            if (__instance.TemporarilyPreventMinimap || ___m_playerMarkers == null || ___m_playerMarkers.Count < 2) return false;
            while (___m_playerMarkers.Count <= no)
            {
                GameObject go = UnityEngine.Object.Instantiate(player.minimapIconPrefab, __instance.transform.position, Quaternion.identity);
                go.transform.parent = __instance.transform;
                Renderer r = go.GetComponent<tk2dBaseSprite>().renderer;
                r.sortingLayerName = "Foreground";
                ___m_playerMarkers.Add(new Tuple<Transform, Renderer>(go.transform, r));
            }
            Tuple<Transform, Renderer> isaret = ___m_playerMarkers[no];
            bool gizli = isDying || player.healthHaver.IsDead || (player.CurrentRoom != null && player.CurrentRoom.PreventMinimapUpdates);
            isaret.Second.enabled = !gizli;
            if (!gizli)
                isaret.First.position = (__instance.transform.position
                    + new Vector3(worldPosition.x * 0.125f, worldPosition.y * 0.125f, -1f)).Quantize(0.0625f);
            return false;
        }
    }

    [HarmonyPatch]
    internal static class HaritaYeri
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MinimapFullscreenEffect), "OnRenderImage");
            yield return AccessTools.Method(typeof(MinimapRenderer), "CheckSize");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> kod)
        {
            int n = 0;
            foreach (CodeInstruction c in kod)
            {
                if (c.opcode == System.Reflection.Emit.OpCodes.Ldc_R4 && Mathf.Abs((float)c.operand - 0.0875f) < 1e-5f)
                {
                    n++;
                    c.opcode = System.Reflection.Emit.OpCodes.Call;
                    c.operand = AccessTools.Method(typeof(Hud), "HaritaKayma");
                }
                yield return c;
            }
            if (n != 1) Eklenti.Gunluk.LogError("Map position: expected 1 place, found " + n + ".");
        }
    }

    /// <summary>The game's options menu fails on a third controller and interrupts attaching it.</summary>
    [HarmonyPatch]
    internal static class AyarMenusuCihaz
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BraveOptionsMenuItem), "InputManager_OnDeviceAttached");
            yield return AccessTools.Method(typeof(BraveOptionsMenuItem), "InputManager_OnDeviceDetached");
        }
        private static Exception Finalizer() { return null; }
    }
}
