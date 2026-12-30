using System;
using System.Collections.Generic;
using Dungeonator;
using InControl;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>For testing: a device InControl reads like a real controller, driven by keyboard and mouse or automatically.</summary>
    internal class SanalCihaz : InputDevice
    {
        internal readonly int Oyuncu;

        internal SanalCihaz(int oyuncu) : base("Virtual controller P" + (oyuncu + 1))
        {
            Oyuncu = oyuncu;
            foreach (InputControlType t in Tuslar) AddControl(t, t.ToString());
        }

        internal static readonly InputControlType[] Tuslar =
        {
            InputControlType.LeftStickUp, InputControlType.LeftStickDown, InputControlType.LeftStickLeft, InputControlType.LeftStickRight,
            InputControlType.RightStickUp, InputControlType.RightStickDown, InputControlType.RightStickLeft, InputControlType.RightStickRight,
            InputControlType.DPadUp, InputControlType.DPadDown, InputControlType.DPadLeft, InputControlType.DPadRight,
            InputControlType.Action1, InputControlType.Action2, InputControlType.Action3, InputControlType.Action4,
            InputControlType.LeftBumper, InputControlType.RightBumper, InputControlType.LeftTrigger, InputControlType.RightTrigger,
            InputControlType.LeftStickButton, InputControlType.RightStickButton, InputControlType.Start
        };

        private ulong _tik;
        private float _dt;

        public override void Update(ulong updateTick, float deltaTime)
        {
            _tik = updateTick;
            _dt = deltaTime;
            try { Sanal.Doldur(this); }
            catch (Exception e) { Sanal.Hata(e); }
        }

        /// <summary>The button for this action in the player's own bindings, or the game's default.</summary>
        internal InputControlType Tus(GungeonActions.GungeonActionType is_, InputControlType yoksa) { return Tus(Oyuncu, is_, yoksa); }

        internal static InputControlType Tus(int id, GungeonActions.GungeonActionType is_, InputControlType yoksa)
        {
            if (!BraveInput.HasInstanceForPlayer(id)) return yoksa;
            GungeonActions e = BraveInput.GetInstanceForPlayer(id).ActiveActions;
            PlayerAction a = e != null ? e.GetActionFromType(is_) : null;
            if (a == null) return yoksa;
            foreach (BindingSource b in a.Bindings)
            {
                var d = b as DeviceBindingSource;
                if (d != null && Array.IndexOf(Tuslar, d.Control) >= 8) return d.Control;
            }
            return yoksa;
        }

        /// <summary>All buttons except the sticks: listed ones are pressed, the rest released.</summary>
        internal void Dugmeler(HashSet<InputControlType> basili)
        {
            for (int i = 8; i < Tuslar.Length; i++) Bas(Tuslar[i], basili.Contains(Tuslar[i]));
        }

        internal void Bas(InputControlType t, bool basili) { UpdateWithState(t, basili, _tik, _dt); }

        internal void Cubuk(bool sol, Vector2 v)
        {
            v = Vector2.ClampMagnitude(v, 1f);
            Yon(sol ? InputControlType.LeftStickRight : InputControlType.RightStickRight, v.x);
            Yon(sol ? InputControlType.LeftStickLeft : InputControlType.RightStickLeft, -v.x);
            Yon(sol ? InputControlType.LeftStickUp : InputControlType.RightStickUp, v.y);
            Yon(sol ? InputControlType.LeftStickDown : InputControlType.RightStickDown, -v.y);
        }

        private void Yon(InputControlType t, float x) { UpdateWithValue(t, Mathf.Max(0f, x), _tik, _dt); }
    }

    internal static class Sanal
    {
        internal static bool Acik;
        internal static bool Otomatik;
        /// <summary>The virtual player driven by keyboard and mouse; at -1 the keyboard stays with its owner.</summary>
        internal static int Yonetilen = -1;

        private static readonly SanalCihaz[] _cihaz = new SanalCihaz[Oyuncular.EnFazla];
        private static float _sonHata = -10f;

        internal static void Hata(Exception e)
        {
            if (Time.realtimeSinceStartup - _sonHata < 5f) return;
            _sonHata = Time.realtimeSinceStartup;
            Eklenti.Gunluk.LogError(e);
        }

        internal static void Guncelle()
        {
            if (Input.GetKeyDown(KeyCode.F10)) { if (Acik) Kapat(); else Ac(); }
            if (!Acik) return;
            if (Input.GetKeyDown(KeyCode.F11))
            {
                Otomatik = !Otomatik;
                Eklenti.Gunluk.LogInfo("Auto move: " + (Otomatik ? "on" : "off"));
            }
            for (int id = 0; id < Oyuncular.EnFazla; id++)
                if (Input.GetKeyDown(KeyCode.F1 + id)) Yonet(id);
            if (Yonetilen >= 0 && Oyuncular.Bul(Yonetilen) == null) Yonet(Cihazlar.KlavyeKimde);

            for (int id = 0; id < _cihaz.Length; id++)
            {
                bool gerek = id != Cihazlar.KlavyeKimde && (Oyuncular.Bul(id) != null || Secim.Bekliyor(id))
                    && (Cihazlar.Sahip(id) == null || Cihazlar.Sahip(id) is SanalCihaz);
                // If the game resets the input system the device drops off the list; attach a new one.
                if (_cihaz[id] != null && (!gerek || !InputManager.Devices.Contains(_cihaz[id]))) Cikar(id);
                if (!gerek || _cihaz[id] != null) continue;
                _cihaz[id] = new SanalCihaz(id);
                InputManager.AttachDevice(_cihaz[id]);
                Cihazlar.Ver(id, _cihaz[id]);
            }
        }

        internal static void Ac()
        {
            Acik = true;
            Yonetilen = -1;
            Eklenti.Gunluk.LogInfo("Test mode on (virtual controllers).");
        }

        internal static void Kapat()
        {
            if (!Acik) return;
            Acik = false;
            Otomatik = false;
            Yonetilen = -1;
            for (int id = 0; id < _cihaz.Length; id++) if (_cihaz[id] != null) Cikar(id);
            Cihazlar.EylemleriYenile();
            Eklenti.Gunluk.LogInfo("Test mode off.");
        }

        private static void Cikar(int id)
        {
            SanalCihaz d = _cihaz[id];
            _cihaz[id] = null;
            if (Cihazlar.Sahip(id) == d) Cihazlar.Birak(id);
            InputManager.DetachDevice(d);
        }

        private static void Yonet(int id)
        {
            int yeni = id == Cihazlar.KlavyeKimde ? -1 : id;
            if (yeni >= 0 && !(Cihazlar.Sahip(yeni) is SanalCihaz)) return;
            if (yeni == Yonetilen) return;
            Yonetilen = yeni;
            Cihazlar.EylemleriYenile();
            Eklenti.Gunluk.LogInfo("Keyboard and mouse now control player " + (id + 1) + ".");
        }

        internal static void Doldur(SanalCihaz d)
        {
            if (!Acik || !GameManager.HasInstance) return;
            if (Sinama.Acik && !Otomatik) { Sinama.Doldur(d); return; }
            if (d.Oyuncu == Yonetilen) KlavyedenDoldur(d);
            else if (Otomatik && !GameManager.Instance.IsPaused && !Secim.Bekliyor(d.Oyuncu)) OtomatikDoldur(d);
        }

        private static void KlavyedenDoldur(SanalCihaz d)
        {
            var v = new Vector2((Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f),
                (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f));
            d.Cubuk(true, v);
            PlayerController p = Oyuncular.Bul(d.Oyuncu);
            Camera k = GameManager.Instance.MainCameraController != null ? GameManager.Instance.MainCameraController.Camera : null;
            if (p != null && k != null)
            {
                Vector3 o = k.WorldToViewportPoint(p.CenterPosition);
                var fark = new Vector2(Input.mousePosition.x - o.x * Screen.width, Input.mousePosition.y - o.y * Screen.height);
                if (fark.sqrMagnitude > 25f) d.Cubuk(false, fark.normalized);
            }
            float teker = Input.GetAxisRaw("Mouse ScrollWheel");
            var b = new HashSet<InputControlType>();
            Action<bool, InputControlType> bas = (basili, t) => { if (basili) b.Add(t); };
            bas(Input.GetMouseButton(0), d.Tus(GungeonActions.GungeonActionType.Shoot, InputControlType.RightBumper));
            bas(Input.GetMouseButton(1), d.Tus(GungeonActions.GungeonActionType.DodgeRoll, InputControlType.LeftBumper));
            bas(Input.GetKey(KeyCode.E), d.Tus(GungeonActions.GungeonActionType.Interact, InputControlType.Action1));
            bas(Input.GetKey(KeyCode.R), d.Tus(GungeonActions.GungeonActionType.Reload, InputControlType.Action3));
            bas(Input.GetKey(KeyCode.LeftControl), d.Tus(GungeonActions.GungeonActionType.GunQuickEquip, InputControlType.Action4));
            bas(Input.GetKey(KeyCode.Space), d.Tus(GungeonActions.GungeonActionType.UseItem, InputControlType.RightTrigger));
            bas(Input.GetKey(KeyCode.Tab), d.Tus(GungeonActions.GungeonActionType.Map, InputControlType.LeftTrigger));
            bas(teker > 0f, InputControlType.DPadLeft);
            bas(teker < 0f, InputControlType.DPadRight);
            bas(Input.GetKey(KeyCode.F), InputControlType.DPadDown);
            bas(Input.GetKey(KeyCode.G), InputControlType.DPadUp);
            bas(Input.GetKey(KeyCode.Escape), InputControlType.Start);
            // On a controller, a blank means pressing both sticks at once.
            bas(Input.GetKey(KeyCode.Q), InputControlType.LeftStickButton);
            bas(Input.GetKey(KeyCode.Q), InputControlType.RightStickButton);
            d.Dugmeler(b);
        }

        /// <summary>Stays near the keyboard player and wanders; aims and shoots at enemies and rolls now and then.</summary>
        private static void OtomatikDoldur(SanalCihaz d)
        {
            PlayerController ben = Oyuncular.Bul(d.Oyuncu);
            if (!Oyuncular.Yasiyor(ben)) return;
            PlayerController onder = Oyuncular.Bul(Yonetilen >= 0 ? Yonetilen : Mathf.Max(0, Cihazlar.KlavyeKimde));
            float t = Time.time + d.Oyuncu * 2.1f;
            var tur = new Vector2(Mathf.Cos(t * 1.3f), Mathf.Sin(t * 1.3f));
            Vector2 git = tur * 0.8f;
            if (onder != null && onder != ben)
            {
                Vector2 fark = onder.CenterPosition - ben.CenterPosition;
                if (fark.magnitude > 4f) git = fark.normalized;
            }
            d.Cubuk(true, git);

            AIActor hedef = EnYakin(ben);
            d.Cubuk(false, hedef != null ? (hedef.CenterPosition - ben.CenterPosition).normalized : tur);
            // For semi-automatic guns the trigger is released and pulled again.
            var b = new HashSet<InputControlType>();
            if (hedef != null && Mathf.Repeat(t, 0.35f) < 0.25f) b.Add(d.Tus(GungeonActions.GungeonActionType.Shoot, InputControlType.RightBumper));
            if (Mathf.Repeat(t, 4f) < 0.1f) b.Add(d.Tus(GungeonActions.GungeonActionType.DodgeRoll, InputControlType.LeftBumper));
            d.Dugmeler(b);
        }

        private static AIActor EnYakin(PlayerController p)
        {
            if (p.CurrentRoom == null) return null;
            List<AIActor> liste = p.CurrentRoom.GetActiveEnemies(RoomHandler.ActiveEnemyType.All);
            if (liste == null) return null;
            AIActor en = null;
            float uzak = float.MaxValue;
            foreach (AIActor a in liste)
            {
                if (!a || a.healthHaver == null || a.healthHaver.IsDead) continue;
                float m = (a.CenterPosition - p.CenterPosition).sqrMagnitude;
                if (m < uzak) { uzak = m; en = a; }
            }
            return en;
        }
    }
}
