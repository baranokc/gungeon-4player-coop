using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>
    /// Enemy strength. With 2 players the game multiplies health by 1.4 (+0.4 per player) and raises the boss's damage
    /// cap per second by (multiplier + 2) / 2. The same rule extends to 3 and 4 players; 1 and 2 players are untouched.
    /// </summary>
    internal static class Zorluk
    {
        private static ConfigEntry<float> _can3, _can4, _hiz3, _hiz4;

        internal static void Ayarla(ConfigFile c)
        {
            var can = new AcceptableValueRange<float>(0.1f, 20f);
            var hiz = new AcceptableValueRange<float>(0.1f, 3f);
            _can3 = c.Bind("Difficulty", "EnemyHealth3Players", 1.8f, new ConfigDescription("Enemy and boss health multiplier with 3 players (solo = 1, the game's own 2-player value = 1.4).", can));
            _can4 = c.Bind("Difficulty", "EnemyHealth4Players", 2.2f, new ConfigDescription("Enemy and boss health multiplier with 4 players.", can));
            _hiz3 = c.Bind("Difficulty", "EnemyBulletSpeed3Players", 0.95f, new ConfigDescription("Enemy bullet speed with 3 players (solo = 1, the game's own 2-player value = 0.95).", hiz));
            _hiz4 = c.Bind("Difficulty", "EnemyBulletSpeed4Players", 0.95f, new ConfigDescription("Enemy bullet speed with 4 players.", hiz));
        }

        /// <summary>Number of players in the game. Players 3 and 4 may not have spawned while a floor is built, so it checks who is registered.</summary>
        internal static int Kisi { get { return Oyuncular.CoopTuru ? 2 + Oyuncular.EkSayisi : 1; } }

        internal static float Can(int kisi) { return kisi >= 4 ? _can4.Value : kisi == 3 ? _can3.Value : kisi == 2 ? GameManager.Instance.COOP_ENEMY_HEALTH_MULTIPLIER : 1f; }
        internal static float Hiz(int kisi) { return kisi >= 4 ? _hiz4.Value : _hiz3.Value; }
        internal static float BossSinir(int kisi) { return (Can(kisi) + 2f) / 2f; }

        /// <summary>If someone joins or leaves mid-floor, the enemies already there adjust to the new number.</summary>
        internal static void SayiDegisti(int once)
        {
            int simdi = Kisi;
            if (once == simdi || once < 2 || simdi < 2) return;
            float oran = Can(simdi) / Can(once), sinir = BossSinir(simdi) / BossSinir(once);
            foreach (AIActor a in StaticReferenceManager.AllEnemies)
            {
                if (!a || !a.healthHaver || a.healthHaver.healthIsNumberOfHits || a.healthHaver.IsDead) continue;
                a.healthHaver.SetHealthMaximum(a.healthHaver.GetMaxHealth() * oran, null, true);
                float s = (float)BossSiniri.Alan.GetValue(a.healthHaver);
                if (s > 0f) BossSiniri.Alan.SetValue(a.healthHaver, s * sinir);
            }
            Projectile.UpdateEnemyBulletSpeedMultiplier();
            Eklenti.Gunluk.LogInfo("Enemy strength changed from " + once + " to " + simdi + " players: health x" + Can(simdi));
        }
    }

    [HarmonyPatch(typeof(AIActor), "BaseLevelHealthModifier", MethodType.Getter)]
    internal static class DusmanCani
    {
        private static void Postfix(ref float __result)
        {
            int n = Zorluk.Kisi;
            if (n >= 3) __result *= Zorluk.Can(n) / Zorluk.Can(2);
        }
    }

    [HarmonyPatch(typeof(HealthHaver), "Start")]
    internal static class BossSiniri
    {
        internal static readonly System.Reflection.FieldInfo Alan = AccessTools.Field(typeof(HealthHaver), "m_bossDpsCap");

        private static void Postfix(HealthHaver __instance, ref float ___m_bossDpsCap)
        {
            int n = Zorluk.Kisi;
            if (n >= 3 && ___m_bossDpsCap > 0f && __instance.IsBoss && !__instance.IsSubboss)
                ___m_bossDpsCap *= Zorluk.BossSinir(n) / Zorluk.BossSinir(2);
        }
    }

    [HarmonyPatch(typeof(Projectile), "UpdateEnemyBulletSpeedMultiplier")]
    internal static class DusmanMermisi
    {
        private static void Postfix(ref float ___s_enemyBulletSpeedModfier)
        {
            int n = Zorluk.Kisi;
            if (n >= 3 && GameManager.Instance.Dungeon != null)
                ___s_enemyBulletSpeedModfier *= Zorluk.Hiz(n) / GameManager.Instance.COOP_ENEMY_PROJECTILE_SPEED_MULTIPLIER;
        }
    }
}
