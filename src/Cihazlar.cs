using System.Collections.Generic;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace DortluYerel
{
    /// <summary>Hangi oyuncu hangi kontrolcuyu kullaniyor. Oyunun ikili eslemesinin yerine gecer (yalniz co-op'ta).</summary>
    internal static class Cihazlar
    {
        private static readonly InputDevice[] _yuva = new InputDevice[Oyuncular.EnFazla];

        internal static readonly AccessTools.FieldRef<BraveInput, GungeonActions> Eylemler =
            AccessTools.FieldRefAccess<BraveInput, GungeonActions>("m_activeGungeonActions");
        internal static readonly AccessTools.FieldRef<BraveInput, int> OyuncuNo =
            AccessTools.FieldRefAccess<BraveInput, int>("m_playerID");

        // Otomatik ayarda (-1): 1. oyuncu co-op'a neyle girdiyse onunla surer.
        private static bool _p1Kol;
        private static bool _coopHazir;
        private static InputDevice _sonKol;

        private static bool Otomatik { get { return Eklenti.KlavyeOyuncusu.Value < 0; } }
        internal static int KlavyeKimde { get { return Otomatik ? (_p1Kol ? -1 : 0) : Eklenti.KlavyeOyuncusu.Value - 1; } }

        /// <summary>Co-op disinda her karede: 1. oyuncu en son klavyeye mi, hangi kontrolcuye mi dokundu.</summary>
        internal static void TekKisiIzle()
        {
            if (Oyuncular.CoopTuru) return;
            if (_coopHazir)
            {
                _coopHazir = false;
                _p1Kol = false;
                for (int id = 0; id < _yuva.Length; id++) if (!(_yuva[id] is SanalCihaz)) _yuva[id] = null;
            }
            if (!BraveInput.HasInstanceForPlayer(0)) return;
            GungeonActions e = Eylemler(BraveInput.GetInstanceForPlayer(0));
            if (e == null) return;
            if (e.LastInputType == BindingSourceType.DeviceBindingSource)
            {
                InputDevice d = InputManager.ActiveDevice;
                if (Bagli(d) && !(d is SanalCihaz)) _sonKol = d;
            }
            else if (e.LastInputType != BindingSourceType.None) _sonKol = null;
        }

        /// <summary>Co-op'un ilk karesi. Tek kontrolcu varsa oyunun kendi kurali kalir: o 2. oyuncunun, klavye 1.'nin.</summary>
        private static void CoopBasladi()
        {
            _coopHazir = true;
            if (!Otomatik) return;
            int adet = 0;
            for (int i = 0; i < InputManager.Devices.Count; i++) if (!(InputManager.Devices[i] is SanalCihaz)) adet++;
            if (adet >= 2 && _sonKol != null && Bagli(_sonKol)) BirinciyeVer(_sonKol);
            else Eklenti.Gunluk.LogInfo("Oyuncu 1 klavye/farede (" + adet + " kontrolcu bagli). Bostaki kontrolcude BACK/SELECT: 1. oyuncu ona gecer.");
        }

        /// <summary>1. oyuncu klavyeyi birakip bu kontrolcuye gecer.</summary>
        private static void BirinciyeVer(InputDevice d)
        {
            _p1Kol = true;
            for (int id = 1; id < _yuva.Length; id++) if (_yuva[id] == d) _yuva[id] = null;
            Ver(0, d);
        }

        internal static void KlavyeyeDon()
        {
            _p1Kol = false;
            _yuva[0] = null;
            Eklenti.Gunluk.LogInfo("Oyuncu 1 klavye/fareye dondu.");
            EylemleriYenile();
        }

        private static bool KlavyeyeDokundu()
        {
            return Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.A)
                || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.Space);
        }

        private static bool Birakildi(InputDevice d, params InputControlType[] tuslar)
        {
            foreach (InputControlType t in tuslar) if (d.GetControl(t).WasReleased) return true;
            return false;
        }

        internal static InputDevice Sahip(int id)
        {
            return id >= 0 && id < _yuva.Length && id != KlavyeKimde ? _yuva[id] : null;
        }

        internal static string Ad(InputDevice d)
        {
            if (d == null) return "yok";
            var x = d as XInputDevice;
            return d.Name + (x != null ? " (XInput " + x.DeviceIndex + ")" : "") + (d.IsKnown ? "" : " [taninmiyor]");
        }

        private static bool Bagli(InputDevice d)
        {
            for (int i = 0; i < InputManager.Devices.Count; i++)
                if (InputManager.Devices[i] == d) return true;
            return false;
        }

        private static bool Sahipli(InputDevice d)
        {
            for (int i = 0; i < _yuva.Length; i++)
                if (_yuva[i] == d) return true;
            return false;
        }

        /// <summary>Oyunda olan ama kontrolcusu olmayan ilk oyuncu, yoksa -1.</summary>
        private static int BosOyuncu(out int adet)
        {
            int ilk = -1;
            adet = 0;
            for (int id = 0; id < _yuva.Length; id++)
            {
                if (id == KlavyeKimde || _yuva[id] != null
                    || (Oyuncular.Bul(id) == null && !Secim.Bekliyor(id))) continue;
                adet++;
                if (ilk < 0) ilk = id;
            }
            return ilk;
        }

        internal static void Guncelle()
        {
            if (!_coopHazir) CoopBasladi();
            // Kontrolcusu kopan 1. oyuncu klavyeye uzanirsa oyunsuz kalmasin.
            if (Otomatik && _p1Kol && _yuva[0] == null && KlavyeyeDokundu()) KlavyeyeDon();

            bool degisti = false;
            for (int id = 0; id < _yuva.Length; id++)
            {
                if (_yuva[id] == null) continue;
                bool kopuk = !Bagli(_yuva[id]);
                if (!kopuk && id != KlavyeKimde) continue;
                Eklenti.Gunluk.LogInfo("Oyuncu " + (id + 1) + " kontrolcuyu birakti" + (kopuk ? " (baglanti koptu)." : "."));
                _yuva[id] = null;
                degisti = true;
            }

            var bostakiler = new List<InputDevice>();
            for (int i = 0; i < InputManager.Devices.Count; i++)
                if (!Sahipli(InputManager.Devices[i]) && !(InputManager.Devices[i] is SanalCihaz)) bostakiler.Add(InputManager.Devices[i]);

            int adet;
            int bos = BosOyuncu(out adet);
            if (adet == 1 && bostakiler.Count == 1)
            {
                Ver(bos, bostakiler[0]);
                return;
            }

            foreach (InputDevice d in bostakiler)
            {
                // Basista degil birakista: yoksa yeni oyuncunun ilk karesinde START oyunu duraklatir.
                bool start = d.GetControl(InputControlType.Command).WasReleased
                    || d.GetControl(InputControlType.Start).WasReleased;
                bool a = d.Action1.WasReleased;
                bool klavyede = Otomatik && KlavyeKimde == 0 && Sanal.Yonetilen < 0;
                if (klavyede && Birakildi(d, InputControlType.Back, InputControlType.Select, InputControlType.View,
                    InputControlType.Share, InputControlType.Minus)) { BirinciyeVer(d); return; }
                if (!start && !a) continue;
                bos = BosOyuncu(out adet);
                if (bos >= 0) { Ver(bos, d); return; }
                int yeni = start ? Oyuncular.BosNumara() : -1;
                if (yeni >= 0) { Ver(yeni, d); Secim.Ekle(yeni); return; }
                // Dort kisi de iceride ve 1. oyuncu klavyede: bu kontrolcu ancak onundur.
                if (start && klavyede) { BirinciyeVer(d); return; }
            }

            if (degisti) EylemleriYenile();
        }

        internal static void Birak(int id)
        {
            if (_yuva[id] == null) return;
            _yuva[id] = null;
            EylemleriYenile();
        }

        internal static void Ver(int id, InputDevice d)
        {
            _yuva[id] = d;
            Eklenti.Gunluk.LogInfo("Oyuncu " + (id + 1) + " <- " + Ad(d));
            EylemleriYenile();
        }

        /// <summary>Deneme icin (F9): kontrolculeri bir sonraki oyuncuya kaydirir; tek kontrolcuyle herkes denenebilir.</summary>
        internal static void Kaydir()
        {
            var sira = new List<int>();
            for (int id = 0; id < _yuva.Length; id++)
                if (id != KlavyeKimde && Oyuncular.Bul(id) != null) sira.Add(id);
            if (sira.Count < 2) return;
            InputDevice son = _yuva[sira[sira.Count - 1]];
            for (int i = sira.Count - 1; i > 0; i--) _yuva[sira[i]] = _yuva[sira[i - 1]];
            _yuva[sira[0]] = son;
            foreach (int id in sira) Eklenti.Gunluk.LogInfo("F9: Oyuncu " + (id + 1) + " <- " + Ad(_yuva[id]));
            EylemleriYenile();
        }

        internal static void EylemleriYenile()
        {
            if (!BraveInput.HasInstanceForPlayer(0)) return;
            for (int id = 0; id < _yuva.Length; id++)
            {
                if (!BraveInput.HasInstanceForPlayer(id)) continue;
                BraveInput b = BraveInput.GetInstanceForPlayer(id);
                if (Eylemler(b) != null) Eylemler(b).Destroy();
                Eylemler(b) = null;
                b.Flush();
            }
            for (int id = 0; id < _yuva.Length; id++)
                if (BraveInput.HasInstanceForPlayer(id)) BraveInput.GetInstanceForPlayer(id).CheckForActionInitialization();
            InControlInputAdapter.SkipInputForRestOfFrame = true;
        }

        /// <summary>Klavye/fare yalniz bir kiside; o kisi de kontrolcu dinlemez.</summary>
        internal static void BaglamalariSinirla(BraveInput b)
        {
            GungeonActions e = Eylemler(b);
            if (e == null) return;
            if (OyuncuNo(b) == KlavyeKimde)
                e.IgnoreBindingsOfType(BindingSourceType.DeviceBindingSource);
            else
            {
                e.IgnoreBindingsOfType(BindingSourceType.KeyBindingSource);
                e.IgnoreBindingsOfType(BindingSourceType.MouseBindingSource);
            }
        }
    }
}
