using System;
using System.Collections.Generic;
using InControl;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>
    /// Character selection screen. Drawn with parts of the game's own selection card: same font, same portraits
    /// (facecard), same starting item pictures. Sizes are in game pixels, converted to the screen with _o.
    /// </summary>
    internal static class SecimEkrani
    {
        private const int KartEn = 108, KartBoy = 118, Ara = 6, En = 4 * KartEn + 3 * Ara;
        private const string Dolgu = "chamber_flash_letter_001";
        private static readonly Color32 Soluk = new Color32(85, 85, 95, 255);
        private static readonly Color32 Gri = new Color32(150, 150, 150, 255);

        private class Kart { public GameObject Portre; public dfPanel Esyalar; public string AdAnahtari; public dfFontBase Yazi; public dfAtlas Atlas; }
        private static readonly Dictionary<string, Kart> _kart = new Dictionary<string, Kart>();
        private static readonly List<FoyerCharacterSelectFlag> _bayrak = new List<FoyerCharacterSelectFlag>();

        private static dfPanel _pano;
        private static string _durum;
        private static float _o;
        private static float _sonHata = -10f;
        /// <summary>A part that couldn't be drawn during setup (for the self-test).</summary>
        internal static string Eksik = "";
        internal static bool Gorunur { get { return _pano && _pano.IsVisible; } }

        /// <summary>Keeps the Foyer's cards from being unloaded in another scene.</summary>
        internal static void KartlariTopla()
        {
            _bayrak.Clear();
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(FoyerCharacterSelectFlag)))
            {
                var f = (FoyerCharacterSelectFlag)o;
                if (!f) continue;
                if (f.gameObject.scene.IsValid()) _bayrak.Add(f);
                if (!f.OverheadElement || string.IsNullOrEmpty(f.CharacterPrefabPath)) continue;
                string yol = f.CharacterPrefabPath.Substring(f.CharacterPrefabPath.LastIndexOf('/') + 1);
                if (_kart.ContainsKey(yol) && _kart[yol].Portre) continue;
                var bilgi = f.OverheadElement.GetComponent<FoyerInfoPanelController>();
                var yuz = f.OverheadElement.GetComponentInChildren<CharacterSelectFacecardIdleDoer>(true);
                Transform ad = bilgi && bilgi.textPanel ? bilgi.textPanel.transform.Find("NameLabel") : null;
                if (!yuz || !ad) continue;
                var l = ad.GetComponent<dfLabel>();
                _kart[yol] = new Kart { Portre = yuz.gameObject, Esyalar = bilgi.itemsPanel, AdAnahtari = l.Text, Yazi = l.Font, Atlas = l.Atlas };
            }
        }

        internal static void Guncelle()
        {
            try
            {
                GameManager gm = GameManager.HasInstance ? GameManager.Instance : null;
                bool acik = gm != null && Secim.Secen >= 0 && !gm.IsLoadingLevel && !gm.IsPaused && Oyuncular.CoopAcik && GameUIRoot.Instance
                    && !(Minimap.HasInstance && Minimap.Instance.IsFullscreen)
                    && !(AmmonomiconController.HasInstance && AmmonomiconController.Instance.IsOpen);
                if (!acik) { Kapat(); return; }
                if (_durum == null || _bayrak.Count == 0 && gm.IsFoyer) KartlariTopla();
                // Don't leave the Foyer's own character card under our screen.
                foreach (FoyerCharacterSelectFlag f in _bayrak) if (f) f.ClearOverheadElement();

                string d = Durum();
                if (d == _durum && _pano) return;
                Kapat();
                _durum = d;
                Kur();
            }
            catch (Exception e)
            {
                if (Time.realtimeSinceStartup - _sonHata < 5f) return;
                _sonHata = Time.realtimeSinceStartup;
                Eklenti.Gunluk.LogError("Selection screen: " + e);
            }
        }

        private static void Kapat()
        {
            _durum = null;
            if (!_pano) return;
            _pano.IsVisible = false;
            _pano.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(_pano.gameObject);
            _pano = null;
        }

        private static string Durum()
        {
            string s = Screen.width + "x" + Screen.height + "|" + Secim.Secen + "|" + Secim.SecilenYol + "|" + Secim.Uyari + "|" + (Cihazlar.Sahip(Secim.Secen) != null) + "|" + GameManager.Instance.IsFoyer;
            for (int id = 0; id < Oyuncular.EnFazla; id++) s += "|" + Oyuncular.Yol(id) + Secim.Bekliyor(id);
            return s;
        }

        // ---------- Drawing ----------

        private static dfAtlas _atlas;
        private static dfFontBase _yazi;

        private static void Kur()
        {
            Eksik = "";
            GameUIRoot kok = GameUIRoot.Instance;
            dfLabel ornek = kok.gunNameLabels[0];
            _atlas = ornek.Atlas;
            _yazi = ornek.Font;
            foreach (Kart k in _kart.Values) { if (k.Yazi) _yazi = k.Yazi; if (k.Atlas) _atlas = k.Atlas; break; }

            Vector2 ekran = kok.Manager.GetScreenSize();
            _o = Mathf.Max(1f, Mathf.Floor(Mathf.Min(ekran.x / 480f, ekran.y / 270f)));
            bool foyer = GameManager.Instance.IsFoyer;
            int boy = 18 + KartBoy + (foyer ? 4 + 46 : 0) + 4 + 16;

            _pano = kok.Manager.AddControl<dfPanel>();
            _pano.name = "Coop4 selection";
            _pano.Atlas = _atlas;
            _pano.Size = new Vector2(En, boy) * _o;
            _pano.RelativePosition = new Vector3(Mathf.Floor((ekran.x - En * _o) / 2f), Mathf.Floor((ekran.y - boy * _o) / 2f), 0f);
            _pano.BringToFront();

            int secen = Secim.Secen;
            Zemin(0, 0, En, 15, Color.black);
            Yaz("PLAYER " + (secen + 1) + "  -  CHOOSE YOUR GUNGEONEER", 0, 1, En, Oyuncular.Renkler[secen]);
            for (int id = 0; id < Oyuncular.EnFazla; id++) Oyuncu(id, id * (KartEn + Ara), 18);
            int y = 18 + KartBoy + 4;
            if (foyer) { Kadro(y); y += 50; }

            Zemin(0, y, En, 16, Color.black);
            if (Secim.Uyari.Length > 0) Yaz(Secim.Uyari, 0, y + 1, En, new Color32(255, 90, 80, 255));
            else if (Cihazlar.Sahip(secen) != null)
                Yaz(Tus(secen, InputControlType.DPadLeft) + Tus(secen, InputControlType.DPadRight) + " CHANGE      " + Tus(secen, InputControlType.Action1)
                    + " SELECT      " + Tus(secen, InputControlType.Action2) + (secen == 1 ? " KEEP CULTIST" : " LEAVE"), 0, y + 1, En, Color.white);
            else Yaz("ARROWS: CHANGE      ENTER: SELECT      BACKSPACE: " + (secen == 1 ? "KEEP CULTIST" : "LEAVE"), 0, y + 1, En, Color.white);
        }

        private static string Tus(int id, InputControlType t) { return UIControllerButtonHelper.GetUnifiedControllerButtonTag(t, BraveInput.GetCurrentSymbology(id)); }

        private static void Oyuncu(int id, int x, int y)
        {
            bool secen = id == Secim.Secen, bekler = !secen && Secim.Bekliyor(id);
            string yol = secen ? Secim.SecilenYol : bekler ? null : Oyuncular.Yol(id);
            Color32 renk = Oyuncular.Renkler[id];
            int kenar = secen ? 2 : 1;
            Zemin(x, y, KartEn, KartBoy, secen ? renk : new Color32(70, 70, 80, 255));
            Zemin(x + kenar, y + kenar, KartEn - 2 * kenar, KartBoy - 2 * kenar, Color.black);
            Yaz("PLAYER " + (id + 1), x, y + 3, KartEn, yol == null ? Gri : renk);
            if (yol == null)
            {
                if (bekler) { Yaz("WAITING", x, y + 48, KartEn, Gri); return; }
                Yaz("PRESS", x, y + 32, KartEn, Gri);
                // The game's START icon is dark; it sits on a light button so it shows on black.
                Zemin(x + KartEn / 2 - 9, y + 48, 18, 14, new Color32(200, 200, 205, 255));
                Yaz(Tus(id, InputControlType.Start), x, y + 48, KartEn, Color.white);
                Yaz("TO JOIN", x, y + 64, KartEn, Gri);
                return;
            }
            int sahip = secen ? Secim.Sahibi(yol) : -1;
            bool soluk = sahip >= 0;
            Portre(yol, x + KartEn / 2, y + 17, soluk);
            if (secen)
            {
                Yaz("<", x + 4, y + 32, 14, Color.white);
                Yaz(">", x + KartEn - 18, y + 32, 14, Color.white);
            }
            Yaz(Ad(yol), x, y + 61, KartEn, soluk ? Soluk : (Color32)Color.white);
            Esyalar(yol, x + KartEn / 2, y + 88, soluk);
            if (soluk) Yaz("TAKEN BY P" + (sahip + 1), x, y + 102, KartEn, new Color32(255, 90, 80, 255));
            else if (secen) Yaz("CHOOSING", x, y + 102, KartEn, renk);
            else Yaz("READY", x, y + 102, KartEn, new Color32(120, 230, 110, 255));
        }

        /// <summary>The strip at the bottom: every unlocked character; taken ones are faded, the current one is framed.</summary>
        private static void Kadro(int y)
        {
            List<string> hepsi = Secim.Yollar();
            Zemin(0, y, En, 46, Color.black);
            int adim = Mathf.Min(48, En / Mathf.Max(1, hepsi.Count)), bas = (En - adim * hepsi.Count) / 2;
            for (int i = 0; i < hepsi.Count; i++)
            {
                int x = bas + i * adim;
                if (hepsi[i] == Secim.SecilenYol)
                {
                    Zemin(x + adim / 2 - 21, y + 1, 42, 44, Oyuncular.Renkler[Secim.Secen]);
                    Zemin(x + adim / 2 - 20, y + 2, 40, 42, Color.black);
                }
                Portre(hepsi[i], x + adim / 2, y + 2, Secim.Sahibi(hepsi[i]) >= 0);
            }
        }

        private static string Ad(string yol)
        {
            Kart k;
            if (_kart.TryGetValue(yol, out k) && !string.IsNullOrEmpty(k.AdAnahtari))
            {
                string s = GameUIRoot.Instance.gunNameLabels[0].ForceGetLocalizedValue(k.AdAnahtari);
                if (!string.IsNullOrEmpty(s) && !s.StartsWith("#")) return s;
            }
            return "The " + Secim.AdBul(yol);
        }

        private static void Zemin(float x, float y, float en, float boy, Color32 renk)
        {
            var s = _pano.AddControl<dfSprite>();
            s.Atlas = _atlas;
            s.SpriteName = Dolgu;
            s.Color = renk;
            s.Size = new Vector2(en, boy) * _o;
            s.RelativePosition = new Vector3(x, y, 0f) * _o;
            s.IsInteractive = false;
        }

        private static void Yaz(string metin, float x, float y, float en, Color32 renk)
        {
            var l = _pano.AddControl<dfLabel>();
            l.Atlas = _atlas;
            l.Font = _yazi;
            l.AutoSize = false;
            l.IsLocalized = false;
            l.ProcessMarkup = true;
            l.ColorizeSymbols = false;
            l.TextScale = _o;
            l.TextAlignment = TextAlignment.Center;
            l.VerticalAlignment = dfVerticalAlignment.Middle;
            l.Color = renk;
            l.Size = new Vector2(en, 14f) * _o;
            l.RelativePosition = new Vector3(x, y, 0f) * _o;
            l.IsInteractive = false;
            l.Text = metin;
        }

        /// <summary>A position in game pixels from the card's top left, in UI world space.</summary>
        private static Vector3 Dunya(float x, float y)
        {
            float b = _o * _pano.PixelsToUnits();
            return _pano.GetCorners()[0] + new Vector3(x * b, -y * b, 0f);
        }

        /// <summary>The game's own portrait. (x: centre, y: top edge.)</summary>
        private static void Portre(string yol, float x, float y, bool soluk)
        {
            Kart k;
            bool cultist = yol == "PlayerCoopCultist";
            // The Cultist has no card in the Foyer, but the portrait is in the same sprite collection.
            if (!_kart.TryGetValue(cultist ? "PlayerMarine" : yol, out k) || !k.Portre) { Eksik += yol + " portrait; "; return; }
            var go = (GameObject)UnityEngine.Object.Instantiate(k.Portre);
            go.transform.parent = _pano.transform;
            var yuz = go.GetComponent<CharacterSelectFacecardIdleDoer>();
            string klip = cultist ? "cultist_facecard_idle" : string.IsNullOrEmpty(yuz.coreIdleAnimation) ? yuz.appearAnimation : yuz.coreIdleAnimation;
            yuz.enabled = false;
            tk2dSpriteAnimator oynat = go.GetComponent<tk2dSpriteAnimator>();
            // Otherwise it starts its own intro animation on the next frame.
            oynat.playAutomatically = false;
            tk2dSpriteAnimationClip c = oynat.GetClipByName(klip);
            if (c == null) { Eksik += klip + "; "; }
            else { oynat.Play(c); oynat.Sprite.SetSprite(c.frames[0].spriteCollection, c.frames[0].spriteId); }
            Yerlestir(go, oynat.Sprite, x, y, true, soluk);
        }

        private static void Yerlestir(GameObject go, tk2dBaseSprite s, float x, float y, bool ustten, bool soluk)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _pano.gameObject.layer;
            s.ignoresTiltworldDepth = true;
            float olcek = 16f * _o * _pano.PixelsToUnits();
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * olcek;
            Bounds b = s.GetUntrimmedBounds();
            Vector3 yer = Dunya(x, y) - new Vector3(b.center.x, ustten ? b.max.y : b.center.y, 0f) * olcek;
            go.transform.position = new Vector3(yer.x, yer.y, _pano.transform.position.z);
            s.SortingOrder = 5;
            if (soluk) s.color = new Color(0.28f, 0.28f, 0.33f, 1f);
            Renderer r = s.renderer;
            if (r) r.enabled = true;
        }

        /// <summary>The starting item pictures from the game's card, side by side and centred. (x, y: centre.)</summary>
        private static void Esyalar(string yol, float x, float y, bool soluk)
        {
            Kart k;
            if (_kart.TryGetValue(yol, out k) && k.Esyalar)
            {
                var l = new List<dfSprite>(k.Esyalar.GetComponentsInChildren<dfSprite>(true));
                l.Sort((a, b) => a.transform.localPosition.x.CompareTo(b.transform.localPosition.x));
                // The card pictures are measured at 3x.
                float en = -4f;
                foreach (dfSprite s in l) en += s.Size.x / 3f + 4f;
                float sol = Mathf.Floor(x - en / 2f);
                foreach (dfSprite s in l)
                {
                    var r = _pano.AddControl<dfSprite>();
                    r.Atlas = s.Atlas;
                    r.SpriteName = s.SpriteName;
                    r.Size = s.Size / 3f * _o;
                    r.RelativePosition = new Vector3(sol, Mathf.Floor(y - s.Size.y / 6f), 0f) * _o;
                    r.Color = soluk ? Soluk : (Color32)Color.white;
                    r.IsInteractive = false;
                    sol += s.Size.x / 3f + 4f;
                }
                return;
            }
            // The Cultist has no card, so use the items' own sprites.
            var go = BraveResources.Load(yol) as GameObject;
            Kart ornek;
            if (!go || !_kart.TryGetValue("PlayerMarine", out ornek) || !ornek.Portre) { Eksik += yol + " items; "; return; }
            PlayerController p = go.GetComponent<PlayerController>();
            var no = new List<int>(p.startingGunIds);
            no.AddRange(p.startingActiveItemIds);
            no.AddRange(p.startingPassiveItemIds);
            var resim = new List<tk2dBaseSprite>();
            float top = -4f;
            foreach (int i in no)
            {
                PickupObject e = PickupObjectDatabase.GetById(i);
                tk2dBaseSprite s = e ? e.GetComponent<tk2dBaseSprite>() : null;
                if (!s || s.Collection == null) continue;
                resim.Add(s);
                top += s.GetUntrimmedBounds().size.x * 16f + 4f;
            }
            float bas = x - top / 2f;
            foreach (tk2dBaseSprite s in resim)
            {
                float en = s.GetUntrimmedBounds().size.x * 16f;
                var g = new GameObject("item");
                g.transform.parent = _pano.transform;
                tk2dSprite y2 = tk2dSprite.AddComponent(g, s.Collection, s.spriteId);
                y2.usesOverrideMaterial = true;
                y2.renderer.material.shader = ornek.Portre.GetComponent<Renderer>().sharedMaterial.shader;
                Yerlestir(g, y2, bas + en / 2f, y, false, soluk);
                bas += en + 4f;
            }
        }
    }
}
