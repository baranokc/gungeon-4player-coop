using System;
using System.Collections;
using Dungeonator;
using InControl;
using UnityEngine;

namespace DortluYerel
{
    /// <summary>3. ve 4. oyuncunun dogmasi, kaydi ve silinmesi. PlayerIDX 2 ve 3 kullanilir.</summary>
    internal static class Oyuncular
    {
        internal const int EnFazla = 4;

        internal static readonly Color[] Renkler =
        {
            Color.white, new Color(1f, 0.55f, 0.85f), new Color(0.5f, 0.9f, 1f), new Color(0.7f, 1f, 0.5f)
        };

        // Yeniden baslatmada kimlerin geri dogacagi.
        private static readonly bool[] _istenen = new bool[EnFazla];
        private static readonly string[] _karakter = new string[EnFazla];

        internal static bool CoopAcik
        {
            get
            {
                return GameManager.HasInstance
                    && GameManager.Instance.CurrentGameType == GameManager.GameType.COOP_2_PLAYER
                    && GameManager.Instance.AllPlayers != null
                    && GameManager.Instance.AllPlayers.Length >= 2;
            }
        }

        internal static bool CoopTuru { get { return GameManager.HasInstance && GameManager.Instance.CurrentGameType == GameManager.GameType.COOP_2_PLAYER; } }
        internal static int EkSayisi { get { int n = 0; for (int id = 2; id < EnFazla; id++) if (_istenen[id]) n++; return n; } }

        /// <summary>Oyuncunun karakter kalibinin adi, oyuncu yoksa null.</summary>
        internal static string Yol(int id)
        {
            PlayerController p = Bul(id);
            return p ? p.name.Replace("(Clone)", "").Trim() : null;
        }

        internal static bool Ek(PlayerController p)
        {
            return p != null && p.PlayerIDX >= 2;
        }

        internal static PlayerController Bul(int id)
        {
            PlayerController[] hepsi = GameManager.Instance.AllPlayers;
            if (hepsi == null) return null;
            for (int i = 0; i < hepsi.Length; i++)
                if (hepsi[i] && hepsi[i].PlayerIDX == id) return hepsi[i];
            return null;
        }

        internal static bool Yasiyor(PlayerController p)
        {
            return p && !p.IsGhost && p.healthHaver != null && p.healthHaver.IsAlive;
        }

        internal static PlayerController YasayanBaska(PlayerController haric)
        {
            PlayerController[] hepsi = GameManager.Instance.AllPlayers;
            for (int i = 0; i < hepsi.Length; i++)
                if (hepsi[i] != haric && Yasiyor(hepsi[i])) return hepsi[i];
            return null;
        }

        private static bool BolumUygun()
        {
            GameManager.LevelOverrideState d = GameManager.Instance.CurrentLevelOverrideState;
            return d == GameManager.LevelOverrideState.FOYER || d == GameManager.LevelOverrideState.NONE;
        }

        internal static int BosNumara()
        {
            for (int id = 2; id < EnFazla; id++)
                if (Bul(id) == null && !Secim.Bekliyor(id)) return id;
            return -1;
        }

        private static void DogumuTamamla(PlayerController p)
        {
            GameManager gm = GameManager.Instance;
            PhysicsEngine.Instance.RegisterOverlappingGhostCollisionExceptions(p.specRigidbody);
            gm.MainCameraController.ClearPlayerCache();
            if (gm.IsFoyer && Foyer.Instance != null) Foyer.Instance.ProcessPlayerEnteredFoyer(p);
        }

        /// <summary>Secimini yapan 3./4. oyuncuyu dogurur. Olmazsa nedenini dondurur, olursa null.</summary>
        internal static string Katil(int id, string karakter)
        {
            GameManager gm = GameManager.Instance;
            PlayerController yan = Yasiyor(gm.PrimaryPlayer) ? gm.PrimaryPlayer : YasayanBaska(null);
            if (gm.PrimaryPlayer == null || gm.SecondaryPlayer == null || yan == null) return "PLAYER 2 MUST JOIN FIRST";
            if (gm.IsLoadingLevel || gm.IsPaused || Dungeon.IsGenerating || GameManager.IsBossIntro) return "PLEASE WAIT";
            if (!BolumUygun()) return "YOU CAN'T JOIN HERE";
            if (yan.CurrentRoom != null && yan.CurrentRoom.IsSealed) return "ROOM IS LOCKED - FINISH THE FIGHT";

            _karakter[id] = karakter;
            PlayerController p = Dogur(id, yan.transform.position);
            if (p == null) return "COULD NOT LOAD CHARACTER";
            int once = Zorluk.Kisi;
            _istenen[id] = true;
            Zorluk.SayiDegisti(once);
            DogumuTamamla(p);
            return null;
        }

        /// <summary>2. oyuncu oyunun kuralinca Cultist dogar; secilen karakterle degistirir.</summary>
        internal static string IkinciyiDegistir(string karakter)
        {
            GameManager gm = GameManager.Instance;
            PlayerController eski = Bul(1);
            if (eski == null) return "PLAYER 2 IS NOT HERE";
            if (eski.name.Replace("(Clone)", "").Trim() == karakter) return null;
            GameObject kalip = KalipYukle(karakter);
            if (kalip == null) return "COULD NOT LOAD CHARACTER";

            Vector3 konum = eski.transform.position;
            eski.SetInputOverride("dortlu: degisiyor");
            eski.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(eski.gameObject);
            gm.SecondaryPlayer = null;
            _karakter[1] = karakter;
            PlayerController yeni = Dogur(1, konum);
            gm.SecondaryPlayer = yeni;
            gm.RefreshAllPlayers();
            // Hizli yeniden baslatmada oyun 2. oyuncuyu bundan uretir.
            GameManager.LastUsedCoopPlayerPrefab = kalip;
            DogumuTamamla(yeni);
            Cihazlar.EylemleriYenile();
            return null;
        }

        /// <summary>F7, tek kisilik Foyer'de: oyunun Cultist konusmasinin yaptigini yapar (kontrolcu yokken Cultist gizlidir).</summary>
        internal static IEnumerator CoopBaslat()
        {
            GameManager gm = GameManager.Instance;
            if (!gm.IsFoyer || gm.IsSelectingCharacter || gm.PrimaryPlayer == null || gm.IsLoadingLevel || gm.IsPaused)
            {
                Eklenti.Gunluk.LogInfo("F7: once Foyer'de 1. oyuncunun karakteri secilmeli.");
                yield break;
            }
            gm.CurrentGameType = GameManager.GameType.COOP_2_PLAYER;
            gm.PrimaryPlayer.ReinitializeMovementRestrictors();
            gm.ClearSecondaryPlayer();
            _karakter[1] = "PlayerCoopCultist";
            GameManager.LastUsedCoopPlayerPrefab = KalipYukle(_karakter[1]);
            PlayerController p = Dogur(1, gm.PrimaryPlayer.transform.position + Vector3.right);
            gm.SecondaryPlayer = p;
            gm.RefreshAllPlayers();
            yield return null;
            GameUIRoot.Instance.ConvertCoreUIToCoopMode();
            DogumuTamamla(p);
            BraveInput.ReassignAllControllers(null);
            if (Foyer.Instance.OnCoopModeChanged != null) Foyer.Instance.OnCoopModeChanged();
            Eklenti.Gunluk.LogInfo("Co-op F7 ile baslatildi.");
        }

        private static GameObject KalipYukle(string ad)
        {
            try { return BraveResources.Load(ad) as GameObject; }
            catch (Exception e) { Eklenti.Gunluk.LogWarning("Karakter yuklenemedi: " + ad + " " + e.Message); return null; }
        }

        internal static bool Istenen(int id) { return _istenen[id]; }

        /// <summary>Pilot'un gecmisi: oyuncunun yerine ikinci gemi. Secilen karakter unutulmaz.</summary>
        internal static void GemiYap(int id) { Dogur(id, Vector3.zero, "PlayerCoopShip"); }

        private static PlayerController Dogur(int id, Vector3 konum) { return Dogur(id, konum, _karakter[id]); }

        private static PlayerController Dogur(int id, Vector3 konum, string karakter)
        {
            GameObject kalip = KalipYukle(karakter);
            if (kalip == null)
            {
                Eklenti.Gunluk.LogWarning(karakter + " bulunamadi, Cultist kullaniliyor.");
                kalip = KalipYukle("PlayerCoopCultist");
            }
            if (kalip == null) { Eklenti.Gunluk.LogError("Hicbir karakter kalibi yuklenemedi."); return null; }

            GameObject go = UnityEngine.Object.Instantiate(kalip, konum, Quaternion.identity);
            go.SetActive(true);
            PlayerController p = go.GetComponent<PlayerController>();
            // Start bir sonraki karede calisir; numara ondan once verilmeli.
            p.PlayerIDX = id;
            p.ActorName = "Player ID " + id;
            // Oyun yalniz 1. oyuncuda ses dinleyicisi birakir; ikinci bir dinleyici sesi bozar.
            AkAudioListener dinleyici = go.GetComponent<AkAudioListener>();
            if (dinleyici) UnityEngine.Object.Destroy(dinleyici);

            GameManager.Instance.RefreshAllPlayers();
            Eklenti.Gunluk.LogInfo("Oyuncu " + (id + 1) + " dogdu: " + kalip.name + " @ " + konum
                + ", toplam " + GameManager.Instance.AllPlayers.Length);
            return p;
        }

        /// <summary>Zindan oyunculari urettikten hemen sonra: eksik ek oyunculari geri dogur.</summary>
        internal static void ZindanOyunculariUretti()
        {
            if (!CoopAcik || !BolumUygun()) return;
            if (GameManager.Instance.PrimaryPlayer == null || GameManager.Instance.SecondaryPlayer == null) return;
            for (int id = 2; id < EnFazla; id++)
                if (_istenen[id] && Bul(id) == null) Dogur(id, Vector3.zero);
        }

        internal static void SonuncuyuCikar()
        {
            for (int id = EnFazla - 1; id >= 2; id--)
                if (Bul(id) != null) { Cikar(id); return; }
        }

        private static void Cikar(int id)
        {
            int once = Zorluk.Kisi;
            _istenen[id] = false;
            Zorluk.SayiDegisti(once);
            Cihazlar.Birak(id);
            PlayerController p = Bul(id);
            if (p == null) return;
            p.SetInputOverride("dortlu: cikiyor");
            p.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(p.gameObject);
            GameManager.Instance.RefreshAllPlayers();
            GameManager.Instance.MainCameraController.ClearPlayerCache();
            Eklenti.Gunluk.LogInfo("Oyuncu " + (id + 1) + " cikti.");
        }

        /// <summary>Co-op kapandiysa (tek kisilik mod) ekler de gider.</summary>
        internal static void Temizle()
        {
            GameManager gm = GameManager.Instance;
            if (gm.CurrentGameType != GameManager.GameType.SINGLE_PLAYER || gm.IsLoadingLevel) return;
            Secim.Sifirla();
            for (int id = 2; id < EnFazla; id++)
                if (_istenen[id]) Cikar(id);
        }
    }
}
