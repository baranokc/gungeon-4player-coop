using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace DortluYerel
{
    /// <summary>
    /// Dusman gucu. Oyun 2 kiside cani 1.4 ile carpar (kisi basi +0.4), boss'un saniyede yiyebilecegi hasari da
    /// (carpan + 2) / 2 ile buyutur. Ayni kural 3 ve 4 kisiye uzatilir; 1 ve 2 kiside hicbir seye dokunulmaz.
    /// </summary>
    internal static class Zorluk
    {
        private static ConfigEntry<float> _can3, _can4, _hiz3, _hiz4;

        internal static void Ayarla(ConfigFile c)
        {
            var can = new AcceptableValueRange<float>(0.1f, 20f);
            var hiz = new AcceptableValueRange<float>(0.1f, 3f);
            _can3 = c.Bind("Zorluk", "DusmanCani3Kisi", 1.8f, new ConfigDescription("3 kiside dusman ve boss cani carpani (tek kisi = 1, oyunun 2 kisiligi = 1.4).", can));
            _can4 = c.Bind("Zorluk", "DusmanCani4Kisi", 2.2f, new ConfigDescription("4 kiside dusman ve boss cani carpani.", can));
            _hiz3 = c.Bind("Zorluk", "DusmanMermiHizi3Kisi", 0.95f, new ConfigDescription("3 kiside dusman mermisi hizi (tek kisi = 1, oyunun 2 kisiligi = 0.95).", hiz));
            _hiz4 = c.Bind("Zorluk", "DusmanMermiHizi4Kisi", 0.95f, new ConfigDescription("4 kiside dusman mermisi hizi.", hiz));
        }

        /// <summary>Oyundaki kisi sayisi. Kat kurulurken 3. ve 4. henuz dogmamis olabilir, o yuzden kayitli olana bakar.</summary>
        internal static int Kisi { get { return Oyuncular.CoopTuru ? 2 + Oyuncular.EkSayisi : 1; } }

        internal static float Can(int kisi) { return kisi >= 4 ? _can4.Value : kisi == 3 ? _can3.Value : kisi == 2 ? GameManager.Instance.COOP_ENEMY_HEALTH_MULTIPLIER : 1f; }
        internal static float Hiz(int kisi) { return kisi >= 4 ? _hiz4.Value : _hiz3.Value; }
        internal static float BossSinir(int kisi) { return (Can(kisi) + 2f) / 2f; }

        /// <summary>Kat ortasinda biri katilir ya da cikarsa, o an var olan dusmanlar da yeni sayiya uyar.</summary>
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
            Eklenti.Gunluk.LogInfo("Dusman gucu " + once + " kisilikten " + simdi + " kisilige: can x" + Can(simdi));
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
