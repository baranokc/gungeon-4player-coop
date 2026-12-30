using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>
    /// The Pilot's past. With three or four players each ship gets its player's P1-P4 colour. Ship art uses a palette,
    /// so only the palette changes; damage flash and blinking run on the same material as in the game.
    /// The game always treats the helper ship as the Cultist; the credits figure and the ending page show the chosen character.
    /// </summary>
    internal static class Gemiler
    {
        private static readonly tk2dSpriteAnimation[] _govde = new tk2dSpriteAnimation[Oyuncular.EnFazla];
        private static readonly PlayableCharacters?[] _kimlik = new PlayableCharacters?[Oyuncular.EnFazla];
        private static readonly Texture2D[] _palet = new Texture2D[Oyuncular.EnFazla];

        internal static void Sifirla() { for (int i = 0; i < _kimlik.Length; i++) { _kimlik[i] = null; _govde[i] = null; } }

        /// <summary>When the bullet is fired: the original characters are gone once the ships are created.</summary>
        internal static void Sakla()
        {
            Sifirla();
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
            {
                if (p.PlayerIDX < 0 || p.PlayerIDX >= _kimlik.Length || p is PlayerSpaceshipController) continue;
                _kimlik[p.PlayerIDX] = p.characterIdentity;
                _govde[p.PlayerIDX] = p.sprite.spriteAnimator.Library;
            }
        }

        internal static PlayableCharacters Kimlik(PlayerController p)
        {
            if (p is PlayerSpaceshipController && p.PlayerIDX >= 0 && p.PlayerIDX < _kimlik.Length && _kimlik[p.PlayerIDX].HasValue) return _kimlik[p.PlayerIDX].Value;
            return p.characterIdentity;
        }

        /// <summary>Called before the ships' Start; the game's own code puts the palette on the material.</summary>
        internal static void Giydir()
        {
            foreach (PlayerController p in GameManager.Instance.AllPlayers)
            {
                var g = p as PlayerSpaceshipController;
                if (!g || g.PlayerIDX < 0 || g.PlayerIDX >= _kimlik.Length) continue;
                if (g.characterIdentity == PlayableCharacters.CoopCultist && _govde[g.PlayerIDX] && Kimlik(g) != PlayableCharacters.CoopCultist)
                    g.TimefallCorpseLibrary = _govde[g.PlayerIDX];
                if (Esit.Var) g.PaletteTex = Palet(g.PlayerIDX, g) ?? g.PaletteTex;
            }
        }

        private static Texture2D Palet(int id, PlayerSpaceshipController g)
        {
            if (_palet[id]) return _palet[id];
            Material m = g.sprite.renderer.sharedMaterial;
            Texture asil = m && m.HasProperty("_PaletteTex") ? m.GetTexture("_PaletteTex") : null;
            if (!asil) { Eklenti.Gunluk.LogWarning("Ship palette not found."); return null; }
            RenderTexture r = RenderTexture.GetTemporary(asil.width, asil.height, 0, RenderTextureFormat.ARGB32), once = RenderTexture.active;
            Graphics.Blit(asil, r);
            RenderTexture.active = r;
            var t = new Texture2D(asil.width, asil.height, TextureFormat.ARGB32, false);
            t.ReadPixels(new Rect(0, 0, asil.width, asil.height), 0, 0);
            RenderTexture.active = once;
            RenderTexture.ReleaseTemporary(r);
            Color[] c = t.GetPixels();
            for (int i = 0; i < c.Length; i++) c[i] = Boya(c[i], Oyuncular.Renkler[id]);
            t.SetPixels(c);
            t.filterMode = asil.filterMode;
            t.wrapMode = asil.wrapMode;
            t.Apply();
            t.name = "ship palette P" + (id + 1);
            Object.DontDestroyOnLoad(t);
            return _palet[id] = t;
        }

        /// <summary>The hull takes the player's colour; shading is kept, flames and lights (red, orange, yellow) keep their own.</summary>
        private static Color Boya(Color c, Color renk)
        {
            float h, s, v;
            Color.RGBToHSV(c, out h, out s, out v);
            if (s > 0.75f && v > 0.7f && h < 0.18f) return c;
            float l = Mathf.Sqrt(c.r * 0.3f + c.g * 0.59f + c.b * 0.11f);
            if (l < 0.2f) return c;
            float us = 1f + (1f - l) * 1.3f, k = Mathf.Min(1f, 0.28f + 0.85f * l);
            return new Color(Mathf.Pow(renk.r, us) * k, Mathf.Pow(renk.g, us) * k, Mathf.Pow(renk.b, us) * k, c.a);
        }

        internal static string Resim(PlayableCharacters k)
        {
            switch (k)
            {
                case PlayableCharacters.Convict: return "coop_page_death_jailbird_001";
                case PlayableCharacters.Guide: return "coop_page_death_scholar_001";
                case PlayableCharacters.Pilot: return "coop_page_death_rogue_001";
                case PlayableCharacters.Robot: return "coop_page_death_robot_001";
                case PlayableCharacters.Soldier: return "coop_page_death_marine_001";
                case PlayableCharacters.Bullet: return "coop_page_death_bullet_001";
                case PlayableCharacters.Eevee: return "coop_page_death_eevee_001";
                case PlayableCharacters.Gunslinger: return "coop_page_death_slinger_001";
                default: return "coop_page_death_cultist_001";
            }
        }
    }

    /// <summary>The ending page always shows the second player with the Cultist icon.</summary>
    [HarmonyPatch(typeof(AmmonomiconDeathPageController), "InitializeLeftPage")]
    internal static class IkinciSimgesi
    {
        private const string Cultist = "coop_page_death_cultist_001";

        private static void Postfix(AmmonomiconDeathPageController __instance)
        {
            GameManager gm = GameManager.Instance;
            if (OyunSonu.Kapali || gm.CurrentGameType != GameManager.GameType.COOP_2_PLAYER || !gm.SecondaryPlayer) return;
            PlayableCharacters k = Gemiler.Kimlik(gm.SecondaryPlayer);
            if (k == PlayableCharacters.CoopCultist) return;
            foreach (dfLabel l in new[] { __instance.coopIndividualDeathsNumberLabel, __instance.killsLabel })
            {
                if (!l) continue;
                // The first icon is the hero's; if the Cultist won, it can be the Cultist too, so only the last one changes.
                int i = l.Text.LastIndexOf(Cultist);
                if (i >= 0) l.Text = l.Text.Substring(0, i) + Gemiler.Resim(k) + l.Text.Substring(i + Cultist.Length);
            }
        }
    }
}
