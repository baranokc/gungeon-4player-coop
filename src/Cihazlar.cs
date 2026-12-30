using System.Collections.Generic;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>Which player uses which controller. Replaces the game's two-player mapping (co-op only).</summary>
    internal static class Cihazlar
    {
        private static readonly InputDevice[] _yuva = new InputDevice[Oyuncular.EnFazla];

        internal static readonly AccessTools.FieldRef<BraveInput, GungeonActions> Eylemler =
            AccessTools.FieldRefAccess<BraveInput, GungeonActions>("m_activeGungeonActions");
        internal static readonly AccessTools.FieldRef<BraveInput, int> OyuncuNo =
            AccessTools.FieldRefAccess<BraveInput, int>("m_playerID");

        // Automatic setting (-1): player 1 keeps whatever they used when co-op started.
        private static bool _p1Kol;
        private static bool _coopHazir;
        private static InputDevice _sonKol;

        private static bool Otomatik { get { return Eklenti.KlavyeOyuncusu.Value < 0; } }
        internal static int KlavyeKimde { get { return Otomatik ? (_p1Kol ? -1 : 0) : Eklenti.KlavyeOyuncusu.Value - 1; } }

        /// <summary>Every frame outside co-op: did player 1 last touch the keyboard, or which controller?</summary>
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

        /// <summary>First frame of co-op. With a single controller the game's own rule stays: it goes to player 2, the keyboard to player 1.</summary>
        private static void CoopBasladi()
        {
            _coopHazir = true;
            if (!Otomatik) return;
            int adet = 0;
            for (int i = 0; i < InputManager.Devices.Count; i++) if (!(InputManager.Devices[i] is SanalCihaz)) adet++;
            if (adet >= 2 && _sonKol != null && Bagli(_sonKol)) BirinciyeVer(_sonKol);
            else Eklenti.Gunluk.LogInfo("Player 1 is on keyboard and mouse (" + adet + " controllers connected). BACK/SELECT on a free controller moves player 1 to it.");
        }

        /// <summary>Player 1 leaves the keyboard and moves to this controller.</summary>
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
            Eklenti.Gunluk.LogInfo("Player 1 is back on keyboard and mouse.");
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
            if (d == null) return "none";
            var x = d as XInputDevice;
            return d.Name + (x != null ? " (XInput " + x.DeviceIndex + ")" : "") + (d.IsKnown ? "" : " [unknown]");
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

        /// <summary>The first player in the game without a controller, or -1.</summary>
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
            // If player 1's controller disconnects and they reach for the keyboard, keep them in the game.
            if (Otomatik && _p1Kol && _yuva[0] == null && KlavyeyeDokundu()) KlavyeyeDon();

            bool degisti = false;
            for (int id = 0; id < _yuva.Length; id++)
            {
                if (_yuva[id] == null) continue;
                bool kopuk = !Bagli(_yuva[id]);
                if (!kopuk && id != KlavyeKimde) continue;
                Eklenti.Gunluk.LogInfo("Player " + (id + 1) + " released the controller" + (kopuk ? " (disconnected)." : "."));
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
                // On release, not on press: otherwise START pauses the game on the new player's first frame.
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
                // All four are in and player 1 is on the keyboard: this controller can only be theirs.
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
            Eklenti.Gunluk.LogInfo("Player " + (id + 1) + " <- " + Ad(d));
            EylemleriYenile();
        }

        /// <summary>For testing (F9): shifts the controllers to the next player, so one controller can test everyone.</summary>
        internal static void Kaydir()
        {
            var sira = new List<int>();
            for (int id = 0; id < _yuva.Length; id++)
                if (id != KlavyeKimde && Oyuncular.Bul(id) != null) sira.Add(id);
            if (sira.Count < 2) return;
            InputDevice son = _yuva[sira[sira.Count - 1]];
            for (int i = sira.Count - 1; i > 0; i--) _yuva[sira[i]] = _yuva[sira[i - 1]];
            _yuva[sira[0]] = son;
            foreach (int id in sira) Eklenti.Gunluk.LogInfo("F9: Player " + (id + 1) + " <- " + Ad(_yuva[id]));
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

        /// <summary>Only one player gets the keyboard and mouse, and that player ignores controllers.</summary>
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
