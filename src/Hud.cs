using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>HUD for players 3 and 4: copies of the panels of players 1 and 2, on the same side.</summary>
    internal static class Hud
    {
        private class Takim
        {
            public GameUIHeartController Kalp;
            public GameUIBlankController Bos;
            public GameUIAmmoController Silah;
            public GameUIItemController Esya;
            public GameUIReloadBarController Cubuk;
            public dfLabel SilahAdi;
            public dfLabel EsyaAdi;
            public dfLabel Uyari;
            public bool Yerlesti;
            public bool Gorunur;
            public bool Kapali;
            public float SilahAdSure;
            public float EsyaAdSure;
            // Reload warning: whether it is on, its custom text and remaining time, and the blink timer.
            public bool Uyariyor;
            public string OzelYazi = "";
            public float OzelSure;
            public float UyariSaat;
            // Extra boxes of the gun menu, kept separate from player 2's.
            public List<dfSprite> MenuSilah = new List<dfSprite>();
            public List<dfSprite> MenuEsya = new List<dfSprite>();
        }

        // The whole extra panel is drawn at 2x instead of 3x: same pixel art, two thirds the size.
        private const float KucukOlcek = 2f;
        private const float Oran = KucukOlcek / 3f;

        private static readonly Takim[] _takim = new Takim[Oyuncular.EnFazla];
        private static readonly List<PlayerItem> _tekEsya = new List<PlayerItem>();
        private static GameUIRoot _kok;
        private static float _sonHata = -10f;

        private static readonly AccessTools.FieldRef<GameUIRoot, OverridableBool> AltGizli =
            AccessTools.FieldRefAccess<GameUIRoot, OverridableBool>("ForceLowerPanelsInvisibleOverride");
        private static readonly AccessTools.FieldRef<GameUIReloadBarController, dfPanel> DurumPaneli =
            AccessTools.FieldRefAccess<GameUIReloadBarController, dfPanel>("StatusBarPanel");

        private static readonly AccessTools.FieldRef<GameUIRoot, List<dfSprite>> MenuSilahKutusu =
            AccessTools.FieldRefAccess<GameUIRoot, List<dfSprite>>("additionalGunBoxesSecondary");
        private static readonly AccessTools.FieldRef<GameUIRoot, List<dfSprite>> MenuEsyaKutusu =
            AccessTools.FieldRefAccess<GameUIRoot, List<dfSprite>>("additionalItemBoxesSecondary");
        private static readonly AccessTools.FieldRef<GameUIAmmoController, int> ModulSayisi =
            AccessTools.FieldRefAccess<GameUIAmmoController, int>("m_cachedNumberModules");
        private static readonly MethodInfo MenuAc = AccessTools.Method(typeof(GameUIRoot), "HandleMetalGearGunSelect");

        /// <summary>The extra player making the game calls that only ask "is this player 1?".</summary>
        internal static PlayerController Cagiran;
        /// <summary>The player who opened the gun menu (0-3), or -1.</summary>
        internal static int MenudeKim = -1;

        private static void Hata(string nerede, Exception e)
        {
            if (Time.realtimeSinceStartup - _sonHata < 5f) return;
            _sonHata = Time.realtimeSinceStartup;
            Eklenti.Gunluk.LogError("HUD " + nerede + ": " + e);
        }

        private static Takim Al(PlayerController p)
        {
            if (!Oyuncular.Ek(p) || p.PlayerIDX >= _takim.Length || !_kok || _kok != GameUIRoot.Instance) return null;
            return _takim[p.PlayerIDX];
        }

        // ---------- Copying ----------

        /// <summary>Right before GameUIRoot.Start: the panels are still empty, so the copy is clean.</summary>
        internal static void Kur(GameUIRoot kok)
        {
            _kok = kok;
            for (int i = 0; i < _takim.Length; i++) _takim[i] = null;
            for (int id = 2; id < Oyuncular.EnFazla; id++)
            {
                try { _takim[id] = Kopyala(kok, id); }
                catch (Exception e) { Eklenti.Gunluk.LogError("Could not copy the HUD, P" + (id + 1) + ": " + e); }
            }
        }

        private static Takim Kopyala(GameUIRoot kok, int id)
        {
            int k = id - 2;
            var t = new Takim();
            t.Kalp = Esle(kok.heartControllers[k], id);
            t.Bos = Esle(kok.blankControllers[k], id);
            // In co-op the gun box is [1] (left) for player 1 and [0] (right) for player 2.
            t.Silah = Esle(kok.ammoControllers[1 - k], id);
            t.Esya = Esle(kok.itemControllers[k], id);
            t.Cubuk = Esle(kok.p_secondaryPlayerReloadBar, id);

            GameUIAmmoController s = t.Silah;
            for (int i = 0; i < s.gunSprites.Length; i++) s.gunSprites[i] = Icine(s.gunSprites[i], s.transform, "gun picture");
            s.GunBoxSprite = Icine(s.GunBoxSprite, s.transform, "gun box");
            s.GunAmmoCountLabel = Icine(s.GunAmmoCountLabel, s.transform, "ammo text");
            s.GunClipCountLabel = Icine(s.GunClipCountLabel, s.transform, "clip text");
            s.InitialBottomCapSprite = Icine(s.InitialBottomCapSprite, s.transform, "ammo bottom");
            s.InitialTopCapSprite = Icine(s.InitialTopCapSprite, s.transform, "ammo top");
            s.GunQuickSwitchIcon = Icine(s.GunQuickSwitchIcon, s.transform, "switch icon");
            s.GunCooldownFillSprite = Icine(s.GunCooldownFillSprite, s.transform, "cooldown");
            s.GunCooldownForegroundSprite = Icine(s.GunCooldownForegroundSprite, s.transform, "cooldown front");

            GameUIItemController e = t.Esya;
            e.itemSprite = Icine(e.itemSprite, e.transform, "item picture");
            e.ItemBoxSprite = Icine(e.ItemBoxSprite, e.transform, "item box");
            e.ItemBoxFillSprite = Icine(e.ItemBoxFillSprite, e.transform, "item cooldown");
            e.ItemBoxFGSprite = Icine(e.ItemBoxFGSprite, e.transform, "item front");
            e.ItemCountLabel = Icine(e.ItemCountLabel, e.transform, "item count");

            GameUIReloadBarController c = t.Cubuk;
            c.progressSlider = Icine(c.progressSlider, c.transform, "reload bar");
            c.activeReloadSprite = Icine(c.activeReloadSprite, c.transform, "active reload");
            c.celebrationSprite = Icine(c.celebrationSprite, c.transform, "celebration");
            DurumCubuklariniAyir(c);

            // In co-op the gun name follows the gun box: [1] left, [0] right. The item name is [0] left, [1] right.
            t.SilahAdi = Yazi(kok.gunNameLabels[1 - k], id);
            t.EsyaAdi = Yazi(kok.itemNameLabels[k], id);

            Goster(t, false);
            Eklenti.Gunluk.LogInfo("HUD copied: P" + (id + 1));
            return t;
        }

        private static T Esle<T>(T asil, int id) where T : MonoBehaviour
        {
            GameObject go = UnityEngine.Object.Instantiate(asil.gameObject, asil.transform.parent, false);
            go.name = asil.gameObject.name + " O" + (id + 1);
            var c = go.GetComponent<dfControl>();
            var a = asil.GetComponent<dfControl>();
            if (c != null && a != null && a.Parent != null) a.Parent.AddControl(c);
            return go.GetComponent<T>();
        }

        private static dfLabel Yazi(dfLabel asil, int id)
        {
            GameObject go = UnityEngine.Object.Instantiate(asil.gameObject, asil.transform.parent, false);
            go.name = asil.gameObject.name + " O" + (id + 1);
            var c = go.GetComponent<dfLabel>();
            if (asil.Parent != null) asil.Parent.AddControl(c);
            c.Text = "";
            c.TextScale = KucukOlcek;
            c.IsVisible = false;
            return c;
        }

        /// <summary>A part outside the panel still points to the original in the copy; then that part is copied too.</summary>
        private static T Icine<T>(T parca, Transform sahip, string ad) where T : Component
        {
            if (!parca || parca.transform.IsChildOf(sahip)) return parca;
            Eklenti.Gunluk.LogWarning("HUD: " + ad + " is outside the panel, copied separately.");
            GameObject go = UnityEngine.Object.Instantiate(parca.gameObject, parca.transform.parent, false);
            var c = go.GetComponent<dfControl>();
            var a = parca.GetComponent<dfControl>();
            if (c != null && a != null && a.Parent != null) a.Parent.AddControl(c);
            return go.GetComponent<T>();
        }

        private static void DurumCubuklariniAyir(GameUIReloadBarController c)
        {
            if (!c.statusBarDrain) return;
            Transform panel = c.statusBarDrain.transform.parent;
            if (!panel.IsChildOf(c.transform))
            {
                GameObject go = UnityEngine.Object.Instantiate(panel.gameObject, panel.parent, false);
                c.statusBarDrain = Ayni(c.statusBarDrain, go);
                c.statusBarPoison = Ayni(c.statusBarPoison, go);
                c.statusBarFire = Ayni(c.statusBarFire, go);
                c.statusBarCurse = Ayni(c.statusBarCurse, go);
                panel = go.transform;
            }
            DurumPaneli(c) = panel.GetComponent<dfPanel>();
        }

        private static dfProgressBar Ayni(dfProgressBar asil, GameObject kopya)
        {
            return kopya.transform.GetChild(asil.transform.GetSiblingIndex()).GetComponent<dfProgressBar>();
        }

        // ---------- Layout and visibility ----------

        /// <summary>
        /// Every frame: the copy sits above or below the original wherever it goes, also when it slides off screen.
        /// </summary>
        private static void Yerlestir(Takim t, int id)
        {
            int k = id - 2;
            dfPanel asilKalp = _kok.heartControllers[k].Panel, asilBos = _kok.blankControllers[k].Panel;
            float ustu = Mathf.Max(asilBos.RelativePosition.y + asilBos.Height, AltSinir(_kok.heartControllers[k], asilKalp));
            // On the left, the key and money row sits under the blanks.
            if (k == 0) ustu += asilBos.Height;
            float y = ustu + 18f;
            t.Kalp.Panel.RelativePosition = new Vector3(asilKalp.RelativePosition.x, y, asilKalp.RelativePosition.z);
            float kalpBoy = Mathf.Max(16f * KucukOlcek, AltSinir(t.Kalp, t.Kalp.Panel) - y);
            t.Bos.Panel.RelativePosition = new Vector3(asilBos.RelativePosition.x, y + kalpBoy + 4f, asilBos.RelativePosition.z);

            // The original clip bar extends upwards at the edge; the copy moves in by the number of bars.
            GameUIAmmoController asil = _kok.ammoControllers[1 - k];
            float birim = _kok.PixelsToUnits();
            int modul = Mathf.Max(1, ModulSayisi(asil));
            float yukari = (asil.GunBoxSprite.Height + Eklenti.HudSilahBosluk.Value) * birim;
            t.Silah.transform.position = asil.transform.position
                + new Vector3((k == 0 ? 1f : -1f) * (6f + 30f * modul) * birim, yukari, 0f);
            if (MenudeKim != id) KutuYeri(t, asil, k == 0);
            EsyaYeri(t, k);
            AdYeri(t, k == 0);

            if (t.Yerlesti) return;
            t.Yerlesti = true;
            Eklenti.Gunluk.LogInfo("HUD position P" + (id + 1) + ": hearts " + t.Kalp.Panel.RelativePosition + ", original hearts "
                + asilKalp.RelativePosition + ", gun box " + t.Silah.GunBoxSprite.GetScreenRect() + ", original "
                + asil.GunBoxSprite.GetScreenRect() + ", screen " + _kok.Manager.GetScreenSize());
        }

        private static bool _cubukYazildi;
        private static Transform _cubuk;
        private static Vector3 _cubukYeri;

        /// <summary>
        /// In the Pilot and Bullet pasts the boss bar is vertical at the right edge and covers P4's HUD.
        /// While P4 is visible the bar moves to the left of their hearts and gun box; without P4 it stays where the game puts it.
        /// </summary>
        private static void DikeyCubuk()
        {
            GameUIBossHealthController b = _kok.bossControllerSide;
            Takim t = _takim.Length > 3 ? _takim[3] : null;
            if (!b || !b.tankSprite) return;
            if (!b.IsActive || t == null || !t.Gorunur)
            {
                if (_cubuk && !b.tankSprite.IsVisible) { _cubuk.localPosition = _cubukYeri; _cubuk = null; }
                return;
            }
            dfControl kap = b.tankSprite;
            while (kap.Parent && !b.barSprites[0].transform.IsChildOf(kap.transform)) kap = kap.Parent;
            Rect c = b.tankSprite.GetScreenRect();
            if (c.width <= 0f) return;
            float sol = t.Silah.GunBoxSprite.GetScreenRect().xMin;
            foreach (dfSprite x in t.Kalp.extantHearts) if (x) sol = Mathf.Min(sol, x.GetScreenRect().xMin);
            foreach (dfSprite x in t.Kalp.extantArmors) if (x) sol = Mathf.Min(sol, x.GetScreenRect().xMin);
            foreach (dfSprite x in t.Bos.extantBlanks) if (x) sol = Mathf.Min(sol, x.GetScreenRect().xMin - 40f);
            sol = Mathf.Max(sol - 16f, Screen.width * 0.65f);
            if (!_cubukYazildi)
            {
                _cubukYazildi = true;
                Eklenti.Gunluk.LogInfo("Vertical boss bar: " + c + " -> right edge " + sol + ", container " + kap.name + ", gun " + t.Silah.GunBoxSprite.GetScreenRect());
            }
            if (Mathf.Abs(sol - c.xMax) < 1f) return;
            Vector3[] k = b.tankSprite.GetCorners();
            if (_cubuk != kap.transform) { _cubuk = kap.transform; _cubukYeri = _cubuk.localPosition; }
            _cubuk.position += Vector3.right * ((sol - c.xMax) * (k[1].x - k[0].x) / c.width);
        }

        /// <summary>Hearts that wrap to a second row are taller than the panel; returns the bottom of the lowest visible heart.</summary>
        private static float AltSinir(GameUIHeartController h, dfPanel panel)
        {
            float alt = 0f;
            foreach (dfSprite s in h.extantHearts) if (s) alt = Mathf.Max(alt, s.RelativePosition.y + s.Height);
            foreach (dfSprite s in h.extantArmors) if (s) alt = Mathf.Max(alt, s.RelativePosition.y + s.Height);
            return panel.RelativePosition.y + alt;
        }

        /// <summary>Converts the box and ammo text positions, which the game hard-codes for 3x, to 2x.</summary>
        private static void KutuYeri(Takim t, GameUIAmmoController asil, bool sol)
        {
            dfSprite kutu = t.Silah.GunBoxSprite, ak = asil.GunBoxSprite;
            var panel = t.Silah.GetComponent<dfPanel>();
            var asilPanel = asil.GetComponent<dfPanel>();
            int modul = Mathf.Max(1, ModulSayisi(t.Silah));
            float kenar = (9f + 2f * t.Silah.AdditionalGunBoxSprites.Count + 10f * (modul - 1)) * KucukOlcek;
            // The cards behind come from a prefab at 3x.
            foreach (dfControl kart in t.Silah.AdditionalGunBoxSprites)
            {
                if (!kart) continue;
                kart.Size = kutu.Size;
                kart.RelativePosition = new Vector3((sol ? -2f : 2f) * KucukOlcek, 0f, 0f);
            }
            float altPay = (asilPanel.Height - ak.RelativePosition.y - ak.Height) * Oran;
            kutu.RelativePosition = new Vector3(sol ? kenar : panel.Width - kenar - kutu.Width,
                panel.Height - altPay - kutu.Height, kutu.RelativePosition.z);

            dfLabel yazi = t.Silah.GunAmmoCountLabel, ay = asil.GunAmmoCountLabel;
            float dy = ay.RelativePosition.y + ay.Height - ak.RelativePosition.y;
            float x = sol ? kutu.RelativePosition.x + (ay.RelativePosition.x - ak.RelativePosition.x) * Oran
                : kutu.RelativePosition.x + kutu.Width
                    - (ak.RelativePosition.x + ak.Width - ay.RelativePosition.x - ay.Width) * Oran - yazi.Width;
            yazi.RelativePosition = new Vector3(x, kutu.RelativePosition.y + dy * Oran - yazi.Height, yazi.RelativePosition.z);
        }

        private static void EsyaYeri(Takim t, int k)
        {
            // The box's anchor depends on the original panel, so measure from the corner.
            dfSprite kutu = t.Silah.GunBoxSprite;
            Vector3[] kose = kutu.GetCorners();
            float sol = kose[0].x, sag = kose[1].x, ust = kose[0].y, bosluk = 4f * KucukOlcek * _kok.PixelsToUnits();
            kose = t.Esya.ItemBoxSprite.GetCorners();
            float x = k == 0 ? sag + bosluk - kose[0].x : sol - bosluk - kose[1].x;
            t.Esya.transform.position += new Vector3(x, ust - kose[0].y, 0f);
        }

        /// <summary>Name labels follow the game's rule: next to the item box if there is one, otherwise the gun box.</summary>
        private static void AdYeri(Takim t, bool sol)
        {
            float b = _kok.PixelsToUnits();
            dfSprite kutu = t.Esya.ItemBoxSprite.IsVisible ? t.Esya.ItemBoxSprite : t.Silah.GunBoxSprite;
            Vector3[] kose = kutu.GetCorners();
            float x = sol ? kose[1].x + 4f * b : kose[0].x - 4f * b;
            // Measure from the corner and shift, whatever the label's anchor is.
            Tasi(t.EsyaAdi, x, kose[0].y, sol);
            Tasi(t.SilahAdi, x, kose[0].y - t.EsyaAdi.Height * b, sol);
        }

        private static void Tasi(dfLabel l, float x, float ust, bool sol)
        {
            Vector3[] k = l.GetCorners();
            l.transform.position += new Vector3(x - (sol ? k[0].x : k[1].x), ust - k[0].y, 0f);
        }

        private static void Goster(Takim t, bool acik)
        {
            t.Gorunur = acik;
            foreach (Component c in new Component[] { t.Kalp, t.Bos, t.Silah, t.Esya })
            {
                var panel = c.GetComponent<dfPanel>();
                if (acik) panel.IsEnabled = true;
                panel.IsVisible = acik;
            }
            foreach (dfSprite s in t.Kalp.extantHearts) if (s) s.IsVisible = acik;
            foreach (dfSprite s in t.Kalp.extantArmors) if (s) s.IsVisible = acik;
            foreach (dfSprite s in t.Bos.extantBlanks) if (s) s.IsVisible = acik;
            t.Silah.temporarilyPreventVisible = !acik;
            t.Esya.temporarilyPreventVisible = !acik;
            t.Silah.ToggleRenderers(acik);
            if (!acik)
            {
                foreach (tk2dClippedSprite g in t.Silah.gunSprites) g.renderer.enabled = false;
                t.Esya.ToggleRenderers(false);
                t.SilahAdi.IsVisible = false;
                t.EsyaAdi.IsVisible = false;
            }
        }

        private static void MenuTakibi()
        {
            if (!_kok.MetalGearActive) { MenudeKim = -1; return; }
            if (MenudeKim < 0) MenudeKim = 0;
        }

        /// <summary>Every frame: panels are hidden if the player is missing or dead, or during a pause or cutscene.</summary>
        internal static void Guncelle()
        {
            if (!_kok || _kok != GameUIRoot.Instance) return;
            MenuTakibi();
            try { DikeyCubuk(); }
            catch (Exception e) { Hata("vertical boss bar", e); }
            for (int id = 2; id < _takim.Length; id++)
            {
                Takim t = _takim[id];
                if (t == null) continue;
                try
                {
                    PlayerController p = Oyuncular.CoopAcik ? Oyuncular.Bul(id) : null;
                    bool acik = Oyuncular.Yasiyor(p) && !t.Kapali && !GameManager.Instance.IsLoadingLevel
                        && !GameManager.Instance.IsPaused && _kok.IsCoreUIVisible() && !AltGizli(_kok).Value
                        && GameManager.Instance.CurrentLevelOverrideState != GameManager.LevelOverrideState.FOYER
                        && !(Minimap.HasInstance && Minimap.Instance.IsFullscreen)
                        // Another player's gun menu opens upwards; the copy above makes room.
                        && (MenudeKim < 0 || MenudeKim == id);
                    if (acik != t.Gorunur) Goster(t, acik);
                    if (acik)
                    {
                        Yerlestir(t, id);
                        if (MenudeKim == id) { t.Esya.GetComponent<dfPanel>().IsVisible = false; t.Esya.ToggleRenderers(false); }
                        else t.Esya.GetComponent<dfPanel>().IsVisible = true;
                        AdSuresi(t.SilahAdi, ref t.SilahAdSure);
                        AdSuresi(t.EsyaAdi, ref t.EsyaAdSure);
                    }
                    UyariGuncelle(t, p);
                    if (p == null)
                    {
                        t.Cubuk.CancelReload();
                        t.Cubuk.UpdateStatusBars(null);
                    }
                }
                catch (Exception e) { Hata("visibility P" + (id + 1), e); }
            }
        }

        private static void AdSuresi(dfLabel l, ref float sure)
        {
            sure -= GameManager.INVARIANT_DELTA_TIME;
            l.IsVisible = sure > 0f;
            if (sure > 0f) l.Opacity = Mathf.Min(1f, sure);
        }

        // ---------- Reload warning ----------

        private static void UyariAc(Takim t, float sure, string anahtar)
        {
            if (!t.Uyari)
            {
                t.Uyari = _kok.Manager.AddPrefab(_kok.p_needsReloadLabel.gameObject).GetComponent<dfLabel>();
                t.Uyari.IsVisible = false;
                var izle = t.Uyari.GetComponent<dfFollowObject>();
                if (izle) izle.enabled = false;
            }
            if (sure > 0f)
            {
                t.OzelYazi = anahtar;
                t.OzelSure = sure;
            }
            if (!t.Uyariyor) t.UyariSaat = 0f;
            t.Uyariyor = true;
        }

        private static readonly MethodInfo CeviriAl = AccessTools.Method(typeof(dfControl), "getLocalizedValue");
        private static string Ceviri(dfLabel l, string anahtar) { return (string)CeviriAl.Invoke(l, new object[] { anahtar }); }

        /// <summary>For the self-test: are the warning and name labels on, and where is the box on screen?</summary>
        internal static bool UyariAcik(int id) { return _takim[id] != null && _takim[id].Uyariyor; }
        internal static bool AdAcik(int id, bool silah) { return _takim[id] != null && (silah ? _takim[id].SilahAdi : _takim[id].EsyaAdi).IsVisible; }
        /// <summary>For the self-test: names of anything left on screen from this player, or empty.</summary>
        internal static string Izler(int id)
        {
            string s = "";
            Takim t = _takim[id];
            if (t != null)
            {
                if (t.Gorunur) s += "HUD ";
                if (t.Uyariyor) s += "warning ";
                if (t.SilahAdi.IsVisible || t.EsyaAdi.IsVisible) s += "gun/item name ";
                foreach (Component c in new Component[] { t.Kalp, t.Bos, t.Silah, t.Esya, t.Cubuk.progressSlider })
                {
                    var d = c.GetComponent<dfControl>();
                    if (d && d.IsVisible && d.gameObject.activeInHierarchy && d.Opacity > 0f) s += c.name + " ";
                }
                foreach (Renderer r in t.Silah.GetComponentsInChildren<Renderer>()) if (r.enabled && r.isVisible) s += "picture:" + r.name + " ";
            }
            if (_ad[id] && _ad[id].IsVisible) s += "foot name ";
            if (_ad[id + Oyuncular.EnFazla] && _ad[id + Oyuncular.EnFazla].IsVisible) s += "panel name ";
            return s;
        }
        internal static bool Acik(int id) { return _takim[id] != null && _takim[id].Gorunur; }

        private static void UyariKapat(Takim t)
        {
            t.Uyariyor = false;
            t.OzelSure = 0f;
            if (t.Uyari) t.Uyari.IsVisible = false;
        }

        private static void UyariGuncelle(Takim t, PlayerController p)
        {
            if (!t.Uyariyor) return;
            if (!Oyuncular.Yasiyor(p) || p.CurrentGun == null || GameManager.Instance.IsPaused || GameManager.Instance.IsLoadingLevel)
            {
                UyariKapat(t);
                return;
            }
            t.Uyari.transform.localScale = Vector3.one / GameUIRoot.GameUIScalar;
            if (t.OzelSure > 0f)
            {
                t.OzelSure -= BraveTime.DeltaTime;
                t.Uyari.Text = Ceviri(t.Uyari, t.OzelYazi);
                t.Uyari.Color = Color.white;
                t.Uyari.IsVisible = true;
                if (t.OzelSure <= 0f) UyariKapat(t);
                return;
            }
            bool bitti = p.CurrentGun.CurrentAmmo == 0;
            t.Uyari.Text = Ceviri(t.Uyari, bitti ? "#RELOAD_EMPTY" : "#RELOAD");
            t.Uyari.Color = bitti ? Color.red : Color.white;
            t.UyariSaat += BraveTime.DeltaTime;
            t.Uyari.IsVisible = Mathf.Repeat(t.UyariSaat, 1.2f) < 0.6f && (!bitti || p.IsInCombat);
        }

        /// <summary>The moment the game places its warning labels: above the character's head.</summary>
        internal static void UyariYeri()
        {
            if (!_kok || _kok != GameUIRoot.Instance) return;
            try { Adlar(); }
            catch (Exception e) { Hata("names", e); }
            if (Oyuncular.CoopAcik && AsilUyarilar(_kok) != null && AsilUyarilar(_kok).Count > 1 && AsilUyariyor(_kok)[1])
                UyariAyir(AsilUyarilar(_kok)[1], 1);
            for (int id = 2; id < _takim.Length; id++)
            {
                Takim t = _takim[id];
                PlayerController p = t != null && t.Uyariyor && t.Uyari ? Oyuncular.Bul(id) : null;
                if (p == null) continue;
                float ek = p.CurrentGun && p.CurrentGun.Handedness == GunHandedness.NoHanded ? 0.5f : 0f;
                var kayma = new Vector3(p.specRigidbody.UnitCenter.x - p.transform.position.x + 0.125f, p.SpriteDimensions.y + ek, 0f);
                Vector3 yer = dfFollowObject.ConvertWorldSpaces(p.transform.position + kayma,
                    GameManager.Instance.MainCameraController.Camera, _kok.Manager.RenderCamera).WithZ(0f);
                t.Uyari.transform.position = yer.QuantizeFloor(t.Uyari.PixelsToUnits()
                    / (Pixelator.Instance.ScaleTileScale / Pixelator.Instance.CurrentTileScale));
                UyariAyir(t.Uyari, id);
            }
        }

        private static readonly AccessTools.FieldRef<GameUIRoot, List<dfLabel>> AsilUyarilar =
            AccessTools.FieldRefAccess<GameUIRoot, List<dfLabel>>("m_extantReloadLabels");
        private static readonly AccessTools.FieldRef<GameUIRoot, List<bool>> AsilUyariyor =
            AccessTools.FieldRefAccess<GameUIRoot, List<bool>>("m_displayingReloadNeeded");

        /// <summary>Keep warnings of neighbouring players apart: an extra player's goes above the others.</summary>
        private static void UyariAyir(dfLabel l, int id)
        {
            // Check that the warning is active, not its blink, or the label jumps every time a neighbour's lights up.
            var digerleri = new List<dfLabel>();
            for (int i = 0; i < id; i++)
            {
                if (i < 2 && i < AsilUyarilar(_kok).Count && AsilUyariyor(_kok)[i]) digerleri.Add(AsilUyarilar(_kok)[i]);
                if (i >= 2 && _takim[i] != null && _takim[i].Uyariyor) digerleri.Add(_takim[i].Uyari);
            }
            for (int tur = 0; tur < digerleri.Count; tur++)
            {
                bool kaydi = false;
                foreach (dfLabel d in digerleri)
                {
                    if (!d) continue;
                    Vector3[] a = l.GetCorners(), b = d.GetCorners();
                    if (a[0].x >= b[1].x || a[1].x <= b[0].x || a[0].y <= b[2].y || a[2].y >= b[0].y) continue;
                    l.transform.position += new Vector3(0f, b[0].y - a[2].y + _kok.PixelsToUnits(), 0f);
                    kaydi = true;
                }
                if (!kaydi) return;
            }
        }

        internal static void DoldurmayiTemizle(int id)
        {
            for (int i = 2; i < _takim.Length; i++)
            {
                if (_takim[i] == null || (id != -1 && id != i)) continue;
                _takim[i].Cubuk.CancelReload();
                _takim[i].Cubuk.UpdateStatusBars(null);
                UyariKapat(_takim[i]);
            }
        }

        // ---------- Name labels ----------

        /// <summary>The game only asks "is this player 1?"; if an extra player is calling, their own label is used.</summary>
        internal static bool AdIste(string ad)
        {
            Takim t = Al(Cagiran);
            if (t == null) return false;
            switch (ad)
            {
                case "TemporarilyShowGunName": t.SilahAdSure = 3f; t.EsyaAdSure = 0f; break;
                case "TemporarilyShowItemName": t.EsyaAdSure = 3f; t.SilahAdSure = 0f; break;
                case "ClearGunName": t.SilahAdSure = 0f; break;
                case "ClearItemName": t.EsyaAdSure = 0f; break;
            }
            return true;
        }

        private static readonly AccessTools.FieldRef<GameUIAmmoController, List<dfTiledSprite>> MermiCubugu =
            AccessTools.FieldRefAccess<GameUIAmmoController, List<dfTiledSprite>>("fgSpritesForModules");

        /// <summary>
        /// The white flash of spent bullets is laid out downwards at 3x; in the original panel it runs off screen,
        /// in the copy above it spills into the panel below. It is shrunk and placed inside the bar, over the spent bullets.
        /// </summary>
        private static void Parlamalar(Takim t)
        {
            foreach (dfTiledSprite cubuk in MermiCubugu(t.Silah))
            {
                if (!cubuk) continue;
                float mermi = cubuk.SpriteInfo.sizeInPixels.y * KucukOlcek;
                int sira = 0;
                for (int i = 0; i < cubuk.Controls.Count; i++)
                {
                    var s = cubuk.Controls[i] as dfSprite;
                    if (!s || s.name == "flash" || !s.GetComponent<dfSpriteAnimation>()) continue;
                    s.name = "flash";
                    s.Size = s.Size * Oran;
                    s.RelativePosition = new Vector3((cubuk.Width - s.Width) / 2f, -(sira + 0.5f) * mermi - s.Height / 2f, s.RelativePosition.z);
                    sira++;
                }
            }
        }

        private static void SilahVerisi(Takim t, PlayerController p, GunInventory env, int kayma)
        {
            Gun g = env.CurrentGun;
            EncounterTrackable e = g != null ? g.GetComponent<EncounterTrackable>() : null;
            t.SilahAdi.Text = g == null ? "" : e != null ? e.GetModifiedDisplayName() : g.gunName;
            // The card flip animation is written for two corners; in an extra panel the gun changes directly.
            t.Silah.SuppressNextGunFlip = true;
            Kucuk(() => t.Silah.UpdateUIGun(env, 0));
            Parlamalar(t);
            if (kayma != 0) { t.SilahAdSure = 3f; t.EsyaAdSure = 0f; }
        }

        private static void DoldurGerekli(Takim t, PlayerController p, Gun g)
        {
            if (g != null && g.ClipShotsRemaining == 0 && (g.ClipCapacity > 1 || g.ammo == 0) && !g.IsReloading
                && !p.IsInputOverridden && !g.IsHeroSword)
            {
                p.gunReloadDisplayTimer += BraveTime.DeltaTime;
                if (p.gunReloadDisplayTimer > 0.25f) UyariAc(t, -1f, "");
                return;
            }
            p.gunReloadDisplayTimer = 0f;
            if (t.Uyariyor && t.OzelSure <= 0f) UyariKapat(t);
        }

        private static void EsyaVerisi(Takim t, PlayerController p, PlayerItem esya)
        {
            string ad = "";
            if (esya)
            {
                EncounterTrackable e = esya.GetComponent<EncounterTrackable>();
                ad = e != null ? e.journalData.GetPrimaryDisplayName() : esya.DisplayName;
            }
            t.EsyaAdi.Text = ad;
            _tekEsya.Clear();
            if (esya) _tekEsya.Add(esya);
            Kucuk(() => t.Esya.UpdateItem(esya, _tekEsya));
            // The game hard-codes the cooldown bar's position for 3x.
            t.Esya.ItemBoxFGSprite.RelativePosition = t.Esya.ItemBoxSprite.RelativePosition;
            t.Esya.ItemBoxFillSprite.RelativePosition = t.Esya.ItemBoxSprite.RelativePosition + new Vector3(123f, 3f, 0f) * Oran;
        }

        // ---------- Gun menu ----------

        /// <summary>At every step of the menu, use the extra player's panel instead of the game's "player 2" corner.</summary>
        private class Kosede : IEnumerator
        {
            private readonly IEnumerator _is;
            private readonly Takim _t;
            private readonly PlayerController _p;

            internal Kosede(IEnumerator asil, Takim t, PlayerController p) { _is = asil; _t = t; _p = p; }
            public object Current { get { return _is.Current; } }
            public void Reset() { }

            public bool MoveNext()
            {
                GameUIRoot k = _kok;
                if (!k || k != GameUIRoot.Instance) return false;
                GameUIAmmoController silah = k.ammoControllers[0];
                GameUIItemController esya = k.itemControllers[1];
                List<dfSprite> ms = MenuSilahKutusu(k), me = MenuEsyaKutusu(k);
                PlayerController eski = Cagiran;
                float olcek = Pixelator.Instance.CurrentTileScale;
                k.ammoControllers[0] = _t.Silah;
                k.itemControllers[1] = _t.Esya;
                MenuSilahKutusu(k) = _t.MenuSilah;
                MenuEsyaKutusu(k) = _t.MenuEsya;
                Cagiran = _p;
                Pixelator.Instance.CurrentTileScale = KucukOlcek;
                try { return _is.MoveNext(); }
                finally
                {
                    k.ammoControllers[0] = silah;
                    k.itemControllers[1] = esya;
                    MenuSilahKutusu(k) = ms;
                    MenuEsyaKutusu(k) = me;
                    Cagiran = eski;
                    Pixelator.Instance.CurrentTileScale = olcek;
                }
            }
        }

        internal static IEnumerator Sar(IEnumerator asil, PlayerController p)
        {
            Takim t = Al(p);
            return t == null || asil is Kosede ? asil : new Kosede(asil, t, p);
        }

        internal static void SilahMenusuAc(PlayerController p)
        {
            Takim t = Al(p);
            if (t == null || !t.Gorunur || p.IsGhost || p.inventory.AllGuns.Count < 2 || _kok.MetalGearActive) return;
            int yan = p.inventory.AllGuns.Count == 2 ? 0 : p.PlayerIDX == 2 ? 1 : -1;
            MenudeKim = p.PlayerIDX;
            _kok.StartCoroutine(Sar((IEnumerator)MenuAc.Invoke(_kok, new object[] { p, yan }), p));
        }

        // ---------- Calls from the game ----------

        private static void Kucuk(Action is_)
        {
            Pixelator px = Pixelator.Instance;
            float eski = px.CurrentTileScale;
            px.CurrentTileScale = KucukOlcek;
            try { is_(); }
            finally { px.CurrentTileScale = eski; }
        }

        /// <summary>Does GameUIRoot's work for an extra player on the copied panels.</summary>
        internal static void Yonlendir(string ad, object[] a, PlayerController p)
        {
            Takim t = Al(p);
            if (t == null) return;
            try
            {
                switch (ad)
                {
                    case "UpdatePlayerHealthUI":
                        if (t.Gorunur) Kucuk(() => t.Kalp.UpdateHealth((HealthHaver)a[1]));
                        break;
                    case "UpdatePlayerBlankUI":
                        if (t.Gorunur) Kucuk(() => t.Bos.UpdateBlanks(p.Blanks));
                        break;
                    case "SetAmmoCountColor":
                        t.Silah.SetAmmoCountLabelColor((Color)a[0]);
                        break;
                    case "UpdateGunData":
                        var env = (GunInventory)a[0];
                        DoldurGerekli(t, p, env.CurrentGun);
                        if (t.Gorunur && MenudeKim != p.PlayerIDX) SilahVerisi(t, p, env, (int)a[1]);
                        break;
                    case "InformNeedsReload":
                        UyariAc(t, (float)a[2], (string)a[3]);
                        break;
                    case "UpdateItemData":
                        if (t.Gorunur && MenudeKim != p.PlayerIDX) EsyaVerisi(t, p, (PlayerItem)a[1]);
                        break;
                    case "StartPlayerReloadBar":
                        t.Cubuk.TriggerReload(p, (Vector3)a[1], (float)a[2], 0.65f, 1);
                        break;
                    case "DisableCoopPlayerUI":
                        t.Kapali = true;
                        break;
                    case "ReenableCoopPlayerUI":
                        t.Kapali = false;
                        break;
                }
            }
            catch (Exception e) { Hata(ad + " O" + (p.PlayerIDX + 1), e); }
        }

        internal static GameUIReloadBarController Cubuk(PlayerController p)
        {
            Takim t = Al(p);
            return t != null ? t.Cubuk : null;
        }

        internal static void OlcekDegisti(GameUIRoot kok)
        {
            if (kok != _kok) return;
            foreach (Takim t in _takim)
            {
                if (t == null) continue;
                Takim x = t;
                try
                {
                    Kucuk(() => { x.Kalp.UpdateScale(); x.Bos.UpdateScale(); x.Silah.UpdateScale(); x.Esya.UpdateScale(); });
                    t.SilahAdi.TextScale = KucukOlcek;
                    t.EsyaAdi.TextScale = KucukOlcek;
                }
                catch (Exception e) { Hata("scaling", e); }
            }
        }

        // ---------- Player names (in the game's own font) ----------

        // 0-3: under the character's feet, 4-7: at the end of the blank row.
        private static readonly dfLabel[] _ad = new dfLabel[2 * Oyuncular.EnFazla];

        private static dfLabel AdEtiketi(int i)
        {
            if (_ad[i]) return _ad[i];
            int id = i % Oyuncular.EnFazla;
            // The gun name's font: the warning label's is drawn much larger.
            dfLabel l = _kok.Manager.AddPrefab(_kok.gunNameLabels[0].gameObject).GetComponent<dfLabel>();
            l.name = "Name P" + (id + 1) + (i == id ? "" : " panel");
            var izle = l.GetComponent<dfFollowObject>();
            if (izle) izle.enabled = false;
            l.IsLocalized = false;
            l.AutoSize = true;
            l.Opacity = 1f;
            l.Outline = true;
            l.OutlineColor = Color.black;
            l.OutlineSize = 1;
            l.Text = "P" + (id + 1);
            l.Color = Oyuncular.Renkler[id];
            l.IsVisible = false;
            l.SendToBack();
            _ad[i] = l;
            return l;
        }

        /// <summary>Called after the camera's frame so the label doesn't lag behind the character.</summary>
        private static void Adlar()
        {
            GameManager gm = GameManager.Instance;
            bool genel = Oyuncular.CoopAcik && !gm.IsPaused && !gm.IsLoadingLevel && !GameManager.IsBossIntro
                && gm.MainCameraController != null && !(Minimap.HasInstance && Minimap.Instance.IsFullscreen);
            bool zindan = genel && _kok.IsCoreUIVisible() && gm.CurrentLevelOverrideState != GameManager.LevelOverrideState.FOYER;
            for (int id = 0; id < Oyuncular.EnFazla; id++)
            {
                PlayerController p = genel ? Oyuncular.Bul(id) : null;
                bool var = Oyuncular.Yasiyor(p) && p.specRigidbody != null && p.IsVisible;
                dfLabel l = AdEtiketi(id);
                l.IsVisible = var;
                if (var)
                {
                    l.transform.localScale = Vector3.one / GameUIRoot.GameUIScalar;
                    l.TextScale = KucukOlcek;
                    Vector2 ayak = p.specRigidbody.UnitBottomCenter + new Vector2(0f, -0.15f);
                    Ortala(l, dfFollowObject.ConvertWorldSpaces(ayak, gm.MainCameraController.Camera, _kok.Manager.RenderCamera), true);
                    AyriDur(l, id);
                }

                l = AdEtiketi(id + Oyuncular.EnFazla);
                bool panel = var && zindan && (id < 2 || (_takim[id] != null && _takim[id].Gorunur));
                l.IsVisible = panel;
                if (!panel) continue;
                GameUIBlankController bos = id < 2 ? _kok.blankControllers[id] : _takim[id].Bos;
                bool sol = id % 2 == 0;
                Vector3[] k = bos.Panel.GetCorners();
                float x = sol ? k[0].x : k[1].x, y = (k[0].y + k[2].y) / 2f;
                foreach (dfSprite m in bos.extantBlanks)
                {
                    if (!m || !m.IsVisible) continue;
                    k = m.GetCorners();
                    x = sol ? Mathf.Max(x, k[1].x) : Mathf.Min(x, k[0].x);
                    y = (k[0].y + k[2].y) / 2f;
                }
                l.transform.localScale = Vector3.one / GameUIRoot.GameUIScalar;
                l.TextScale = KucukOlcek;
                k = l.GetCorners();
                float yari = (k[1].x - k[0].x) / 2f + 5f * _kok.PixelsToUnits();
                Ortala(l, new Vector3(x + (sol ? yari : -yari), y, 0f), false);
            }
        }

        /// <summary>When characters overlap, a name moves below the names before it.</summary>
        private static void AyriDur(dfLabel l, int id)
        {
            for (int tur = 0; tur < id; tur++)
            {
                bool kaydi = false;
                for (int i = 0; i < id; i++)
                {
                    if (!_ad[i] || !_ad[i].IsVisible) continue;
                    Vector3[] a = l.GetCorners(), b = _ad[i].GetCorners();
                    if (a[0].x >= b[1].x || a[1].x <= b[0].x || a[0].y <= b[2].y || a[2].y >= b[0].y) continue;
                    l.transform.position += new Vector3(0f, b[2].y - a[0].y - _kok.PixelsToUnits(), 0f);
                    kaydi = true;
                }
                if (!kaydi) return;
            }
        }

        private static void Ortala(dfLabel l, Vector3 yer, bool ustten)
        {
            Vector3[] k = l.GetCorners();
            l.transform.position += new Vector3(yer.x - (k[0].x + k[1].x) / 2f, yer.y - (ustten ? k[0].y : (k[0].y + k[2].y) / 2f), 0f);
        }

        /// <summary>In co-op the minimap sits below player 2; if player 4 has a panel, it goes below that too.</summary>
        internal static float HaritaKayma()
        {
            const float oyun = 0.0875f;
            Takim t = _takim[3];
            if (!_kok || _kok != GameUIRoot.Instance || t == null) return oyun;
            // The panel hides briefly while the gun menu is open; keep the minimap from jumping.
            if (!t.Gorunur && !(MenudeKim >= 0 && Oyuncular.Yasiyor(Oyuncular.Bul(3)))) return oyun;
            float fark = t.Bos.Panel.GetScreenRect().yMax - _kok.blankControllers[1].Panel.GetScreenRect().yMax;
            return oyun + Mathf.Clamp(fark / Screen.height + 0.025f, 0f, 0.35f);
        }
    }
}
