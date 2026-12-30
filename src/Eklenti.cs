using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace DortluYerel
{
    [BepInPlugin("yerel.gungeon.dortlu", "Dortlu Yerel Co-op", "0.5.2")]
    public class Eklenti : BaseUnityPlugin
    {
        internal static ManualLogSource Gunluk;
        internal static Surucu Ornek;
        internal static ConfigEntry<int> KlavyeOyuncusu;
        internal static ConfigEntry<bool> PanelGoster;
        internal static ConfigEntry<int> HudSilahBosluk;

        private void Awake()
        {
            Gunluk = Logger;
            try { Sinama.Hazirla(); }
            catch (Exception e) { Gunluk.LogError("Oz sinama kurulamadi, normal acilis: " + e); }
            KlavyeOyuncusu = Config.Bind("Girdi", "Klavye", -1,
                new ConfigDescription("Klavye ve fareyi kullanan oyuncu. -1: otomatik, 1. oyuncu neyle basladiysa onunla oynar. "
                    + "0: kimse, herkes kontrolcu. 1 ya da 2: hep o oyuncu.",
                    new AcceptableValueRange<int>(-1, 2)));
            HudSilahBosluk = Config.Bind("Gorunum", "SilahKutusuBoslugu", 60,
                "3. ve 4. oyuncunun silah kutusu, altindakinden kac piksel yukarida dursun.");
            PanelGoster = Config.Bind("Gorunum", "DurumPaneli", true, "Deneme modunda (F10) sol ortadaki oyuncu/kontrolcu listesi; F6 ayrinti ekler. Normal oyunda hic gorunmez.");

            Zorluk.Ayarla(Config);

            var harmony = new Harmony("yerel.gungeon.dortlu");
            int tamam = 0, hata = 0;
            foreach (Type t in Assembly.GetExecutingAssembly().GetTypes())
            {
                if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(t).Patch(); tamam++; }
                catch (Exception e) { hata++; Gunluk.LogError("Yama tutmadi: " + t.Name + "\n" + e); }
            }
            Gunluk.LogInfo("Yamalar: " + tamam + " tamam, " + hata + " hatali.");

            var go = new GameObject("DortluYerel");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            Ornek = go.AddComponent<Surucu>();
            Sinama.Basla();
        }
    }

    /// <summary>Her karede calisan kisim: kontrolcu sahiplenme, katilma, deneme tuslari, panel.</summary>
    public class Surucu : MonoBehaviour
    {
        private float _sonHata = -10f;
        private int _sonCihazSayisi = -1;
        private GUIStyle _stil;
        private float _sonrakiResim;
        private int _resimNo;
        private bool _ayrinti;

        /// <summary>F5 ile, deneme modunda ayrica 15 saniyede bir. En cok 12 dosya, eskisinin ustune yazar.</summary>
        private void EkranGoruntusu()
        {
            bool sira = Sanal.Acik && !Sinama.Acik && Oyuncular.CoopAcik && !GameManager.Instance.IsLoadingLevel
                && Time.realtimeSinceStartup > _sonrakiResim;
            if (!sira && !Input.GetKeyDown(KeyCode.F5)) return;
            _sonrakiResim = Time.realtimeSinceStartup + 15f;
            string klasor = System.IO.Path.Combine(Paths.BepInExRootPath, "DortluYerel");
            System.IO.Directory.CreateDirectory(klasor);
            string dosya = System.IO.Path.Combine(klasor, "ekran-" + (_resimNo++ % 12) + ".png");
            ScreenCapture.CaptureScreenshot(dosya);
            Eklenti.Gunluk.LogInfo("Ekran goruntusu: " + dosya);
        }

        private void Update()
        {
            try
            {
                Sinama.HizUygula();
                Sinama.Ilerle();
                if (Input.GetKeyDown(KeyCode.F6)) _ayrinti = !_ayrinti;
                if (!GameManager.HasInstance || GameManager.Options == null) return;

                int n = InControl.InputManager.Devices.Count;
                if (n != _sonCihazSayisi)
                {
                    _sonCihazSayisi = n;
                    Eklenti.Gunluk.LogInfo("Bagli kontrolcu: " + n);
                    for (int i = 0; i < n; i++)
                        Eklenti.Gunluk.LogInfo("  [" + i + "] " + Cihazlar.Ad(InControl.InputManager.Devices[i]));
                }

                Oyuncular.Temizle();
                Cihazlar.TekKisiIzle();
                Sanal.Guncelle();
                Hud.Guncelle();
                Esit.GerideKalan();
                OyunSonu.Guncelle();
                EkranGoruntusu();
                bool f7 = Input.GetKeyDown(KeyCode.F7);
                if (!Oyuncular.CoopAcik)
                {
                    if (f7 && GameManager.Instance.CurrentGameType == GameManager.GameType.SINGLE_PLAYER)
                        StartCoroutine(Oyuncular.CoopBaslat());
                    return;
                }

                Secim.Guncelle();
                Cihazlar.Guncelle();
                if (f7)
                {
                    int id = Oyuncular.BosNumara();
                    if (id >= 0) Secim.Ekle(id);
                }
                if (Input.GetKeyDown(KeyCode.F8))
                {
                    if (Secim.Secen >= 0) Secim.Vazgec(); else Oyuncular.SonuncuyuCikar();
                }
                if (Input.GetKeyDown(KeyCode.F9) && !Sanal.Acik) Cihazlar.Kaydir();
            }
            catch (Exception e)
            {
                if (Time.realtimeSinceStartup - _sonHata < 5f) return;
                _sonHata = Time.realtimeSinceStartup;
                Eklenti.Gunluk.LogError(e);
            }
        }

        private void LateUpdate() { SecimEkrani.Guncelle(); }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Eklenti.PanelGoster.Value || !Sanal.Acik || Sinama.PanelGizle) return;
            if (!GameManager.HasInstance || GameManager.Instance.IsLoadingLevel || !Oyuncular.CoopAcik) return;
            bool kapali = GameManager.Instance.IsPaused || (Minimap.HasInstance && Minimap.Instance.IsFullscreen);
            if (_stil == null)
            {
                _stil = new GUIStyle(GUI.skin.label);
                _stil.fontStyle = FontStyle.Bold;
            }
            _stil.fontSize = Mathf.Max(12, Screen.height / 60);
            float satir = _stil.fontSize * 1.5f;
            float y = Screen.height * 0.35f;
            for (int id = 0; id < Oyuncular.EnFazla && !kapali; id++)
            {
                PlayerController p = Oyuncular.Bul(id);
                string metin;
                if (id == Secim.Secen) metin = "P" + (id + 1) + ": choosing character";
                else if (Secim.Bekliyor(id)) metin = "P" + (id + 1) + ": waiting to choose";
                else if (p == null) metin = "P" + (id + 1) + ": empty, press START";
                else
                {
                    string girdi = id == Sanal.Yonetilen ? "virtual controller (you)"
                        : id == Cihazlar.KlavyeKimde ? (Sanal.Yonetilen >= 0 ? "idle" : "keyboard/mouse")
                        : Cihazlar.Sahip(id) is SanalCihaz ? (Sanal.Otomatik ? "virtual controller (auto)" : "virtual controller (idle)")
                        : Cihazlar.Sahip(id) != null ? "controller" : "NO CONTROLLER (press A)";
                    metin = "P" + (id + 1) + ": " + girdi;
                    if (_ayrinti && p.healthHaver != null)
                        metin += p.IsGhost || p.healthHaver.IsDead ? "  DEAD"
                            : "  hp " + p.healthHaver.GetCurrentHealth() + "/" + p.healthHaver.GetMaxHealth()
                              + "  armor " + p.healthHaver.Armor + "  blanks " + p.Blanks
                              + (p.CurrentGun != null ? "  clip " + p.CurrentGun.ClipShotsRemaining + "/"
                                 + (p.CurrentGun.InfiniteAmmo ? "inf" : p.CurrentGun.CurrentAmmo.ToString()) : "");
                }
                var r = new Rect(10f, y, Screen.width * 0.5f, satir * 1.3f);
                _stil.normal.textColor = Color.black;
                GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), metin, _stil);
                _stil.normal.textColor = Oyuncular.Renkler[id];
                GUI.Label(r, metin, _stil);
                y += satir;
            }
            if (!kapali)
            {
                _stil.normal.textColor = Color.yellow;
                GUI.Label(new Rect(10f, y, Screen.width * 0.6f, satir * 1.3f),
                    "TEST MODE: F1-F4 pick player, F11 auto move, F10 off", _stil);
            }
        }
    }
}
