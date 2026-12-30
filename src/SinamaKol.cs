using System;
using System.Collections;
using System.Collections.Generic;
using InControl;
using UnityEngine;

namespace DortluYerel
{
    /// <summary>Mod icin gercek kontrolcuden farksiz cihaz: sahibi yok, START/A/BACK ile kendisi katilir.</summary>
    internal class SahteKol : InputDevice
    {
        internal readonly HashSet<InputControlType> Basili = new HashSet<InputControlType>();
        internal Vector2 Sol;
        private static readonly InputControlType[] _tus =
        {
            InputControlType.Action1, InputControlType.Action2, InputControlType.DPadRight, InputControlType.Start, InputControlType.Back
        };

        internal SahteKol(int no) : base("Sahte kol " + no)
        {
            foreach (InputControlType t in _tus) AddControl(t, t.ToString());
            AddControl(InputControlType.LeftStickLeft, "sol"); AddControl(InputControlType.LeftStickRight, "sag");
            AddControl(InputControlType.LeftStickUp, "yukari"); AddControl(InputControlType.LeftStickDown, "asagi");
        }

        public override void Update(ulong tik, float dt)
        {
            foreach (InputControlType t in _tus) UpdateWithState(t, Basili.Contains(t), tik, dt);
            UpdateWithValue(InputControlType.LeftStickLeft, Mathf.Max(0f, -Sol.x), tik, dt);
            UpdateWithValue(InputControlType.LeftStickRight, Mathf.Max(0f, Sol.x), tik, dt);
            UpdateWithValue(InputControlType.LeftStickUp, Mathf.Max(0f, Sol.y), tik, dt);
            UpdateWithValue(InputControlType.LeftStickDown, Mathf.Max(0f, -Sol.y), tik, dt);
        }
    }

    /// <summary>Oz sinama "klavyesiz": 1. oyuncu dahil herkes kontrolcuyle katilir ve yurur.</summary>
    internal static class SinamaKol
    {
        private static IEnumerator Bas(SahteKol k, InputControlType t)
        {
            k.Basili.Add(t); yield return 0.12f;
            k.Basili.Remove(t); yield return 0.3f;
        }

        private static IEnumerator Yuru(SahteKol k, int id, float[] yol)
        {
            yol[0] = 0f;
            foreach (Vector2 yon in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
            {
                Vector2 once = Oyuncular.Bul(id).CenterPosition;
                k.Sol = yon; yield return 0.35f; k.Sol = Vector2.zero;
                yol[0] = Mathf.Max(yol[0], Vector2.Distance(once, Oyuncular.Bul(id).CenterPosition));
            }
            yield return 0.2f;
        }

        internal static IEnumerator Calis(Action<string, int, bool, string> yaz, Func<Func<bool>, float, IEnumerator> bekle)
        {
            Eklenti.KlavyeOyuncusu.Value = -1;
            var k = new SahteKol[4];
            var yol = new float[1];
            for (int i = 0; i < 4; i++) { k[i] = new SahteKol(i + 1); InputManager.AttachDevice(k[i]); }
            yield return 0.5f;
            yield return Yuru(k[0], 0, yol);
            yaz("tek kisiyken kolla yurume", 0, yol[0] > 0.5f, yol[0].ToString("0.0"));

            Eklenti.Ornek.StartCoroutine(Oyuncular.CoopBaslat());
            yield return bekle(() => Secim.Secen == 1, 8f);
            yield return 0.5f;
            yaz("1. oyuncu kolunu korudu", 0, Cihazlar.KlavyeKimde == -1 && Cihazlar.Sahip(0) == k[0], Cihazlar.Ad(Cihazlar.Sahip(0)));
            yield return Bas(k[1], InputControlType.Action1);
            yaz("A ile baglanma", 1, Cihazlar.Sahip(1) == k[1], Cihazlar.Ad(Cihazlar.Sahip(1)));
            yield return Bas(k[1], InputControlType.Action1);
            yield return 0.8f;
            yaz("karakter secme", 1, Secim.Secen < 0, Secim.Uyari);
            for (int id = 2; id < 4; id++)
            {
                yield return Bas(k[id], InputControlType.Start);
                yield return 0.3f;
                // Ilk bos karakterde baslar; dogrudan onaylanir.
                yield return Bas(k[id], InputControlType.Action1);
                yield return 0.8f;
                yaz("START ile katilma", id, Oyuncular.Bul(id) != null && Cihazlar.Sahip(id) == k[id], Secim.Uyari);
            }
            for (int id = 0; id < 4; id++)
            {
                if (Oyuncular.Bul(id) == null) continue;
                yield return Yuru(k[id], id, yol);
                yaz("dort kisiyken kendi koluyla yurume", id, yol[0] > 0.5f, yol[0].ToString("0.0"));
            }

            // 1. oyuncu klavyede baslamis olsaydi: bostaki kolda BACK.
            Cihazlar.KlavyeyeDon();
            yield return 0.3f;
            yaz("klavyeye donus", 0, Cihazlar.KlavyeKimde == 0, "");
            yield return Bas(k[0], InputControlType.Back);
            yaz("BACK ile kola gecis", 0, Cihazlar.KlavyeKimde == -1 && Cihazlar.Sahip(0) == k[0], "");
            yield return Yuru(k[0], 0, yol);
            yaz("gecisten sonra yurume", 0, yol[0] > 0.5f, yol[0].ToString("0.0"));

            // Kol koparsa ve geri gelirse.
            InputManager.DetachDevice(k[0]);
            yield return 0.4f;
            yaz("kopan kol birakildi", 0, Cihazlar.Sahip(0) == null, "");
            InputManager.AttachDevice(k[0]);
            yield return 0.4f;
            yaz("geri takilan kol kendiliginden baglandi", 0, Cihazlar.Sahip(0) == k[0], "");
            foreach (SahteKol d in k) InputManager.DetachDevice(d);
        }
    }
}
