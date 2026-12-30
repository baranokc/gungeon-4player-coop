using System.Collections.Generic;
using InControl;
using UnityEngine;

namespace DortluYerel
{
    /// <summary>Karakter secimi: sira kimdeyse yalniz o secer, onaylayinca sira digerine gecer.</summary>
    internal static class Secim
    {
        private const string Kilit = "dortlu: karakter seciyor";

        private class Aday
        {
            public string Yol;
            public string Ad;
        }

        private static readonly Aday[] _bilinen =
        {
            new Aday { Yol = "PlayerCoopCultist", Ad = "Cultist" },
            new Aday { Yol = "PlayerMarine", Ad = "Marine" },
            new Aday { Yol = "PlayerRogue", Ad = "Pilot" },
            new Aday { Yol = "PlayerConvict", Ad = "Convict" },
            new Aday { Yol = "PlayerGuide", Ad = "Hunter" },
            new Aday { Yol = "PlayerBullet", Ad = "Bullet" },
            new Aday { Yol = "PlayerRobot", Ad = "Robot" },
            new Aday { Yol = "PlayerEevee", Ad = "Paradox" },
            new Aday { Yol = "PlayerGunslinger", Ad = "Gunslinger" }
        };

        private static readonly List<int> _sira = new List<int>();
        private static List<Aday> _acik;
        private static int _imlec;
        private static bool _ikinciSecti;
        private static bool _foyerdeydi;

        internal static string Uyari = "";

        internal static int Secen { get { return _sira.Count > 0 ? _sira[0] : -1; } }
        internal static bool Bekliyor(int id) { return _sira.Contains(id); }
        internal static string SecilenYol { get { List<Aday> l = Hepsi(); return l.Count == 0 ? "" : l[_imlec % l.Count].Yol; } }

        internal static List<string> Yollar()
        {
            var l = new List<string>();
            foreach (Aday a in Hepsi()) l.Add(a.Yol);
            return l;
        }

        internal static string AdBul(string yol)
        {
            foreach (Aday a in _bilinen) if (a.Yol == yol) return a.Ad;
            return yol;
        }

        /// <summary>Bu karakteri almis olan baska oyuncu, yoksa -1.</summary>
        internal static int Sahibi(string yol)
        {
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
                if (p && p.PlayerIDX != Secen && Oyuncular.Yol(p.PlayerIDX) == yol) return p.PlayerIDX;
            return -1;
        }

        /// <summary>Imlec, alinmamis ilk karakterden baslar.</summary>
        private static void IlkBos()
        {
            _imlec = 0;
            List<Aday> l = Hepsi();
            while (_imlec < l.Count - 1 && Sahibi(l[_imlec].Yol) >= 0) _imlec++;
        }

        internal static void Ekle(int id)
        {
            if (_sira.Contains(id)) return;
            _sira.Add(id);
            if (_sira.Count == 1) IlkBos();
            Eklenti.Gunluk.LogInfo("Oyuncu " + (id + 1) + " karakter secimi sirasina girdi (" + _sira.Count + ".).");
        }

        internal static void Sifirla()
        {
            _sira.Clear();
            _ikinciSecti = false;
            Uyari = "";
        }

        internal static void Guncelle()
        {
            GameManager gm = GameManager.Instance;
            if (gm.IsLoadingLevel || gm.IsPaused) return;

            bool foyer = gm.IsFoyer;
            if (foyer != _foyerdeydi) { _foyerdeydi = foyer; if (foyer) _acik = null; }

            PlayerController ikinci = Oyuncular.Bul(1);
            if (foyer && ikinci != null && !_ikinciSecti && !_sira.Contains(1)) Ekle(1);
            if (_sira.Contains(1))
            {
                if (ikinci == null) { _sira.Remove(1); IlkBos(); }
                // Secmeden zindana girildiyse Cultist kalir; tuslari kilitli kalmasin.
                else if (!foyer) { ikinci.ClearInputOverride(Kilit); _ikinciSecti = true; _sira.Remove(1); IlkBos(); }
                else if (!ikinci.IsInputOverridden) ikinci.SetInputOverride(Kilit);
            }
            if (_sira.Count == 0) return;

            int id = _sira[0];
            InputDevice d = Cihazlar.Sahip(id);
            // Klavye okları her zaman gecerli: kontrolcusuz denemede ve takilan birine yardimda ise yarar.
            bool sol = Input.GetKeyDown(KeyCode.LeftArrow), sag = Input.GetKeyDown(KeyCode.RightArrow);
            bool tamam = Input.GetKeyDown(KeyCode.Return), vazgec = Input.GetKeyDown(KeyCode.Backspace);
            if (d != null)
            {
                sol |= d.DPadLeft.WasPressed || d.LeftStickLeft.WasPressed;
                sag |= d.DPadRight.WasPressed || d.LeftStickRight.WasPressed;
                // Birakista: basis, dogan karakterin ilk hareketi sayilmasin.
                tamam |= d.Action1.WasReleased;
                vazgec |= d.Action2.WasReleased;
            }

            List<Aday> liste = Hepsi();
            if (liste.Count == 0) return;
            _imlec %= liste.Count;
            if (sol) { _imlec = (_imlec + liste.Count - 1) % liste.Count; Uyari = ""; }
            if (sag) { _imlec = (_imlec + 1) % liste.Count; Uyari = ""; }
            if (vazgec) Vazgec();
            else if (tamam) Onayla(id, liste[_imlec]);
        }

        private static void Onayla(int id, Aday a)
        {
            int sahip = Sahibi(a.Yol);
            string engel = sahip >= 0 ? "ALREADY TAKEN BY PLAYER " + (sahip + 1)
                : id == 1 ? Oyuncular.IkinciyiDegistir(a.Yol) : Oyuncular.Katil(id, a.Yol);
            if (engel != null) { Uyari = engel; return; }
            Eklenti.Gunluk.LogInfo("Oyuncu " + (id + 1) + " secti: " + a.Ad);
            Bitir(id);
        }

        /// <summary>2. oyuncu vazgecerse Cultist kalir; 3. ve 4. siradan cikar.</summary>
        internal static void Vazgec()
        {
            if (_sira.Count == 0) return;
            int id = _sira[0];
            if (id >= 2) Cihazlar.Birak(id);
            Bitir(id);
        }

        private static void Bitir(int id)
        {
            _sira.Remove(id);
            IlkBos();
            Uyari = "";
            if (id != 1) return;
            _ikinciSecti = true;
            PlayerController p = Oyuncular.Bul(1);
            if (p != null) p.ClearInputOverride(Kilit);
        }

        /// <summary>Kayitta (ya da ayarla) acik butun karakterler; alinmis olanlar da listededir, secilemez.</summary>
        private static List<Aday> Hepsi()
        {
            if (_acik == null) _acik = AcikOlanlar();
            return _acik;
        }

        private static List<Aday> AcikOlanlar()
        {
            var yollar = new List<string>();
            foreach (Object o in Resources.FindObjectsOfTypeAll(typeof(FoyerCharacterSelectFlag)))
            {
                var f = (FoyerCharacterSelectFlag)o;
                // Kaliplari degil, Foyer'de duranlari say. Kilitliyse oyunun kendi kosulu saglanmaz.
                if (!f || !f.gameObject.scene.IsValid() || f.IsCoopCharacter || !f.PrerequisitesFulfilled()) continue;
                yollar.Add(f.CharacterPrefabPath);
            }
            var acik = new List<Aday>();
            var kilitli = new List<string>();
            for (int i = 0; i < _bilinen.Length; i++)
            {
                bool ac = i < 5;
                foreach (string y in yollar)
                    if (y != null && (y == _bilinen[i].Yol || y.EndsWith("/" + _bilinen[i].Yol))) ac = true;
                if (ac) acik.Add(_bilinen[i]); else kilitli.Add(_bilinen[i].Ad);
            }
            Eklenti.Gunluk.LogInfo("Secilebilir karakter: " + acik.Count
                + (kilitli.Count > 0 ? ", kayitta kilitli: " + string.Join(", ", kilitli.ToArray()) : ""));
            return acik;
        }
    }
}
