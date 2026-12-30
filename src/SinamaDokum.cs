using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GungeonFourPlayer
{
    /// <summary>Self-test only: "endings inspect" writes the ships' art, palettes, credits figure and ending pictures to files.</summary>
    internal static partial class Sinama
    {
        private static Texture2D Oku_(Texture t)
        {
            RenderTexture r = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32), once = RenderTexture.active;
            FilterMode f = t.filterMode;
            t.filterMode = FilterMode.Point;
            Graphics.Blit(t, r);
            RenderTexture.active = r;
            var c = new Texture2D(t.width, t.height, TextureFormat.ARGB32, false);
            c.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
            c.Apply();
            RenderTexture.active = once;
            t.filterMode = f;
            RenderTexture.ReleaseTemporary(r);
            return c;
        }

        private static void Yazdir(Texture2D t, string ad) { File.WriteAllBytes(Path.Combine(_klasor, "s-" + ad + ".png"), ImageConversion.EncodeToPNG(t)); }

        private static void Kareler(string ad, tk2dSpriteAnimation lib, string suz)
        {
            var tex = new Dictionary<Texture, Texture2D>();
            var parca = new List<Texture2D>();
            int w = 0, h = 0;
            foreach (tk2dSpriteAnimationClip k in lib.clips)
            {
                if (k == null || k.frames == null || k.frames.Length == 0) continue;
                tk2dSpriteDefinition d = k.frames[0].spriteCollection.spriteDefinitions[k.frames[0].spriteId];
                Material m = d.material;
                if (parca.Count == 0) Bilgi(ad + ": texture " + m.mainTexture.width + "x" + m.mainTexture.height + ", shader " + m.shader.name + ", palette " + (m.HasProperty("_PaletteTex") ? "yes" : "none"));
                Bilgi("  " + ad + " clip " + k.name + " " + k.frames.Length + " frames " + d.name);
                if (suz.Length > 0 && !k.name.Contains(suz)) continue;
                if (!tex.ContainsKey(m.mainTexture)) tex[m.mainTexture] = Oku_(m.mainTexture);
                Texture2D t = tex[m.mainTexture];
                float x0 = 1, y0 = 1, x1 = 0, y1 = 0;
                foreach (Vector2 u in d.uvs) { x0 = Mathf.Min(x0, u.x); y0 = Mathf.Min(y0, u.y); x1 = Mathf.Max(x1, u.x); y1 = Mathf.Max(y1, u.y); }
                int px = Mathf.RoundToInt(x0 * t.width), py = Mathf.RoundToInt(y0 * t.height), pw = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) * t.width)), ph = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) * t.height));
                var c = new Texture2D(pw, ph, TextureFormat.ARGB32, false);
                c.SetPixels(t.GetPixels(px, py, pw, ph));
                parca.Add(c);
                w += pw + 2; h = Mathf.Max(h, ph);
                if (parca.Count >= 12) break;
            }
            if (parca.Count == 0) return;
            var b = new Texture2D(w, h, TextureFormat.ARGB32, false);
            b.SetPixels32(new Color32[w * h]);
            int x = 0;
            foreach (Texture2D c in parca) { b.SetPixels(x, 0, c.width, c.height, c.GetPixels()); x += c.width + 2; }
            Yazdir(b, ad);
        }

        private static void Incele()
        {
            foreach (string ad in new[] { "PlayerRogueShip", "PlayerCoopShip" })
            {
                var o = BraveResources.Load(ad) as GameObject;
                if (!o) { Bilgi(ad + " could not be loaded"); continue; }
                var g = o.GetComponent<PlayerSpaceshipController>();
                Bilgi(ad + ": palette " + (g.PaletteTex ? g.PaletteTex.name + " " + g.PaletteTex.width + "x" + g.PaletteTex.height : "none") + ", identity " + g.characterIdentity);
                if (g.PaletteTex) Yazdir(Oku_(g.PaletteTex), ad + "-palette");
                foreach (int i in g.startingActiveItemIds) Bilgi("  active item " + i + " " + PickupObjectDatabase.GetById(i));
                foreach (int i in g.startingPassiveItemIds) Bilgi("  passive item " + i + " " + PickupObjectDatabase.GetById(i));
                foreach (tk2dSpriteAnimator a in g.GetComponentsInChildren<tk2dSpriteAnimator>(true))
                    if (a.Library && a.Library.GetClipByName("idle_n") != null)
                    {
                        Bilgi("  animator " + a.name + " material " + a.GetComponent<Renderer>().sharedMaterial.shader.name);
                        Kareler(ad + "-ship", a.Library, "");
                        Texture pt = a.GetComponent<Renderer>().sharedMaterial.GetTexture("_PaletteTex");
                        if (pt) { Bilgi("  material palette " + pt.name + " " + pt.width + "x" + pt.height); Yazdir(Oku_(pt), ad + "-materialpalette"); }
                    }
                foreach (tk2dSprite p in g.GetComponentsInChildren<tk2dSprite>(true)) Bilgi("  part " + p.name + " " + p.CurrentSprite.name + " colour " + p.color);
                if (g.TimefallCorpseLibrary) Kareler(ad + "-credits", g.TimefallCorpseLibrary, "");
            }
            foreach (string r in new[] { "Robot", "Marine", "Pilot", "Bullet", "Gun_Get" })
            {
                var t = BraveResources.Load("Win_Pic_" + r + "_001", ".png") as Texture;
                Bilgi("picture " + r + ": " + (t ? t.width + "x" + t.height : "MISSING"));
                if (t) Yazdir(Oku_(t), "picture-" + r);
            }
        }
    }
}
