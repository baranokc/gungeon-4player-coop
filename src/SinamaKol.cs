using System;
using System.Collections;
using System.Collections.Generic;
using InControl;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>To the mod this device looks like a real controller: no owner, joins by itself with START/A/BACK.</summary>
    internal class SahteKol : InputDevice
    {
        internal readonly HashSet<InputControlType> Basili = new HashSet<InputControlType>();
        internal Vector2 Sol;
        private static readonly InputControlType[] _tus =
        {
            InputControlType.Action1, InputControlType.Action2, InputControlType.DPadRight, InputControlType.Start, InputControlType.Back
        };

        internal SahteKol(int no) : base("Fake controller " + no)
        {
            foreach (InputControlType t in _tus) AddControl(t, t.ToString());
            AddControl(InputControlType.LeftStickLeft, "left"); AddControl(InputControlType.LeftStickRight, "right");
            AddControl(InputControlType.LeftStickUp, "up"); AddControl(InputControlType.LeftStickDown, "down");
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

    /// <summary>Self-test "no-keyboard": everyone including player 1 joins and walks with a controller.</summary>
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
            yaz("walking with a controller when solo", 0, yol[0] > 0.5f, yol[0].ToString("0.0"));

            Eklenti.Ornek.StartCoroutine(Oyuncular.CoopBaslat());
            yield return bekle(() => Secim.Secen == 1, 8f);
            yield return 0.5f;
            yaz("player 1 kept their controller", 0, Cihazlar.KlavyeKimde == -1 && Cihazlar.Sahip(0) == k[0], Cihazlar.Ad(Cihazlar.Sahip(0)));
            yield return Bas(k[1], InputControlType.Action1);
            yaz("connecting with A", 1, Cihazlar.Sahip(1) == k[1], Cihazlar.Ad(Cihazlar.Sahip(1)));
            yield return Bas(k[1], InputControlType.Action1);
            yield return 0.8f;
            yaz("choosing a character", 1, Secim.Secen < 0, Secim.Uyari);
            for (int id = 2; id < 4; id++)
            {
                yield return Bas(k[id], InputControlType.Start);
                yield return 0.3f;
                // Starts on the first free character; confirm directly.
                yield return Bas(k[id], InputControlType.Action1);
                yield return 0.8f;
                yaz("joining with START", id, Oyuncular.Bul(id) != null && Cihazlar.Sahip(id) == k[id], Secim.Uyari);
            }
            for (int id = 0; id < 4; id++)
            {
                if (Oyuncular.Bul(id) == null) continue;
                yield return Yuru(k[id], id, yol);
                yaz("walking with their own controller, four players", id, yol[0] > 0.5f, yol[0].ToString("0.0"));
            }

            // If player 1 had started on the keyboard: BACK on a free controller.
            Cihazlar.KlavyeyeDon();
            yield return 0.3f;
            yaz("back to the keyboard", 0, Cihazlar.KlavyeKimde == 0, "");
            yield return Bas(k[0], InputControlType.Back);
            yaz("switching to a controller with BACK", 0, Cihazlar.KlavyeKimde == -1 && Cihazlar.Sahip(0) == k[0], "");
            yield return Yuru(k[0], 0, yol);
            yaz("walking after the switch", 0, yol[0] > 0.5f, yol[0].ToString("0.0"));

            // If the controller disconnects and comes back.
            InputManager.DetachDevice(k[0]);
            yield return 0.4f;
            yaz("disconnected controller released", 0, Cihazlar.Sahip(0) == null, "");
            InputManager.AttachDevice(k[0]);
            yield return 0.4f;
            yaz("reconnected controller attached by itself", 0, Cihazlar.Sahip(0) == k[0], "");
            foreach (SahteKol d in k) InputManager.DetachDevice(d);
        }
    }
}
