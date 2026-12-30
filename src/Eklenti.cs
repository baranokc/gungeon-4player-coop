using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace GungeonFourPlayer
{
    [BepInPlugin("gungeon.fourplayer.coop", "Gungeon 4-Player Co-op", "0.5.3")]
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
            catch (Exception e) { Gunluk.LogError("Self-test setup failed, starting normally: " + e); }
            KlavyeOyuncusu = Config.Bind("Input", "KeyboardPlayer", -1,
                new ConfigDescription("Player who uses the keyboard and mouse. -1: automatic, player 1 keeps what they started with. "
                    + "0: nobody, everyone uses a controller. 1 or 2: always that player.",
                    new AcceptableValueRange<int>(-1, 2)));
            HudSilahBosluk = Config.Bind("Display", "GunBoxSpacing", 60,
                "How many pixels the gun boxes of players 3 and 4 sit above the one below.");
            PanelGoster = Config.Bind("Display", "StatusPanel", true, "Player and controller list at the middle left in test mode (F10); F6 adds details. Never shown in a normal game.");

            Zorluk.Ayarla(Config);

            var harmony = new Harmony("gungeon.fourplayer.coop");
            int tamam = 0, hata = 0;
            foreach (Type t in Assembly.GetExecutingAssembly().GetTypes())
            {
                if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(t).Patch(); tamam++; }
                catch (Exception e) { hata++; Gunluk.LogError("Patch failed: " + t.Name + "\n" + e); }
            }
            Gunluk.LogInfo("Patches: " + tamam + " applied, " + hata + " failed.");

            var go = new GameObject("GungeonFourPlayer");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            Ornek = go.AddComponent<Surucu>();
            Sinama.Basla();
        }
    }

    /// <summary>Runs every frame: claiming controllers, joining, test keys, panel.</summary>
    public class Surucu : MonoBehaviour
    {
        private float _sonHata = -10f;
        private int _sonCihazSayisi = -1;
        private GUIStyle _stil;
        private float _sonrakiResim;
        private int _resimNo;
        private bool _ayrinti;

        /// <summary>With F5, and every 15 seconds in test mode. At most 12 files, overwriting the oldest.</summary>
        private void EkranGoruntusu()
        {
            bool sira = Sanal.Acik && !Sinama.Acik && Oyuncular.CoopAcik && !GameManager.Instance.IsLoadingLevel
                && Time.realtimeSinceStartup > _sonrakiResim;
            if (!sira && !Input.GetKeyDown(KeyCode.F5)) return;
            _sonrakiResim = Time.realtimeSinceStartup + 15f;
            string klasor = System.IO.Path.Combine(Paths.BepInExRootPath, "GungeonFourPlayer");
            System.IO.Directory.CreateDirectory(klasor);
            string dosya = System.IO.Path.Combine(klasor, "screen-" + (_resimNo++ % 12) + ".png");
            ScreenCapture.CaptureScreenshot(dosya);
            Eklenti.Gunluk.LogInfo("Screenshot: " + dosya);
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
                    Eklenti.Gunluk.LogInfo("Connected controller: " + n);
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
