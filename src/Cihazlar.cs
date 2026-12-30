using System.Collections.Generic;
using HarmonyLib;
using InControl;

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

        internal static int KlavyeKimde { get { return Eklenti.KlavyeOyuncusu.Value - 1; } }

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
                if (!start && !a) continue;
                bos = BosOyuncu(out adet);
                if (bos >= 0) { Ver(bos, d); return; }
                int yeni = start ? Oyuncular.BosNumara() : -1;
                if (yeni >= 0) { Ver(yeni, d); Secim.Ekle(yeni); return; }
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
