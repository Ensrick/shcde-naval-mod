using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ByzantineNaval
{
    /// <summary>
    /// One ship's frames: 5 phases (0 = rest, 1-4 = bob loop) x 8 facings, plus the seven
    /// foot-clipping materials the game uses per sprite page (Unlit/TeamColour, _TeamMask,
    /// _SpriteCutoff), built as ByzantineUnits' UnitArtLoader builds them. Unity thread only.
    /// </summary>
    internal sealed class ShipAtlas
    {
        internal const int Phases = 5, Facings = 8;

        internal ShipAtlas(ShipKind kind, Sprite[,] frames, Material[] chopMaterials, int frameCount)
        {
            Kind = kind; Frames = frames; ChopMaterials = chopMaterials; FrameCount = frameCount;
        }

        internal ShipKind Kind { get; }
        internal Sprite[,] Frames { get; }
        internal Material[] ChopMaterials { get; }
        internal int FrameCount { get; }

        /// <summary>The frame for a phase and facing, falling back to phase 0 and then any facing.</summary>
        internal Sprite Frame(int phase, int facing)
        {
            facing &= 7;
            if ((uint)phase >= Phases) phase = 0;
            return Frames[phase, facing] ?? Frames[0, facing];
        }
    }

    /// <summary>
    /// Loads art\&lt;kind&gt;\atlas.png + atlas_m.png + atlas.txt written by tools\pack_ship_atlases.py.
    /// atlas.txt is line based: "width N", "height N", "ppu N", "sha256 HEX" (of atlas.png),
    /// "masksha256 HEX", then one "frame phase facing x y w h pivotX pivotY" per frame with the
    /// rect in Unity texture space (origin bottom-left) and the pivot normalised to the rect.
    /// </summary>
    internal static class ShipArtLoader
    {
        internal static ShipAtlas Load(string directory, ShipKind kind, Shader shader)
        {
            string manifestPath = Path.Combine(directory, "atlas.txt");
            string colourPath = Path.Combine(directory, "atlas.png");
            string maskPath = Path.Combine(directory, "atlas_m.png");
            if (!File.Exists(manifestPath)) throw new FileNotFoundException("atlas.txt is missing", manifestPath);
            if (!File.Exists(colourPath)) throw new FileNotFoundException("atlas.png is missing", colourPath);
            if (!File.Exists(maskPath)) throw new FileNotFoundException("atlas_m.png is missing", maskPath);
            int width = 0, height = 0, ppu = 64;
            string sha = null, maskSha = null;
            var frames = new List<(int phase, int facing, int x, int y, int w, int h, float px, float py)>();
            foreach (string raw in File.ReadAllLines(manifestPath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                switch (parts[0])
                {
                    case "width": width = Int(parts, 1); break;
                    case "height": height = Int(parts, 1); break;
                    case "ppu": ppu = Int(parts, 1); break;
                    case "sha256": sha = parts.Length > 1 ? parts[1] : null; break;
                    case "masksha256": maskSha = parts.Length > 1 ? parts[1] : null; break;
                    case "kind":
                        if (parts.Length < 2 || parts[1] != kind.Key) throw new InvalidDataException($"atlas.txt is for '{(parts.Length > 1 ? parts[1] : "?")}', expected '{kind.Key}'.");
                        break;
                    case "frame":
                        if (parts.Length < 9) throw new InvalidDataException("atlas.txt frame line is short: " + line);
                        frames.Add((Int(parts, 1), Int(parts, 2), Int(parts, 3), Int(parts, 4), Int(parts, 5), Int(parts, 6), Float(parts, 7), Float(parts, 8)));
                        break;
                    default: break; // unknown keys are ignored so the packer can add notes
                }
            }
            if (width <= 0 || height <= 0) throw new InvalidDataException("atlas.txt has no width/height.");
            if (frames.Count == 0) throw new InvalidDataException("atlas.txt lists no frames.");
            if (width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize)
                throw new InvalidDataException($"atlas is {width}x{height}; this graphics card allows {SystemInfo.maxTextureSize}.");
            byte[] colourBytes = File.ReadAllBytes(colourPath);
            byte[] maskBytes = File.ReadAllBytes(maskPath);
            if (sha != null && !string.Equals(Sha256(colourBytes), sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("atlas.png does not match the SHA-256 in atlas.txt.");
            if (maskSha != null && !string.Equals(Sha256(maskBytes), maskSha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("atlas_m.png does not match the SHA-256 in atlas.txt.");
            string label = "ByzantineNaval_" + kind.Key;
            Texture2D colour = LoadTexture(colourBytes, label, width, height);
            Texture2D mask;
            try { mask = LoadTexture(maskBytes, label + "_m", width, height); }
            catch { UnityEngine.Object.Destroy(colour); throw; }
            Material[] chop;
            try { chop = ChopMaterials(shader, mask, label); }
            catch { UnityEngine.Object.Destroy(colour); UnityEngine.Object.Destroy(mask); throw; }
            var sprites = new Sprite[ShipAtlas.Phases, ShipAtlas.Facings];
            int count = 0;
            foreach (var f in frames)
            {
                if ((uint)f.phase >= ShipAtlas.Phases || (uint)f.facing >= ShipAtlas.Facings)
                    throw new InvalidDataException($"atlas.txt frame p{f.phase} f{f.facing} is outside 5 phases x 8 facings.");
                if (f.x < 0 || f.y < 0 || f.w <= 0 || f.h <= 0 || f.x + f.w > width || f.y + f.h > height)
                    throw new InvalidDataException($"atlas.txt frame p{f.phase} f{f.facing} rect is outside the atlas.");
                Sprite sprite = Sprite.Create(colour, new Rect(f.x, f.y, f.w, f.h), new Vector2(f.px, f.py), ppu, 0, SpriteMeshType.FullRect);
                sprite.name = $"{label}_p{f.phase}_f{f.facing}";
                Keep(sprite);
                sprites[f.phase, f.facing] = sprite;
                count++;
            }
            for (int facing = 0; facing < ShipAtlas.Facings; facing++)
                if (sprites[0, facing] == null) throw new InvalidDataException($"atlas.txt has no rest frame (p0) for facing {facing}.");
            return new ShipAtlas(kind, sprites, chop, count);
        }

        private static int Int(string[] parts, int index) => int.Parse(parts[index], NumberStyles.Integer, CultureInfo.InvariantCulture);
        private static float Float(string[] parts, int index) => float.Parse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture);

        private static string Sha256(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("X2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }

        private static Material[] ChopMaterials(Shader shader, Texture2D mask, string label)
        {
            var materials = new Material[7];
            for (int level = 0; level < materials.Length; level++)
            {
                var material = new Material(shader) { name = $"{label}_chop{level}" };
                material.SetTexture("_TeamMask", mask);
                material.SetFloat("_SpriteCutoff", level == 0 ? 0f : (level + 4f) / 20f);
                materials[level] = Keep(material);
            }
            return materials;
        }

        private static Texture2D LoadTexture(byte[] png, string name, int width, int height)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            if (!texture.LoadImage(png, true))
            {
                UnityEngine.Object.Destroy(texture);
                throw new InvalidDataException("Unity could not decode " + name);
            }
            if (texture.width != width || texture.height != height)
            {
                UnityEngine.Object.Destroy(texture);
                throw new InvalidDataException($"{name} decoded as {texture.width}x{texture.height}, not {width}x{height}.");
            }
            return Keep(texture);
        }

        private static T Keep<T>(T asset) where T : UnityEngine.Object
        {
            asset.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(asset);
            return asset;
        }
    }
}
